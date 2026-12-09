using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data.Common;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Facturacion.Ports.In;
using TestDeIa.Application.Modules.Proformas.Ports.In;
using TestDeIa.Application.Modules.Security.Ports.Out;
using TestDeIa.Application.Modules.Pricing.Ports.In;
using TestDeIa.Domain.Modules.Proformas.Enums;
using TestDeIa.Domain.Modules.Proformas.Services;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Facturacion;
using TestDeIa.Shared.Requests.Proformas;
using TestDeIa.Shared.Requests.Pricing;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Facturacion;
using TestDeIa.Shared.Responses.Proformas;
using TestDeIa.Infrastructure.Adapters.Out.Pricing;
using TestDeIa.Infrastructure.Adapters.Out.Security;

namespace TestDeIa.Infrastructure.Adapters.Out.Proformas;

public sealed class ProformaService(
    TestDeIaDbContext dbContext,
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserAccessor currentUserAccessor,
    IFacturacionUseCase facturacionUseCase,
    IPricingService pricingService,
    ForensicAuditService forensicAuditService,
    ILogger<ProformaService> logger) : IProformaService
{
    public ProformaService(TestDeIaDbContext dbContext, ITenantContextAccessor tenantContextAccessor,
        ICurrentUserAccessor currentUserAccessor, IFacturacionUseCase facturacionUseCase,
        ILogger<ProformaService> logger)
        : this(dbContext, tenantContextAccessor, currentUserAccessor, facturacionUseCase,
            new PricingService(dbContext, tenantContextAccessor),
            new ForensicAuditService(dbContext, currentUserAccessor, new Sha256PasswordHashService()), logger) { }
    public async Task<PagedResultResponse<ProformaResponse>> GetPagedAsync(
        string? term,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var empresaId = ResolveEmpresaId();
        var query = dbContext.Proformas
            .AsNoTracking()
            .Include(current => current.Detalles)
            .Where(current => current.EmpresaId == empresaId)
            .AsQueryable();

        var normalizedTerm = term?.Trim();
        if (!string.IsNullOrWhiteSpace(normalizedTerm))
        {
            var status = ParseSearchStatus(normalizedTerm);
            query = query.Where(current =>
                current.Secuencial.Contains(normalizedTerm) ||
                (current.Observacion != null && current.Observacion.Contains(normalizedTerm)) ||
                (status.HasValue && current.Estado == status.Value) ||
                dbContext.Clientes.Any(client => client.EmpresaId == empresaId && client.PersonaId == current.ClienteId &&
                    (client.Persona.RazonSocialONombresCompletos.Contains(normalizedTerm) || client.Persona.Identificacion.Contains(normalizedTerm))));
        }

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .OrderByDescending(current => current.FechaEmision)
            .Skip(skip)
            .Take(take)
            .ToArrayAsync(cancellationToken);

        var enriched = await EnrichAsync(entities, empresaId, cancellationToken);
        return new PagedResultResponse<ProformaResponse>
        {
            Items = enriched,
            TotalCount = total,
            Skip = skip,
            Take = take
        };
    }

    public async Task<ProformaResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var empresaId = ResolveEmpresaId();
        var entity = await dbContext.Proformas
            .AsNoTracking()
            .Include(current => current.Detalles)
            .FirstOrDefaultAsync(current => current.Id == id && current.EmpresaId == empresaId, cancellationToken);

        if (entity is null) return null;
        return (await EnrichAsync([entity], empresaId, cancellationToken)).Single();
    }

    public async Task<ProformaResponse> CreateAsync(ProformaRequest request, CancellationToken cancellationToken = default)
    {
        var empresaId = ResolveEmpresaId();
        ValidateRequest(request);

        var usuarioId = currentUserAccessor.GetRequiredUserId();
        await EnsureReferencesAsync(empresaId, request.ClienteId, usuarioId, request.BodegaId, request.Detalles, cancellationToken);
        var prices = await ResolveProformaPricesAsync(request, cancellationToken);
        var promotionDiscounts = AllocatePromotionDiscounts(request.Detalles, prices);

        var now = DateTimeOffset.UtcNow;
        var entity = new ProformaEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            ClienteId = request.ClienteId,
            UsuarioId = usuarioId,
            BodegaId = request.BodegaId,
            Secuencial = string.IsNullOrWhiteSpace(request.Secuencial)
                ? await GenerateNextSecuencialAsync(empresaId, cancellationToken)
                : NormalizeSecuencial(request.Secuencial),
            FechaEmision = new DateTimeOffset(DateTime.SpecifyKind(request.FechaEmision.Date, DateTimeKind.Unspecified), TimeSpan.Zero),
            FechaVencimiento = request.FechaVencimiento.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(request.FechaVencimiento.Value.Date, DateTimeKind.Unspecified), TimeSpan.Zero)
                : null,
            Estado = ProformaRules.ParseCreateState(request.Estado),
            Observacion = NormalizeOptional(request.Observacion),
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var detail in request.Detalles)
        {
            var price = prices[detail.ProductoId];
            var promoDiscount = promotionDiscounts.GetValueOrDefault(detail);
            var amounts = ProformaRules.CalculateLine(
                detail.ProductoId, detail.Cantidad, price.PrecioAplicado, detail.Descuento + promoDiscount, detail.TarifaIVA);
            entity.Detalles.Add(new ProformaDetalleEntity
            {
                Id = Guid.NewGuid(),
                ProformaId = entity.Id,
                ProductoId = detail.ProductoId,
                Cantidad = amounts.Cantidad,
                PrecioUnitario = amounts.PrecioUnitario,
                Descuento = amounts.Descuento,
                TarifaIVA = amounts.TarifaIva,
                ValorIVA = amounts.ValorIva,
                Subtotal = amounts.Subtotal
            });
        }

        RecalculateTotals(entity);

        dbContext.Proformas.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(entity.Id, cancellationToken) ?? Map(entity);
    }

    public async Task<ProformaResponse?> UpdateAsync(Guid id, ProformaRequest request, CancellationToken cancellationToken = default)
    {
        var empresaId = ResolveEmpresaId();
        ValidateRequest(request);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await AcquireConversionLockAsync(empresaId, id, cancellationToken);

        var entity = await dbContext.Proformas
            .Include(current => current.Detalles)
            .FirstOrDefaultAsync(current => current.Id == id && current.EmpresaId == empresaId, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        ProformaRules.EnsureEditableStateTransition(entity.Estado, request.Estado);

        await EnsureReferencesAsync(empresaId, request.ClienteId, currentUserAccessor.GetRequiredUserId(), request.BodegaId, request.Detalles, cancellationToken);
        var prices = await ResolveProformaPricesAsync(request, cancellationToken);
        var promotionDiscounts = AllocatePromotionDiscounts(request.Detalles, prices);

        entity.ClienteId = request.ClienteId;
        entity.BodegaId = request.BodegaId;
        entity.FechaEmision = new DateTimeOffset(DateTime.SpecifyKind(request.FechaEmision.Date, DateTimeKind.Unspecified), TimeSpan.Zero);
        entity.FechaVencimiento = request.FechaVencimiento.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(request.FechaVencimiento.Value.Date, DateTimeKind.Unspecified), TimeSpan.Zero)
            : null;
        entity.Estado = ProformaRules.ResolveUpdateState(entity.Estado, request.Estado);
        entity.Observacion = NormalizeOptional(request.Observacion);
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        dbContext.ProformaDetalles.RemoveRange(entity.Detalles);
        entity.Detalles.Clear();

        foreach (var detail in request.Detalles)
        {
            var price = prices[detail.ProductoId];
            var promoDiscount = promotionDiscounts.GetValueOrDefault(detail);
            var amounts = ProformaRules.CalculateLine(
                detail.ProductoId, detail.Cantidad, price.PrecioAplicado, detail.Descuento + promoDiscount, detail.TarifaIVA);
            entity.Detalles.Add(new ProformaDetalleEntity
            {
                Id = Guid.NewGuid(),
                ProformaId = entity.Id,
                ProductoId = detail.ProductoId,
                Cantidad = amounts.Cantidad,
                PrecioUnitario = amounts.PrecioUnitario,
                Descuento = amounts.Descuento,
                TarifaIVA = amounts.TarifaIva,
                ValorIVA = amounts.ValorIva,
                Subtotal = amounts.Subtotal
            });
        }

        RecalculateTotals(entity);

        await dbContext.SaveChangesAsync(cancellationToken);
        var response = await GetByIdAsync(entity.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<bool> AnularAsync(Guid id, CancellationToken cancellationToken = default)
        => await AnularCoreAsync(id, null, null, cancellationToken);

    public async Task<bool> AnularAsync(Guid id, Guid autorizadoPorUsuarioId, string? direccionIp, CancellationToken cancellationToken = default)
        => await AnularCoreAsync(id, autorizadoPorUsuarioId, direccionIp, cancellationToken);

    private async Task<bool> AnularCoreAsync(Guid id, Guid? autorizadoPorUsuarioId, string? direccionIp, CancellationToken cancellationToken)
    {
        var empresaId = ResolveEmpresaId();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await AcquireConversionLockAsync(empresaId, id, cancellationToken);
        var before = await dbContext.Proformas.AsNoTracking().Where(current => current.Id == id && current.EmpresaId == empresaId)
            .Select(current => new { current.Secuencial, current.Estado, current.Total }).SingleOrDefaultAsync(cancellationToken);
        var cancellationTime = DateTimeOffset.UtcNow;

        var changed = await dbContext.Proformas
            .Where(current => current.Id == id && current.EmpresaId == empresaId &&
                              current.Estado != EstadoProforma.Facturada && current.Estado != EstadoProforma.Anulada)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(current => current.Estado, EstadoProforma.Anulada)
                .SetProperty(current => current.UpdatedAt, cancellationTime), cancellationToken);
        if (changed == 0)
        {
            var exists = await dbContext.Proformas.AsNoTracking()
                .AnyAsync(current => current.Id == id && current.EmpresaId == empresaId, cancellationToken);
            if (exists)
                throw new InvalidOperationException("La proforma ya está facturada o anulada y no admite otra transición.");
            return false;
        }

        if (autorizadoPorUsuarioId.HasValue)
        {
            await forensicAuditService.AddRecordToUnitOfWorkAsync(autorizadoPorUsuarioId.Value, "Anulacion", "Proforma", id,
                new { before?.Secuencial, Estado = before?.Estado.ToString(), before?.Total }, new { Estado = "Anulada" },
                direccionIp, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<FacturaEmissionResponse> ConvertirProformaAFacturaAsync(
        ConvertirProformaAFacturaDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.ProformaId == Guid.Empty)
        {
            throw new InvalidOperationException("Debe seleccionar una proforma valida.");
        }

        var empresaActivaId = ResolveEmpresaId();
        var transactionWait = Stopwatch.StartNew();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await AcquireConversionLockAsync(empresaActivaId, request.ProformaId, cancellationToken);
        transactionWait.Stop();
        var transactionDuration = Stopwatch.StartNew();

        var proforma = await dbContext.Proformas
            .AsNoTracking()
            .Include(current => current.Detalles)
            .FirstOrDefaultAsync(current => current.Id == request.ProformaId && current.EmpresaId == empresaActivaId, cancellationToken)
            ?? throw new InvalidOperationException("La proforma no existe o no pertenece a la empresa activa.");

        if (proforma.Estado != EstadoProforma.Pendiente)
        {
            throw new InvalidOperationException("Solo se pueden convertir proformas en estado Pendiente.");
        }

        if (proforma.FacturaId.HasValue)
        {
            throw new InvalidOperationException("La proforma ya se encuentra vinculada a una factura.");
        }

        var punto = await dbContext.EmpresaPuntosEmision
            .AsNoTracking()
            .FirstOrDefaultAsync(current => current.Id == request.PuntoEmisionId && current.EmpresaEmisoraId == empresaActivaId, cancellationToken)
            ?? throw new InvalidOperationException("El punto de emision seleccionado no esta disponible.");

        if (punto.BodegaId != proforma.BodegaId)
        {
            throw new InvalidOperationException("El punto de emision seleccionado no corresponde a la bodega de la proforma.");
        }

        var controlaStockPorProducto = await EnsureStockAsync(proforma, cancellationToken);
        var operadoresSolicitados = request.OperadoresServicios ?? Array.Empty<ConvertirProformaOperadorRequest>();
        var operadoresDuplicados = operadoresSolicitados
            .GroupBy(item => item.ProformaDetalleId)
            .Any(group => group.Count() > 1);
        if (operadoresDuplicados)
            throw new InvalidOperationException("Cada línea de servicio debe tener un solo operador asignado.");

        var operadoresPorDetalle = operadoresSolicitados.ToDictionary(item => item.ProformaDetalleId, item => item.UsuarioIdOperador);
        var detalleIds = proforma.Detalles.Select(item => item.Id).ToHashSet();
        if (operadoresPorDetalle.Keys.Any(detailId => !detalleIds.Contains(detailId)))
            throw new InvalidOperationException("La asignación de operador contiene una línea que no pertenece a esta proforma.");

        var servicioIds = proforma.Detalles
            .Where(item => !controlaStockPorProducto[item.ProductoId])
            .Select(item => item.Id)
            .ToHashSet();
        if (operadoresPorDetalle.Keys.Any(detailId => !servicioIds.Contains(detailId)))
            throw new InvalidOperationException("Solo se puede asignar operador a líneas de servicio.");
        if (servicioIds.Any(detailId => !operadoresPorDetalle.TryGetValue(detailId, out var operadorId) || operadorId == Guid.Empty))
            throw new InvalidOperationException("Asigna el operador que realizó cada servicio antes de convertir la proforma.");

        var facturaRequest = new EmitirFacturaRequest
        {
            ClienteId = proforma.ClienteId,
            BodegaId = proforma.BodegaId,
            Establecimiento = punto.Establecimiento,
            PuntoEmision = punto.PuntoEmision,
            FormaPago = request.FormaPagoId,
            MontoRecibido = request.MontoRecibido,
            VueltoEntregado = request.VueltoEntregado,
            Observacion = proforma.Observacion,
            Items = proforma.Detalles.Select(detail => new EmitirFacturaDetalleRequest
            {
                ProductoId = detail.ProductoId,
                Cantidad = detail.Cantidad,
                Descuento = detail.Descuento,
                PrecioUnitarioOverride = detail.PrecioUnitario,
                UsuarioIdOperador = operadoresPorDetalle.TryGetValue(detail.Id, out var operadorId) ? operadorId : null
            }).ToArray()
        };

        logger.LogInformation(
            "Convirtiendo proforma {ProformaId} a factura. EmpresaId={EmpresaId}, BodegaId={BodegaId}",
            proforma.Id,
            proforma.EmpresaId,
            proforma.BodegaId);

        var factura = await facturacionUseCase.EmitirFacturaAsync(facturaRequest, cancellationToken);

        var conversionTime = DateTimeOffset.UtcNow;
        var updatedRows = await dbContext.Proformas
            .Where(current => current.Id == request.ProformaId && current.EmpresaId == empresaActivaId &&
                              current.Estado == EstadoProforma.Pendiente && current.FacturaId == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(current => current.Estado, EstadoProforma.Facturada)
                .SetProperty(current => current.FacturaId, factura.FacturaId)
                .SetProperty(current => current.UpdatedAt, conversionTime), cancellationToken);
        if (updatedRows != 1)
            throw new InvalidOperationException("La proforma ya fue convertida o cambió de estado. No se creó una segunda factura.");

        await transaction.CommitAsync(cancellationToken);
        transactionDuration.Stop();

        logger.LogInformation(
            "Proforma {ProformaId} convertida a factura {FacturaId}. EmpresaId: {EmpresaId}, EsperaBloqueoMs: {LockWaitMs}, DuracionTransaccionMs: {TransactionDurationMs}.",
            proforma.Id,
            factura.FacturaId,
            empresaActivaId,
            transactionWait.Elapsed.TotalMilliseconds,
            transactionDuration.Elapsed.TotalMilliseconds);

        return factura;
    }

    private Guid ResolveEmpresaId()
    {
        return tenantContextAccessor.EmpresaId
            ?? currentUserAccessor.GetRequiredEmpresaId();
    }

    private async Task<Dictionary<Guid, TestDeIa.Shared.Responses.Pricing.PriceCartLineResponse>> ResolveProformaPricesAsync(
        ProformaRequest request, CancellationToken cancellationToken)
    {
        var result = await pricingService.ResolveAsync(new PriceCartRequest
        {
            ClienteId = request.ClienteId,
            Items = request.Detalles.GroupBy(x => x.ProductoId)
                .Select(group => new PriceCartLineRequest { ProductoId = group.Key, Cantidad = group.Sum(x => x.Cantidad) })
                .ToList()
        }, cancellationToken);
        return result.Items.ToDictionary(x => x.ProductoId);
    }

    private static Dictionary<ProformaDetalleRequest, decimal> AllocatePromotionDiscounts(
        IReadOnlyCollection<ProformaDetalleRequest> details,
        IReadOnlyDictionary<Guid, TestDeIa.Shared.Responses.Pricing.PriceCartLineResponse> prices)
    {
        var result = new Dictionary<ProformaDetalleRequest, decimal>();
        foreach (var productGroup in details.GroupBy(x => x.ProductoId))
        {
            if (!prices.TryGetValue(productGroup.Key, out var price) || price.Cantidad <= 0) continue;
            var rows = productGroup.ToArray();
            var remaining = price.DescuentoPromocion;
            for (var index = 0; index < rows.Length; index++)
            {
                var amount = index == rows.Length - 1 ? remaining :
                    Math.Round(price.DescuentoPromocion * rows[index].Cantidad / price.Cantidad, 2, MidpointRounding.AwayFromZero);
                result[rows[index]] = amount;
                remaining -= amount;
            }
        }
        return result;
    }

    private async Task AcquireConversionLockAsync(Guid empresaId, Guid proformaId, CancellationToken cancellationToken)
    {
        if (!string.Equals(dbContext.Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal))
            return;

        await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using DbCommand command = dbContext.Database.GetDbConnection().CreateCommand();
            command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; SELECT @result;";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@resource";
            parameter.Value = $"EasyMarket:ProformaConversion:{empresaId:N}:{proformaId:N}";
            command.Parameters.Add(parameter);
            var result = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            if (result < 0)
                throw new InvalidOperationException("La conversión de la proforma está ocupada. Actualiza el estado e inténtalo nuevamente.");
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }
    }

    /// <summary>Calcula el secuencial dentro de la empresa que crea la proforma; el bypass siempre contiene filtro explícito por EmpresaId.</summary>
    private async Task<string> GenerateNextSecuencialAsync(Guid empresaId, CancellationToken cancellationToken)
    {
        var lastSecuencial = await dbContext.Proformas
            .IgnoreQueryFilters()
            .Where(current => current.EmpresaId == empresaId)
            .OrderByDescending(current => current.Secuencial)
            .Select(current => current.Secuencial)
            .FirstOrDefaultAsync(cancellationToken);

        var next = long.TryParse(lastSecuencial, out var last)
            ? last + 1
            : 1;

        return next.ToString("000000000");
    }

    private async Task<IReadOnlyDictionary<Guid, bool>> EnsureStockAsync(ProformaEntity proforma, CancellationToken cancellationToken)
    {
        var productIds = proforma.Detalles.Select(current => current.ProductoId).Distinct().ToArray();
        var productos = await dbContext.Productos
            .AsNoTracking()
            .Where(current => current.EmpresaId == proforma.EmpresaId && productIds.Contains(current.Id))
            .ToDictionaryAsync(current => current.Id, cancellationToken);

        var stocks = await dbContext.ProductosBodega
            .AsNoTracking()
            .Where(current => current.EmpresaId == proforma.EmpresaId && current.BodegaId == proforma.BodegaId && productIds.Contains(current.ProductoId))
            .ToDictionaryAsync(current => current.ProductoId, cancellationToken);

        foreach (var detail in proforma.Detalles)
        {
            if (!productos.TryGetValue(detail.ProductoId, out var producto))
            {
                throw new InvalidOperationException("La proforma contiene productos no disponibles.");
            }

            if (!producto.ControlaStock)
            {
                continue;
            }

            var stock = stocks.TryGetValue(detail.ProductoId, out var existencia)
                ? existencia.StockActual
                : 0m;

            if (stock < detail.Cantidad)
            {
                throw new StockInsuficienteException($"No hay stock suficiente para {producto.Nombre}. Disponible: {stock:0.####}. Requerido: {detail.Cantidad:0.####}.");
            }
        }

        return productos.ToDictionary(item => item.Key, item => item.Value.ControlaStock);
    }

    private async Task EnsureReferencesAsync(
        Guid empresaId,
        Guid clienteId,
        Guid usuarioId,
        Guid bodegaId,
        IReadOnlyCollection<ProformaDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Clientes.AnyAsync(current => current.EmpresaId == empresaId && current.PersonaId == clienteId, cancellationToken))
        {
            throw new InvalidOperationException("El cliente seleccionado no existe en la empresa activa.");
        }

        if (usuarioId == Guid.Empty ||
            !await dbContext.SecurityUserEmpresas.AnyAsync(current => current.SecurityUserId == usuarioId && current.EmpresaId == empresaId, cancellationToken))
        {
            throw new InvalidOperationException("No se pudo validar el usuario dentro de la empresa activa.");
        }

        if (!await dbContext.Bodegas.AnyAsync(current => current.EmpresaId == empresaId && current.Id == bodegaId && current.IsActive, cancellationToken))
        {
            throw new InvalidOperationException("La bodega seleccionada no esta activa.");
        }

        var productIds = detalles.Select(current => current.ProductoId).Distinct().ToArray();
        var productCount = await dbContext.Productos.CountAsync(current => current.EmpresaId == empresaId && productIds.Contains(current.Id) && current.IsActive, cancellationToken);
        if (productCount != productIds.Length)
        {
            throw new InvalidOperationException("Uno o varios productos de la proforma no existen o estan inactivos.");
        }
    }

    private static void ValidateRequest(ProformaRequest request)
    {
        if (request.ClienteId == Guid.Empty)
        {
            throw new InvalidOperationException("Debe seleccionar un cliente para la proforma.");
        }

        if (request.BodegaId == Guid.Empty)
        {
            throw new InvalidOperationException("Debe seleccionar una bodega para la proforma.");
        }

        if (request.Detalles is null || request.Detalles.Count == 0)
        {
            throw new InvalidOperationException("La proforma debe tener al menos un detalle.");
        }

        foreach (var detail in request.Detalles)
        {
            _ = ProformaRules.CalculateLine(
                detail.ProductoId, detail.Cantidad, detail.PrecioUnitario, detail.Descuento, detail.TarifaIVA);
        }
    }

    private static EstadoProforma? ParseSearchStatus(string term)
    {
        if (Enum.TryParse<EstadoProforma>(term, true, out var named) && Enum.IsDefined(named)) return named;
        return int.TryParse(term, out var numeric) && Enum.IsDefined(typeof(EstadoProforma), numeric)
            ? (EstadoProforma)numeric
            : null;
    }

    private static void RecalculateTotals(ProformaEntity entity)
    {
        var totals = ProformaRules.CalculateTotals(entity.Detalles.Select(detail => new ProformaLineAmounts(
            detail.Cantidad, detail.PrecioUnitario, detail.Descuento, detail.TarifaIVA, detail.ValorIVA, detail.Subtotal)));
        entity.SubtotalSinImpuestos = totals.SubtotalSinImpuestos;
        entity.SubtotalIVA = totals.SubtotalIva;
        entity.DescuentoTotal = totals.DescuentoTotal;
        entity.Total = totals.Total;
    }

    private static string NormalizeSecuencial(string? secuencial)
    {
        var normalized = secuencial?.Trim() ?? string.Empty;
        if (normalized.Length > 9 || !normalized.All(char.IsDigit))
        {
            throw new InvalidOperationException("El secuencial de proforma debe contener hasta 9 digitos.");
        }

        return normalized.PadLeft(9, '0');
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private async Task<IReadOnlyCollection<ProformaResponse>> EnrichAsync(
        IReadOnlyCollection<ProformaEntity> entities, Guid empresaId, CancellationToken cancellationToken)
    {
        if (entities.Count == 0) return Array.Empty<ProformaResponse>();
        var customerIds = entities.Select(entity => entity.ClienteId).Distinct().ToArray();
        var warehouseIds = entities.Select(entity => entity.BodegaId).Distinct().ToArray();
        var userIds = entities.Select(entity => entity.UsuarioId).Distinct().ToArray();
        var productIds = entities.SelectMany(entity => entity.Detalles).Select(detail => detail.ProductoId).Distinct().ToArray();

        var customers = await dbContext.Clientes.AsNoTracking()
            .Where(client => client.EmpresaId == empresaId && customerIds.Contains(client.PersonaId))
            .Select(client => new PosClienteResponse
            {
                ClienteId = client.PersonaId,
                PersonaId = client.PersonaId,
                TipoIdentificacion = client.Persona.TipoIdentificacion,
                Identificacion = client.Persona.Identificacion,
                NombreCompleto = client.Persona.RazonSocialONombresCompletos,
                NombreComercial = client.Persona.NombreComercial,
                Email = !string.IsNullOrWhiteSpace(client.CorreoFacturacionElectronica)
                    ? client.CorreoFacturacionElectronica : client.Persona.CorreoElectronicoPrincipal,
                Telefono = client.Persona.TelefonoCelular,
                Direccion = client.Persona.DireccionPrincipal,
                HasClienteExtension = client.IsActive
            })
            .ToDictionaryAsync(item => item.PersonaId, cancellationToken);
        var warehouses = await dbContext.Bodegas.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && warehouseIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Nombre })
            .ToDictionaryAsync(item => item.Id, item => item.Nombre, cancellationToken);
        var users = await dbContext.SecurityUsers.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && userIds.Contains(item.Id))
            .Select(item => new { item.Id, item.DisplayName })
            .ToDictionaryAsync(item => item.Id, item => item.DisplayName, cancellationToken);
        var products = await dbContext.Productos.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && productIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Codigo, item.Nombre, item.ControlaStock })
            .ToDictionaryAsync(item => item.Id, item => (item.Codigo, item.Nombre, item.ControlaStock), cancellationToken);

        return entities.Select(entity => Map(entity, customers, warehouses, users, products)).ToArray();
    }

    private static ProformaResponse Map(
        ProformaEntity entity,
        IReadOnlyDictionary<Guid, PosClienteResponse>? customers = null,
        IReadOnlyDictionary<Guid, string>? warehouses = null,
        IReadOnlyDictionary<Guid, string>? users = null,
        IReadOnlyDictionary<Guid, (string Codigo, string Nombre, bool ControlaStock)>? products = null)
    {
        PosClienteResponse? customer = null;
        if (customers is not null)
        {
            customers.TryGetValue(entity.ClienteId, out customer);
        }
        return new ProformaResponse
        {
            Id = entity.Id,
            EmpresaId = entity.EmpresaId,
            ClienteId = entity.ClienteId,
            ClienteNombre = customer?.NombreCompleto ?? string.Empty,
            ClienteTipoIdentificacion = customer?.TipoIdentificacion ?? string.Empty,
            ClienteIdentificacion = customer?.Identificacion ?? string.Empty,
            ClienteEmail = customer?.Email,
            ClienteTelefono = customer?.Telefono,
            ClienteDireccion = customer?.Direccion,
            UsuarioId = entity.UsuarioId,
            UsuarioNombre = users is not null && users.TryGetValue(entity.UsuarioId, out var userName) ? userName : string.Empty,
            BodegaId = entity.BodegaId,
            BodegaNombre = warehouses is not null && warehouses.TryGetValue(entity.BodegaId, out var warehouseName) ? warehouseName : string.Empty,
            Secuencial = entity.Secuencial,
            FechaEmision = entity.FechaEmision.Date,
            FechaVencimiento = entity.FechaVencimiento?.Date,
            Estado = (int)entity.Estado,
            EstadoNombre = entity.Estado.ToString(),
            SubtotalSinImpuestos = entity.SubtotalSinImpuestos,
            SubtotalIVA = entity.SubtotalIVA,
            DescuentoTotal = entity.DescuentoTotal,
            Total = entity.Total,
            Observacion = entity.Observacion,
            FacturaId = entity.FacturaId,
            Detalles = entity.Detalles.Select(detail => new ProformaDetalleResponse
            {
                Id = detail.Id,
                ProductoId = detail.ProductoId,
                ProductoCodigo = products is not null && products.TryGetValue(detail.ProductoId, out var product) ? product.Codigo : string.Empty,
                ProductoNombre = products is not null && products.TryGetValue(detail.ProductoId, out product) ? product.Nombre : string.Empty,
                ControlaStock = products is not null && products.TryGetValue(detail.ProductoId, out product) && product.ControlaStock,
                Cantidad = detail.Cantidad,
                PrecioUnitario = detail.PrecioUnitario,
                Descuento = detail.Descuento,
                TarifaIVA = detail.TarifaIVA,
                ValorIVA = detail.ValorIVA,
                Subtotal = detail.Subtotal
            }).ToArray()
        };
    }
}
