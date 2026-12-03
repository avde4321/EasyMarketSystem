using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data.Common;
using Microsoft.Extensions.Logging;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Facturacion.Ports.In;
using TestDeIa.Application.Modules.Proformas.Ports.In;
using TestDeIa.Application.Modules.Security.Ports.Out;
using TestDeIa.Domain.Modules.Proformas.Enums;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Facturacion;
using TestDeIa.Shared.Requests.Proformas;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Facturacion;
using TestDeIa.Shared.Responses.Proformas;

namespace TestDeIa.Infrastructure.Adapters.Out.Proformas;

public sealed class ProformaService(
    TestDeIaDbContext dbContext,
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserAccessor currentUserAccessor,
    IFacturacionUseCase facturacionUseCase,
    ILogger<ProformaService> logger) : IProformaService
{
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
            Estado = ParseCreateState(request.Estado),
            Observacion = NormalizeOptional(request.Observacion),
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var detail in request.Detalles)
        {
            var subtotal = CalculateLineSubtotal(detail.Cantidad, detail.PrecioUnitario, detail.Descuento);
            var iva = CalculateLineTax(subtotal, detail.TarifaIVA);
            entity.Detalles.Add(new ProformaDetalleEntity
            {
                Id = Guid.NewGuid(),
                ProformaId = entity.Id,
                ProductoId = detail.ProductoId,
                Cantidad = Round(detail.Cantidad),
                PrecioUnitario = Round(detail.PrecioUnitario),
                Descuento = Round(detail.Descuento),
                TarifaIVA = Round(detail.TarifaIVA),
                ValorIVA = iva,
                Subtotal = subtotal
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

        EnsureEditableStateTransition(entity.Estado, request.Estado);

        await EnsureReferencesAsync(empresaId, request.ClienteId, currentUserAccessor.GetRequiredUserId(), request.BodegaId, request.Detalles, cancellationToken);

        entity.ClienteId = request.ClienteId;
        entity.BodegaId = request.BodegaId;
        entity.FechaEmision = new DateTimeOffset(DateTime.SpecifyKind(request.FechaEmision.Date, DateTimeKind.Unspecified), TimeSpan.Zero);
        entity.FechaVencimiento = request.FechaVencimiento.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(request.FechaVencimiento.Value.Date, DateTimeKind.Unspecified), TimeSpan.Zero)
            : null;
        entity.Estado = ParseUpdateState(entity.Estado, request.Estado);
        entity.Observacion = NormalizeOptional(request.Observacion);
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        dbContext.ProformaDetalles.RemoveRange(entity.Detalles);
        entity.Detalles.Clear();

        foreach (var detail in request.Detalles)
        {
            var subtotal = CalculateLineSubtotal(detail.Cantidad, detail.PrecioUnitario, detail.Descuento);
            entity.Detalles.Add(new ProformaDetalleEntity
            {
                Id = Guid.NewGuid(),
                ProformaId = entity.Id,
                ProductoId = detail.ProductoId,
                Cantidad = Round(detail.Cantidad),
                PrecioUnitario = Round(detail.PrecioUnitario),
                Descuento = Round(detail.Descuento),
                TarifaIVA = Round(detail.TarifaIVA),
                ValorIVA = CalculateLineTax(subtotal, detail.TarifaIVA),
                Subtotal = subtotal
            });
        }

        RecalculateTotals(entity);

        await dbContext.SaveChangesAsync(cancellationToken);
        var response = await GetByIdAsync(entity.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<bool> AnularAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var empresaId = ResolveEmpresaId();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await AcquireConversionLockAsync(empresaId, id, cancellationToken);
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
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await AcquireConversionLockAsync(empresaActivaId, request.ProformaId, cancellationToken);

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

        logger.LogInformation(
            "Proforma {ProformaId} convertida a factura {FacturaId}.",
            proforma.Id,
            factura.FacturaId);

        return factura;
    }

    private Guid ResolveEmpresaId()
    {
        return tenantContextAccessor.EmpresaId
            ?? currentUserAccessor.GetRequiredEmpresaId();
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

        if (request.Detalles.Any(current => current.ProductoId == Guid.Empty || current.Cantidad <= 0 || current.PrecioUnitario < 0 || current.Descuento < 0 || current.Descuento > current.Cantidad * current.PrecioUnitario || current.TarifaIVA < 0 || current.TarifaIVA > 100))
        {
            throw new InvalidOperationException("La proforma contiene detalles invalidos.");
        }
    }

    private static EstadoProforma? ParseSearchStatus(string term)
    {
        if (Enum.TryParse<EstadoProforma>(term, true, out var named) && Enum.IsDefined(named)) return named;
        return int.TryParse(term, out var numeric) && Enum.IsDefined(typeof(EstadoProforma), numeric)
            ? (EstadoProforma)numeric
            : null;
    }

    private static EstadoProforma ParseCreateState(int value)
    {
        var state = (EstadoProforma)value;
        if (!Enum.IsDefined(typeof(EstadoProforma), value) || state is not (EstadoProforma.Borrador or EstadoProforma.Pendiente))
            throw new InvalidOperationException("Una proforma nueva solo puede crearse como Borrador o Pendiente. Facturada se asigna exclusivamente al convertirla a factura.");
        return state;
    }

    private static EstadoProforma ParseUpdateState(EstadoProforma current, int requested)
    {
        if (!Enum.IsDefined(typeof(EstadoProforma), requested))
            throw new InvalidOperationException("El estado solicitado no es válido.");
        var target = (EstadoProforma)requested;
        var allowed = current == target || (current == EstadoProforma.Borrador && target == EstadoProforma.Pendiente);
        if (!allowed)
            throw new InvalidOperationException("Transición de estado no permitida. Use Convertir para facturar o Anular para cancelar la proforma.");
        return target;
    }

    private static void EnsureEditableStateTransition(EstadoProforma current, int requested)
    {
        if (current is EstadoProforma.Facturada or EstadoProforma.Anulada)
            throw new InvalidOperationException("Una proforma facturada o anulada no se puede editar.");
        _ = ParseUpdateState(current, requested);
    }

    private static decimal CalculateLineSubtotal(decimal quantity, decimal unitPrice, decimal discount) =>
        Round((quantity * unitPrice) - discount);

    private static decimal CalculateLineTax(decimal subtotal, decimal taxRate) => Round(subtotal * taxRate / 100m);

    private static void RecalculateTotals(ProformaEntity entity)
    {
        entity.SubtotalSinImpuestos = Round(entity.Detalles.Sum(detail => detail.Subtotal));
        entity.SubtotalIVA = Round(entity.Detalles.Sum(detail => detail.ValorIVA));
        entity.DescuentoTotal = Round(entity.Detalles.Sum(detail => detail.Descuento));
        entity.Total = Round(entity.SubtotalSinImpuestos + entity.SubtotalIVA);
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

    private static decimal Round(decimal value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);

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
