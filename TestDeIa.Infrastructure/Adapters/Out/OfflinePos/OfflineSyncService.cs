using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Facturacion.Ports.In;
using TestDeIa.Application.Modules.OfflinePos.Ports.In;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Facturacion;
using TestDeIa.Shared.Requests.OfflinePos;
using TestDeIa.Shared.Responses.Facturacion;
using TestDeIa.Shared.Responses.OfflinePos;
using TestDeIa.Shared.Security;

namespace TestDeIa.Infrastructure.Adapters.Out.OfflinePos;

public sealed class OfflineSyncService(
    TestDeIaDbContext dbContext,
    IFacturacionUseCase facturacionUseCase,
    ITenantContextAccessor tenantContextAccessor,
    ILogger<OfflineSyncService> logger) : IOfflineSyncService
{
    /// <summary>
    /// Sincroniza únicamente ventas pertenecientes a la empresa autenticada. La cola offline
    /// es entrada no confiable: su EmpresaId se contrasta con el tenant del JWT antes de consultar
    /// facturas o existencias y no se usa IgnoreQueryFilters fuera de consultas con tenant explícito.
    /// </summary>
    public async Task<OfflineSyncResultResponse> SincronizarVentasOfflineAsync(
        IReadOnlyCollection<VentaOfflineQueueDto> ventas,
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.UtcNow;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var ordered = ventas.OrderBy(current => current.FechaHoraLocal).ToArray();
        var results = new List<OfflineSyncItemResultResponse>();
        var empresaActivaId = tenantContextAccessor.EmpresaId;

        logger.LogInformation(
            "Inicio sincronizacion POS offline. Cajeros={Cajeros}; Ventas={TotalVentas}; Inicio={InicioUtc}.",
            string.Join(",", ordered.SelectMany(current => current.Items.Select(item => item.UsuarioIdOperador)).Where(current => current.HasValue).Select(current => current!.Value).Distinct()),
            ordered.Length,
            startedAt);

        foreach (var venta in ordered)
        {
            try
            {
                if (!empresaActivaId.HasValue || empresaActivaId.Value == Guid.Empty || venta.EmpresaId == Guid.Empty || venta.EmpresaId != empresaActivaId.Value)
                {
                    results.Add(Failed(venta, "ErrorValidacion", "La venta offline no pertenece a la empresa activa."));
                    continue;
                }

                var validationError = ValidateOfflineSale(venta);
                if (validationError is not null)
                {
                    results.Add(Failed(venta, "ErrorValidacion", validationError));
                    continue;
                }

                var existing = await FindExistingOfflineInvoiceAsync(venta.EmpresaId, venta, cancellationToken);
                if (existing is not null)
                {
                    results.Add(new OfflineSyncItemResultResponse
                    {
                        LocalQueueId = venta.LocalQueueId,
                        Succeeded = true,
                        FacturaId = existing.Id,
                        NumeroComprobante = $"{existing.Establecimiento}-{existing.PuntoEmision}-{existing.Secuencial:000000000}",
                        Estado = "DuplicadoOmitido",
                        Mensaje = "Venta offline ya sincronizada previamente; no se duplico la factura."
                    });

                    logger.LogInformation(
                        "Venta offline {LocalQueueId} omitida por idempotencia. Factura existente {FacturaId}.",
                        venta.LocalQueueId,
                        existing.Id);

                    continue;
                }

                var stockConflict = await FindStockConflictAsync(venta.EmpresaId, venta, cancellationToken);
                if (!string.IsNullOrWhiteSpace(stockConflict))
                {
                    results.Add(Failed(venta, "PendienteAjuste", stockConflict));
                    logger.LogWarning(
                        "Venta offline {LocalQueueId} marcada PendienteAjuste por conflicto de stock: {Conflicto}.",
                        venta.LocalQueueId,
                        stockConflict);

                    continue;
                }

                var request = new EmitirFacturaRequest
                {
                    OfflineOperacionId = venta.LocalQueueId,
                    ClienteId = venta.ClienteId,
                    BodegaId = venta.BodegaId,
                    Establecimiento = venta.Establecimiento,
                    PuntoEmision = venta.PuntoEmision,
                    FormaPago = venta.FormaPago,
                    MontoRecibido = venta.MontoRecibido,
                    VueltoEntregado = venta.VueltoEntregado,
                    Observacion = BuildOfflineObservation(venta),
                    Items = venta.Items.Select(current => new EmitirFacturaDetalleRequest
                    {
                        ProductoId = current.ProductoId,
                        Cantidad = current.Cantidad,
                        Descuento = current.Descuento,
                        PrecioUnitarioOverride = current.PrecioUnitario,
                        UsuarioIdOperador = current.UsuarioIdOperador
                    }).ToArray()
                };

                var response = await facturacionUseCase.EmitirFacturaAsync(request, cancellationToken);
                results.Add(new OfflineSyncItemResultResponse
                {
                    LocalQueueId = venta.LocalQueueId,
                    Succeeded = true,
                    FacturaId = response.FacturaId,
                    NumeroComprobante = response.NumeroComprobante,
                    Estado = response.Estado,
                    Mensaje = response.Mensaje
                });

                logger.LogInformation(
                    "Venta offline {LocalQueueId} sincronizada como factura {FacturaId}.",
                    venta.LocalQueueId,
                    response.FacturaId);
            }
            catch (StockInsuficienteException exception)
            {
                results.Add(Failed(venta, "ConflictoStock", exception.Message));
                logger.LogWarning(exception, "Venta offline {LocalQueueId} con conflicto de stock.", venta.LocalQueueId);
            }
            catch (InvalidOperationException exception)
            {
                results.Add(Failed(venta, "ErrorValidacion", exception.Message));
                logger.LogWarning(exception, "Venta offline {LocalQueueId} con error de validacion.", venta.LocalQueueId);
            }
            catch (DbUpdateException exception)
            {
                // La restricción única de (EmpresaId, OfflineOperacionId) es la autoridad final
                // ante dos reintentos simultáneos. Si la otra petición ya guardó la factura,
                // el reintento se confirma como exitoso sin emitir otra.
                dbContext.ChangeTracker.Clear();
                var existing = await FindExistingOfflineInvoiceAsync(venta.EmpresaId, venta, cancellationToken);
                if (existing is not null)
                {
                    results.Add(ToExistingResult(venta, existing));
                    logger.LogInformation("Venta offline {LocalQueueId} confirmada tras conflicto de idempotencia.", venta.LocalQueueId);
                    continue;
                }

                results.Add(Failed(venta, "ErrorPersistencia", "No se pudo guardar la venta en el servidor. Se conserva en la cola local para reintentar."));
                logger.LogError(exception, "Fallo de persistencia al sincronizar venta offline {LocalQueueId}.", venta.LocalQueueId);
            }
            catch (Exception exception)
            {
                results.Add(Failed(venta, "Error", exception.Message));
                logger.LogError(exception, "Venta offline {LocalQueueId} no pudo sincronizarse.", venta.LocalQueueId);
            }
        }

        watch.Stop();
        logger.LogInformation(
            "Fin sincronizacion POS offline. Ventas={TotalVentas}; Procesadas={Procesadas}; Conflictos={Conflictos}; Errores={Errores}; DuracionMs={DuracionMs}.",
            ordered.Length,
            results.Count(current => current.Succeeded),
            results.Count(current => current.Estado is "ConflictoStock" or "PendienteAjuste"),
            results.Count(current => !current.Succeeded && current.Estado is not "ConflictoStock" and not "PendienteAjuste"),
            watch.ElapsedMilliseconds);

        return new OfflineSyncResultResponse
        {
            Recibidas = ordered.Length,
            Procesadas = results.Count(current => current.Succeeded),
            ConflictosStock = results.Count(current => current.Estado is "ConflictoStock" or "PendienteAjuste"),
            ErroresValidacion = results.Count(current => !current.Succeeded && current.Estado is not "ConflictoStock" and not "PendienteAjuste"),
            Resultados = results
        };
    }

    public async Task<PosOfflineCatalogoCacheResponse> ObtenerCatalogoPosOfflineAsync(
        Guid? bodegaId = null,
        CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId;
        if (!empresaId.HasValue || empresaId.Value == Guid.Empty)
            throw new InvalidOperationException("Se requiere una empresa activa válida para preparar la caché offline del POS.");

        var productosQuery = dbContext.Productos
            .AsNoTracking()
            .Include(current => current.ProductosBodega)
            .Where(current => current.EmpresaId == empresaId.Value && current.IsActive);

        if (bodegaId.HasValue && bodegaId.Value != Guid.Empty)
        {
            productosQuery = productosQuery.Where(current =>
                !current.ControlaStock ||
                current.ProductosBodega.Any(stock => stock.BodegaId == bodegaId.Value));
        }

        var productos = await productosQuery
            .OrderBy(current => current.Nombre)
            .Take(1000)
            .Select(current => new StockLocalCacheDto
            {
                EmpresaId = current.EmpresaId,
                BodegaId = bodegaId ?? current.ProductosBodega.OrderByDescending(stock => stock.StockActual).Select(stock => stock.BodegaId).FirstOrDefault(),
                ProductoId = current.Id,
                CodigoBarra = current.Codigo,
                Nombre = current.Nombre,
                Precio = current.PrecioVenta,
                TarifaIVA = current.PorcentajeIva,
                StockDisponible = bodegaId.HasValue
                    ? current.ProductosBodega.Where(stock => stock.BodegaId == bodegaId.Value).Select(stock => stock.StockActual).FirstOrDefault()
                    : current.ProductosBodega.Sum(stock => stock.StockActual),
                ControlaStock = current.ControlaStock,
                CachedAt = DateTimeOffset.UtcNow
            })
            .ToArrayAsync(cancellationToken);

        var clientes = await dbContext.Clientes
            .AsNoTracking()
            .Include(current => current.Persona)
            .Where(current => current.EmpresaId == empresaId.Value && current.IsActive)
            .OrderBy(current => current.Persona.RazonSocialONombresCompletos)
            .Take(500)
            .Select(current => new PosClienteResponse
            {
                ClienteId = current.PersonaId,
                PersonaId = current.PersonaId,
                TipoIdentificacion = current.Persona.TipoIdentificacion,
                Identificacion = current.Persona.Identificacion,
                NombreCompleto = current.Persona.RazonSocialONombresCompletos,
                NombreComercial = current.Persona.NombreComercial,
                Email = current.Persona.CorreoElectronicoPrincipal,
                Telefono = current.Persona.TelefonoCelular,
                Direccion = current.Persona.DireccionPrincipal,
                HasClienteExtension = true
            })
            .ToArrayAsync(cancellationToken);

        return new PosOfflineCatalogoCacheResponse
        {
            EmpresaId = empresaId.Value,
            GeneratedAt = DateTimeOffset.UtcNow,
            Productos = productos,
            Clientes = clientes
        };
    }

    private static OfflineSyncItemResultResponse Failed(VentaOfflineQueueDto venta, string estado, string message)
    {
        return new OfflineSyncItemResultResponse
        {
            LocalQueueId = venta.LocalQueueId,
            Succeeded = false,
            Estado = estado,
            Mensaje = message
        };
    }

    private static OfflineSyncItemResultResponse ToExistingResult(VentaOfflineQueueDto venta, FacturaEntity existing) => new()
    {
        LocalQueueId = venta.LocalQueueId,
        Succeeded = true,
        FacturaId = existing.Id,
        NumeroComprobante = $"{existing.Establecimiento}-{existing.PuntoEmision}-{existing.Secuencial:000000000}",
        Estado = existing.Estado.ToString(),
        Mensaje = "La venta offline ya está registrada; se confirma sin crear una segunda factura."
    };

    private static string? ValidateOfflineSale(VentaOfflineQueueDto venta)
    {
        if (venta.LocalQueueId == Guid.Empty)
            return "La venta offline no tiene un identificador de operación válido.";
        if (venta.ClienteId == Guid.Empty || venta.BodegaId == Guid.Empty)
            return "La venta offline requiere un cliente y una bodega válidos.";
        if (!IsThreeDigitCode(venta.Establecimiento) || !IsThreeDigitCode(venta.PuntoEmision))
            return "El punto de emisión de la venta offline no es válido.";
        if (string.IsNullOrWhiteSpace(venta.FormaPago) || venta.Items.Count == 0)
            return "La venta offline requiere forma de pago y al menos un producto.";
        if (venta.Items.Any(item => item.ProductoId == Guid.Empty || item.Cantidad <= 0 || item.PrecioUnitario < 0 || item.Descuento < 0))
            return "La venta offline contiene cantidades, precios, descuentos o productos no válidos.";
        if (venta.Items.Any(item => item.Descuento > Math.Round(item.Cantidad * item.PrecioUnitario, 2)))
            return "El descuento de una línea offline no puede superar su subtotal.";
        return null;
    }

    private static bool IsThreeDigitCode(string? value) =>
        value is { Length: 3 } && value.All(char.IsDigit);

    private static string BuildOfflineObservation(VentaOfflineQueueDto venta)
    {
        var marker = $"Venta offline {venta.LocalQueueId:N} registrada localmente {venta.FechaHoraLocal:yyyy-MM-dd HH:mm:ss}. Referencia local: {venta.FirmaPreliminarLocal}";
        return string.IsNullOrWhiteSpace(venta.Observacion)
            ? marker
            : $"{venta.Observacion} | {marker}";
    }

    /// <summary>
    /// Desactiva el filtro global solo para consultar la clave idempotente offline,
    /// manteniendo obligatorio el predicado explícito por EmpresaId.
    /// </summary>
    private async Task<FacturaEntity?> FindExistingOfflineInvoiceAsync(Guid empresaId, VentaOfflineQueueDto venta, CancellationToken cancellationToken)
    {
        return await dbContext.Facturas
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(current => current.EmpresaId == empresaId && current.OfflineOperacionId == venta.LocalQueueId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Consulta el punto de emisión y la existencia de una operación offline. Se desactivan los
    /// filtros globales porque el adaptador procesa el tenant explícito del JWT, por lo que cada
    /// consulta incluye EmpresaId y, para inventario, BodegaId y los productos de la venta.
    /// </summary>
    private async Task<string?> FindStockConflictAsync(Guid empresaId, VentaOfflineQueueDto venta, CancellationToken cancellationToken)
    {
        var productIds = venta.Items.Select(current => current.ProductoId).Distinct().ToArray();
        var point = await dbContext.EmpresaPuntosEmision
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(current => current.EmpresaEmisoraId == empresaId &&
                current.Establecimiento == venta.Establecimiento &&
                current.PuntoEmision == venta.PuntoEmision)
            .Select(current => new { current.BodegaId })
            .SingleOrDefaultAsync(cancellationToken);
        if (point is null || point.BodegaId != venta.BodegaId)
            return "El punto de emisión no pertenece a la empresa activa o está asociado a otra bodega. Revisa la venta antes de sincronizar.";

        var products = await dbContext.Productos
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(current => current.EmpresaId == empresaId && productIds.Contains(current.Id) && current.IsActive)
            .Select(current => new { current.Id, current.Nombre, current.PrecioVenta, current.PorcentajeIva, current.ControlaStock })
            .ToDictionaryAsync(current => current.Id, cancellationToken);

        var userId = tenantContextAccessor.UserId;
        var canOverrideServicePrice = false;
        if (userId.HasValue && userId.Value != Guid.Empty)
        {
            canOverrideServicePrice = await dbContext.SecurityUserRoles
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(link => link.UserId == userId.Value && link.Role.IsActive &&
                    (link.Role.EmpresaId == null || link.Role.EmpresaId == empresaId) &&
                    (link.Role.Name == SecurityRoleNames.SuperAdministrador ||
                     link.Role.Name == SecurityRoleNames.Administrador ||
                     link.Role.Name == SecurityRoleNames.AdministradorSistema ||
                     link.Role.Name == SecurityRoleNames.AdministradorEmpresa), cancellationToken);
        }

        foreach (var item in venta.Items)
        {
            if (!products.TryGetValue(item.ProductoId, out var product))
                return "Uno o más productos ya no están activos en esta empresa. Revisa la venta offline.";
            if (Math.Round(item.PrecioUnitario, 2) != Math.Round(product.PrecioVenta, 2) &&
                (product.ControlaStock || !canOverrideServicePrice))
                return $"El precio de {product.Nombre} cambió desde que se guardó la venta offline. Actualiza y revisa la venta antes de emitir.";
        }

        var expectedTotal = venta.Items
            .GroupBy(item => new { item.ProductoId, item.UsuarioIdOperador })
            .Sum(group =>
            {
                var product = products[group.Key.ProductoId];
                var unitPrice = product.ControlaStock || !canOverrideServicePrice
                    ? product.PrecioVenta
                    : group.Select(item => item.PrecioUnitario).Last();
                var gross = Math.Round(group.Sum(item => item.Cantidad) * unitPrice, 2);
                var discount = Math.Round(group.Sum(item => item.Descuento), 2);
                var subtotal = gross - discount;
                return subtotal + Math.Round(subtotal * product.PorcentajeIva / 100m, 2);
            });
        if (venta.TotalEstimado > 0m && Math.Round(venta.TotalEstimado, 2) != Math.Round(expectedTotal, 2))
            return "El total calculado por el servidor no coincide con el total guardado offline. Revisa precios, descuentos e impuestos antes de emitir.";

        var stockByProduct = await dbContext.ProductosBodega
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(current => current.EmpresaId == empresaId && current.BodegaId == venta.BodegaId && productIds.Contains(current.ProductoId))
            .Select(current => new
            {
                current.ProductoId,
                current.StockActual,
                current.Producto.Nombre,
                current.Producto.ControlaStock
            })
            .ToDictionaryAsync(current => current.ProductoId, cancellationToken);

        foreach (var item in venta.Items)
        {
            if (!stockByProduct.TryGetValue(item.ProductoId, out var stock))
            {
                if (products[item.ProductoId].ControlaStock)
                    return $"No existe una existencia configurada para {products[item.ProductoId].Nombre} en la bodega de la venta offline.";
                continue;
            }

            if (stock.ControlaStock && stock.StockActual < item.Cantidad)
            {
                return $"Stock insuficiente para {stock.Nombre}. Disponible servidor: {stock.StockActual:0.####}; solicitado offline: {item.Cantidad:0.####}.";
            }
        }

        return null;
    }
}
