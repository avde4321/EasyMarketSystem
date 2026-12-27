using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Inventario.Ports.Out;
using TestDeIa.Domain.Modules.Inventario;
using TestDeIa.Domain.Modules.Inventario.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Inventario;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Inventario;

namespace TestDeIa.Infrastructure.Adapters.Out.Inventario;

public sealed class EfInventarioRepository : IInventarioRepository
{
    private const int MaxConcurrencyRetries = 8;
    private const string PrincipalBodegaName = "Principal";
    private readonly TestDeIaDbContext dbContext;
    private readonly ITenantContextAccessor tenantContextAccessor;
    private readonly ILogger<EfInventarioRepository> logger;

    public EfInventarioRepository(
        TestDeIaDbContext dbContext,
        ITenantContextAccessor tenantContextAccessor,
        ILogger<EfInventarioRepository> logger)
    {
        this.dbContext = dbContext;
        this.tenantContextAccessor = tenantContextAccessor;
        this.logger = logger;
    }

    public async Task<IReadOnlyCollection<Bodega>> GetBodegasAsync(CancellationToken cancellationToken = default)
    {
        var bodegas = await dbContext.Bodegas
            .AsNoTracking()
            .OrderByDescending(bodega => bodega.Nombre == PrincipalBodegaName)
            .ThenBy(bodega => bodega.Nombre)
            .ToListAsync(cancellationToken);

        return bodegas.Select(MapBodega).ToArray();
    }

    public async Task<Bodega?> GetBodegaByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var bodega = await dbContext.Bodegas
            .AsNoTracking()
            .FirstOrDefaultAsync(current => current.Id == id, cancellationToken);

        return bodega is null ? null : MapBodega(bodega);
    }

    public Task<bool> ExistsBodegaNombreAsync(string nombre, Guid? excludedId = null, CancellationToken cancellationToken = default)
    {
        var normalizedNombre = nombre.Trim();

        return dbContext.Bodegas.AnyAsync(
            current => current.Nombre == normalizedNombre &&
                       (!excludedId.HasValue || current.Id != excludedId.Value),
            cancellationToken);
    }

    public Task<bool> ExistsBodegaCodigoAsync(string codigo, Guid? excludedId = null, CancellationToken cancellationToken = default)
    {
        var normalizedCodigo = codigo.Trim();

        return dbContext.Bodegas.AnyAsync(
            current => current.Codigo == normalizedCodigo &&
                       (!excludedId.HasValue || current.Id != excludedId.Value),
            cancellationToken);
    }

    public async Task<Bodega> CreateBodegaAsync(Bodega bodega, CancellationToken cancellationToken = default)
    {
        var entity = new BodegaEntity
        {
            Id = bodega.Id,
            EmpresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa para la bodega."),
            Codigo = bodega.Codigo,
            Nombre = bodega.Nombre,
            Direccion = bodega.Direccion,
            EsPrincipal = bodega.EsPrincipal,
            IsActive = bodega.IsActive,
            CreatedAt = bodega.CreatedAt,
            UpdatedAt = bodega.UpdatedAt
        };

        if (entity.EsPrincipal)
        {
            await dbContext.Bodegas
                .Where(current => current.EmpresaId == entity.EmpresaId && current.Id != entity.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(current => current.EsPrincipal, false), cancellationToken);
        }

        dbContext.Bodegas.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapBodega(entity);
    }

    public async Task<Bodega?> UpdateBodegaAsync(Bodega bodega, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Bodegas
            .FirstOrDefaultAsync(current => current.Id == bodega.Id, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        var empresaId = entity.EmpresaId;
        if (bodega.EsPrincipal)
        {
            await dbContext.Bodegas
                .Where(current => current.EmpresaId == empresaId && current.Id != entity.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(current => current.EsPrincipal, false), cancellationToken);
        }

        entity.Codigo = bodega.Codigo;
        entity.Nombre = bodega.Nombre;
        entity.Direccion = bodega.Direccion;
        entity.EsPrincipal = bodega.EsPrincipal;
        entity.IsActive = bodega.IsActive;
        entity.UpdatedAt = bodega.UpdatedAt;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapBodega(entity);
    }

    public async Task<PagedResultResponse<Producto>> GetProductosPagedAsync(string? term, int skip, int take, Guid? bodegaId = null, CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId
            ?? throw new InvalidOperationException("No existe una empresa activa para consultar productos.");
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 50);

        var query = BuildProductReadQuery(empresaId, term, bodegaId);

        var totalCount = await query.CountAsync(cancellationToken);
        var productos = await query
            .OrderBy(producto => producto.Nombre)
            .ThenBy(producto => producto.Id)
            .Skip(skip)
            .Take(take)
            .Select(producto => new ProductoPageProjection
            {
                Id = producto.Id,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                Descripcion = producto.Descripcion,
                CategoriaId = producto.CategoriaId,
                UnidadMedida = producto.UnidadMedida,
                NaturalezaItem = producto.NaturalezaItem,
                CodigoIva = producto.CodigoIva,
                PorcentajeIva = producto.PorcentajeIva,
                PrecioVenta = producto.PrecioVenta,
                CostoReferencial = producto.CostoReferencial,
                StockActual = bodegaId.HasValue && bodegaId.Value != Guid.Empty
                    ? producto.ProductosBodega
                        .Where(stock => stock.EmpresaId == empresaId && stock.BodegaId == bodegaId.Value)
                        .Select(stock => (decimal?)stock.StockActual)
                        .FirstOrDefault() ?? 0m
                    : producto.ProductosBodega
                        .Where(stock => stock.EmpresaId == empresaId)
                        .Select(stock => (decimal?)stock.StockActual)
                        .Sum() ?? 0m,
                StockMinimo = producto.StockMinimo,
                CostoPromedio = producto.CostoPromedio,
                ControlaStock = producto.ControlaStock,
                AplicaComision = producto.AplicaComision,
                TipoComision = producto.TipoComision,
                ValorComision = producto.ValorComision,
                IsActive = producto.IsActive,
                CreatedAt = producto.CreatedAt,
                UpdatedAt = producto.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        return new PagedResultResponse<Producto>
        {
            Items = productos.Select(MapProducto).ToArray(),
            TotalCount = totalCount,
            Skip = skip,
            Take = take
        };
    }

    public async Task<PagedResultResponse<ProductoInventarioListaResponse>> GetProductosConsultaPagedAsync(
        string? term,
        int skip,
        int take,
        Guid? bodegaId = null,
        CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId
            ?? throw new InvalidOperationException("No existe una empresa activa para consultar productos.");
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 50);

        var query = BuildProductReadQuery(empresaId, term, bodegaId)
            .Where(producto => producto.ControlaStock || producto.NaturalezaItem.ToUpper() == "MERCADERIA");

        var totalCount = await query.CountAsync(cancellationToken);
        var productos = await query
            .OrderBy(producto => producto.Nombre)
            .ThenBy(producto => producto.Id)
            .Skip(skip)
            .Take(take)
            .Select(producto => new ProductoInventarioListaResponse
            {
                Id = producto.Id,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                CategoriaId = producto.CategoriaId,
                UnidadMedida = producto.UnidadMedida,
                NaturalezaItem = producto.NaturalezaItem,
                StockActual = bodegaId.HasValue && bodegaId.Value != Guid.Empty
                    ? producto.ProductosBodega
                        .Where(stock => stock.EmpresaId == empresaId && stock.BodegaId == bodegaId.Value)
                        .Select(stock => (decimal?)stock.StockActual)
                        .FirstOrDefault() ?? 0m
                    : producto.ProductosBodega
                        .Where(stock => stock.EmpresaId == empresaId)
                        .Select(stock => (decimal?)stock.StockActual)
                        .Sum() ?? 0m,
                StockMinimo = producto.StockMinimo,
                CostoPromedio = producto.CostoPromedio,
                ControlaStock = producto.ControlaStock
            })
            .ToListAsync(cancellationToken);

        return new PagedResultResponse<ProductoInventarioListaResponse>
        {
            Items = productos,
            TotalCount = totalCount,
            Skip = skip,
            Take = take
        };
    }

    public async Task<InventarioConsultaResumenResponse> GetResumenConsultaAsync(
        string? term,
        Guid? bodegaId = null,
        CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId
            ?? throw new InvalidOperationException("No existe una empresa activa para consultar el inventario.");
        var query = BuildProductReadQuery(empresaId, term, bodegaId)
            .Where(producto => producto.ControlaStock || producto.NaturalezaItem.ToUpper() == "MERCADERIA")
            .Select(producto => new
            {
                producto.CostoPromedio,
                producto.StockMinimo,
                StockActual = bodegaId.HasValue && bodegaId.Value != Guid.Empty
                    ? producto.ProductosBodega
                        .Where(stock => stock.EmpresaId == empresaId && stock.BodegaId == bodegaId.Value)
                        .Select(stock => (decimal?)stock.StockActual)
                        .FirstOrDefault() ?? 0m
                    : producto.ProductosBodega
                        .Where(stock => stock.EmpresaId == empresaId)
                        .Select(stock => (decimal?)stock.StockActual)
                        .Sum() ?? 0m
            });

        return await query
            .GroupBy(_ => 1)
            .Select(group => new InventarioConsultaResumenResponse
            {
                ValorTotalInventario = group.Sum(producto => producto.CostoPromedio * producto.StockActual),
                ItemsCriticos = group.Count(producto =>
                    producto.StockActual > 0 &&
                    producto.StockMinimo.HasValue &&
                    producto.StockActual <= producto.StockMinimo.Value),
                ProductosAgotados = group.Count(producto => producto.StockActual == 0)
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? new InventarioConsultaResumenResponse();
    }

    public async Task<Producto?> GetProductoByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var producto = await dbContext.Productos
            .AsNoTracking()
            .Include(current => current.ProductosBodega)
            .FirstOrDefaultAsync(current => current.Id == id, cancellationToken);

        return producto is null ? null : MapProducto(producto);
    }

    public Task<bool> ExistsProductoCodigoAsync(
        string codigo,
        Guid? excludedId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedCodigo = codigo.Trim();

        return dbContext.Productos.AnyAsync(
            producto =>
                producto.Codigo == normalizedCodigo &&
                (!excludedId.HasValue || producto.Id != excludedId.Value),
            cancellationToken);
    }

    public async Task<Producto> CreateProductoAsync(
        Producto producto,
        decimal stockInicial,
        decimal costoInicial,
        CancellationToken cancellationToken = default)
    {
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var entity = MapProductoEntity(producto);
        dbContext.Productos.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (producto.ControlaStock)
        {
            var principalBodega = await GetOrCreatePrincipalBodegaAsync(cancellationToken);
            var existenciaPrincipal = await GetOrCreateProductoBodegaAsync(entity, principalBodega, cancellationToken);

            if (stockInicial > 0)
            {
                RegistrarMovimientoInternal(
                    entity,
                    existenciaPrincipal,
                    principalBodega,
                    TipoMovimientoInventario.EntradaCompra,
                    "Stock inicial",
                    "INICIAL",
                    stockInicial,
                    costoInicial,
                    recalcularCostoPromedioEnEntrada: true);

                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return await GetProductoByIdAsync(entity.Id, cancellationToken) ?? MapProducto(entity);
    }

    public async Task<Producto?> UpdateProductoAsync(Producto producto, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Productos
            .FirstOrDefaultAsync(current => current.Id == producto.Id, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        entity.Codigo = producto.Codigo;
        entity.Nombre = producto.Nombre;
        entity.Descripcion = producto.Descripcion;
        entity.CodigoIva = producto.CodigoIva;
        entity.PorcentajeIva = producto.PorcentajeIva;
        entity.PrecioVenta = producto.PrecioVenta;
        entity.StockMinimo = producto.StockMinimo;
        entity.IsActive = producto.IsActive;
        entity.ControlaStock = producto.ControlaStock;
        entity.AplicaComision = producto.AplicaComision;
        entity.TipoComision = producto.TipoComision;
        entity.ValorComision = producto.ValorComision;
        entity.UpdatedAt = producto.UpdatedAt;

        await dbContext.SaveChangesAsync(cancellationToken);
        return await GetProductoByIdAsync(entity.Id, cancellationToken);
    }

    public async Task<IReadOnlyCollection<KardexMovimiento>> GetKardexAsync(Guid productoId, Guid? bodegaId = null, CancellationToken cancellationToken = default, DateTimeOffset? desde = null, DateTimeOffset? hastaExclusivo = null)
    {
        var query = dbContext.KardexMovimientos
            .AsNoTracking()
            .Include(movimiento => movimiento.Bodega)
            .Where(movimiento => movimiento.ProductoId == productoId);

        if (desde.HasValue) query = query.Where(movimiento => movimiento.FechaMovimiento >= desde.Value);
        if (hastaExclusivo.HasValue) query = query.Where(movimiento => movimiento.FechaMovimiento < hastaExclusivo.Value);

        if (bodegaId.HasValue && bodegaId.Value != Guid.Empty)
        {
            query = query.Where(movimiento => movimiento.BodegaId == bodegaId.Value);
        }

        var movimientos = await query
            .OrderByDescending(movimiento => movimiento.FechaMovimiento)
            .ToListAsync(cancellationToken);

        return movimientos.Select(MapKardex).ToArray();
    }

    public async Task<IReadOnlyCollection<StockDisponibleBodegaResponse>> GetDisponibilidadEnOtrasBodegasAsync(
        Guid productoId,
        Guid? bodegaActualId = null,
        CancellationToken cancellationToken = default)
    {
        var producto = await dbContext.Productos
            .AsNoTracking()
            .FirstOrDefaultAsync(current => current.Id == productoId && current.IsActive, cancellationToken)
            ?? throw new InvalidOperationException("No se encontro el producto para consultar disponibilidad.");

        if (!producto.ControlaStock)
        {
            return Array.Empty<StockDisponibleBodegaResponse>();
        }

        var query = dbContext.ProductosBodega
            .AsNoTracking()
            .Include(current => current.Bodega)
            .Where(current =>
                current.ProductoId == productoId &&
                current.StockActual > 0 &&
                current.Bodega.IsActive);

        if (bodegaActualId.HasValue && bodegaActualId.Value != Guid.Empty)
        {
            query = query.Where(current => current.BodegaId != bodegaActualId.Value);
        }

        return await query
            .OrderByDescending(current => current.StockActual)
            .ThenBy(current => current.Bodega.Nombre)
            .Select(current => new StockDisponibleBodegaResponse
            {
                ProductoId = current.ProductoId,
                BodegaId = current.BodegaId,
                BodegaCodigo = current.Bodega.Codigo,
                BodegaNombre = current.Bodega.Nombre,
                StockActual = current.StockActual
            })
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<StockAlerta>> GetAlertasStockAsync(CancellationToken cancellationToken = default)
    {
        var productos = await dbContext.Productos
            .AsNoTracking()
            .Include(producto => producto.ProductosBodega)
            .ThenInclude(productoBodega => productoBodega.Bodega)
            .Where(producto => producto.IsActive && producto.ControlaStock)
            .OrderBy(producto => producto.Nombre)
            .ToListAsync(cancellationToken);

        return productos
            .Select(producto =>
            {
                var bodegasActivas = producto.ProductosBodega
                    .Where(current => current.Bodega.IsActive)
                    .OrderBy(current => current.StockActual)
                    .ThenBy(current => current.Bodega.Nombre)
                    .Select(current => new StockAlertaBodega(
                        current.BodegaId,
                        current.Bodega.Nombre,
                        current.StockActual))
                    .ToArray();

                return new StockAlerta(
                    producto.Id,
                    producto.Codigo,
                    producto.Nombre,
                    producto.StockMinimo ?? 0,
                    bodegasActivas.Sum(current => current.StockActual),
                    bodegasActivas);
            })
            .Where(alerta => alerta.StockTotal <= alerta.StockMinimo)
            .ToArray();
    }

    public async Task<Producto?> RegistrarMovimientoAsync(
        Guid productoId,
        Guid? bodegaId,
        string tipoMovimiento,
        string concepto,
        string? referencia,
        decimal cantidad,
        decimal costoUnitario,
        CancellationToken cancellationToken = default)
    {
        Producto? productoActualizado = null;
        await ExecuteWithConcurrencyRetryAsync(
            async token =>
            {
                var producto = await dbContext.Productos
                    .Include(current => current.ProductosBodega)
                    .FirstOrDefaultAsync(current => current.Id == productoId, token);

                if (producto is null)
                {
                    productoActualizado = null;
                    return;
                }

                var operationalBodega = await GetBodegaByIdOrPrincipalAsync(bodegaId, token);
                var existenciaPrincipal = await GetOrCreateProductoBodegaAsync(producto, operationalBodega, token);

                RegistrarMovimientoInternal(
                    producto,
                    existenciaPrincipal,
                    operationalBodega,
                    tipoMovimiento,
                    concepto,
                    referencia,
                    cantidad,
                    costoUnitario,
                    recalcularCostoPromedioEnEntrada: true,
                    stockInsuficienteMensaje: $"No existe stock suficiente en la bodega {operationalBodega.Nombre} para registrar la salida.");

                productoActualizado = MapProducto(producto);
            },
            $"ajuste manual de inventario para producto {productoId}",
            cancellationToken);

        return productoActualizado;
    }

    public async Task<Producto?> RegistrarCompraAsync(
        Guid productoId,
        Guid bodegaId,
        decimal cantidad,
        decimal costoUnitarioCompra,
        string? referencia,
        CancellationToken cancellationToken = default)
    {
        Producto? productoActualizado = null;
        await ExecuteWithConcurrencyRetryAsync(
            async token =>
            {
                var producto = await dbContext.Productos
                    .Include(current => current.ProductosBodega)
                    .FirstOrDefaultAsync(current => current.Id == productoId, token);

                if (producto is null)
                {
                    productoActualizado = null;
                    return;
                }

                EnsureProductoControlaStock(producto, "registrar una compra");

                var bodega = await GetBodegaEntityByIdAsync(bodegaId, token);
                var existencia = await GetOrCreateProductoBodegaAsync(producto, bodega, token);

                RegistrarMovimientoInternal(
                    producto,
                    existencia,
                    bodega,
                    TipoMovimientoInventario.EntradaCompra,
                    TipoMovimientoInventario.EntradaCompra,
                    referencia,
                    cantidad,
                    costoUnitarioCompra,
                    recalcularCostoPromedioEnEntrada: true);

                productoActualizado = MapProducto(producto);
            },
            $"ingreso por compra del producto {productoId} en bodega {bodegaId}",
            cancellationToken);

        return productoActualizado;
    }

    public async Task<Producto?> RegistrarMermaAsync(
        Guid productoId,
        Guid bodegaId,
        decimal cantidad,
        string motivo,
        string? referencia,
        CancellationToken cancellationToken = default)
    {
        Producto? productoActualizado = null;
        await ExecuteWithConcurrencyRetryAsync(
            async token =>
            {
                var producto = await dbContext.Productos
                    .Include(current => current.ProductosBodega)
                    .FirstOrDefaultAsync(current => current.Id == productoId, token);

                if (producto is null)
                {
                    productoActualizado = null;
                    return;
                }

                EnsureProductoControlaStock(producto, "registrar una merma");

                var bodega = await GetBodegaEntityByIdAsync(bodegaId, token);
                var existencia = await GetOrCreateProductoBodegaAsync(producto, bodega, token);

                RegistrarMovimientoInternal(
                    producto,
                    existencia,
                    bodega,
                    TipoMovimientoInventario.MermaInventario,
                    TipoMovimientoInventario.MermaInventario,
                    string.IsNullOrWhiteSpace(referencia) ? motivo : $"{motivo} | {referencia}",
                    cantidad,
                    producto.CostoPromedio,
                    recalcularCostoPromedioEnEntrada: false,
                    stockInsuficienteMensaje: $"No existe stock suficiente en la bodega {bodega.Nombre} para registrar la merma.");

                productoActualizado = MapProducto(producto);
            },
            $"egreso por merma del producto {productoId} en bodega {bodegaId}",
            cancellationToken);

        return productoActualizado;
    }

    public async Task<Producto?> TransferirStockAsync(
        Guid productoId,
        Guid bodegaOrigenId,
        Guid bodegaDestinoId,
        decimal cantidad,
        string? referencia,
        CancellationToken cancellationToken = default)
    {
        Producto? productoActualizado = null;
        await ExecuteWithConcurrencyRetryAsync(
            async token =>
            {
                var producto = await dbContext.Productos
                    .Include(current => current.ProductosBodega)
                    .FirstOrDefaultAsync(current => current.Id == productoId, token);

                if (producto is null)
                {
                    productoActualizado = null;
                    return;
                }

                EnsureProductoControlaStock(producto, "transferir inventario");

                var bodegaOrigen = await GetBodegaEntityByIdAsync(bodegaOrigenId, token);
                var bodegaDestino = await GetBodegaEntityByIdAsync(bodegaDestinoId, token);
                var existenciaOrigen = await GetOrCreateProductoBodegaAsync(producto, bodegaOrigen, token);
                var existenciaDestino = await GetOrCreateProductoBodegaAsync(producto, bodegaDestino, token);
                var referenciaTransferencia = string.IsNullOrWhiteSpace(referencia)
                    ? $"TRANSFERENCIA:{bodegaOrigen.Nombre}->{bodegaDestino.Nombre}"
                    : referencia;

                RegistrarMovimientoInternal(
                    producto,
                    existenciaOrigen,
                    bodegaOrigen,
                    TipoMovimientoInventario.TransferenciaSalida,
                    TipoMovimientoInventario.TransferenciaSalida,
                    referenciaTransferencia,
                    cantidad,
                    producto.CostoPromedio,
                    recalcularCostoPromedioEnEntrada: false,
                    stockInsuficienteMensaje: $"No existe stock suficiente en la bodega {bodegaOrigen.Nombre} para transferir.");

                RegistrarMovimientoInternal(
                    producto,
                    existenciaDestino,
                    bodegaDestino,
                    TipoMovimientoInventario.TransferenciaEntrada,
                    TipoMovimientoInventario.TransferenciaEntrada,
                    referenciaTransferencia,
                    cantidad,
                    producto.CostoPromedio,
                    recalcularCostoPromedioEnEntrada: false);

                productoActualizado = MapProducto(producto);
            },
            $"transferencia del producto {productoId} desde {bodegaOrigenId} hacia {bodegaDestinoId}",
            cancellationToken);

        return productoActualizado;
    }

    public async Task<IReadOnlyCollection<TransferenciaInventarioResponse>> GetTransferenciasAsync(
        string? estado,
        Guid? bodegaOrigenId,
        Guid? bodegaDestinoId,
        CancellationToken cancellationToken = default)
    {
        var query = BuildTransferenciasQuery()
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(estado))
        {
            var normalizedEstado = estado.Trim();
            query = query.Where(current => current.Estado == normalizedEstado);
        }

        if (bodegaOrigenId.HasValue && bodegaOrigenId.Value != Guid.Empty)
        {
            query = query.Where(current => current.BodegaOrigenId == bodegaOrigenId.Value);
        }

        if (bodegaDestinoId.HasValue && bodegaDestinoId.Value != Guid.Empty)
        {
            query = query.Where(current => current.BodegaDestinoId == bodegaDestinoId.Value);
        }

        var transferencias = await query
            .OrderByDescending(current => current.FechaEmision)
            .Take(100)
            .ToListAsync(cancellationToken);

        return transferencias.Select(MapTransferencia).ToArray();
    }

    public async Task<TransferenciaInventarioResponse?> GetTransferenciaByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var transferencia = await BuildTransferenciasQuery()
            .AsNoTracking()
            .FirstOrDefaultAsync(current => current.Id == id, cancellationToken);

        return transferencia is null ? null : MapTransferencia(transferencia);
    }

    public async Task<TransferenciaInventarioResponse> CreateTransferenciaAsync(
        TransferenciaInventarioFormalRequest request,
        CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa para la transferencia.");
        var origen = await GetBodegaEntityByIdAsync(request.BodegaOrigenId, cancellationToken);
        var destino = await GetBodegaEntityByIdAsync(request.BodegaDestinoId, cancellationToken);

        if (origen.Id == destino.Id)
        {
            throw new InvalidOperationException("La bodega origen y destino deben ser diferentes.");
        }

        var productIds = request.Detalles.Select(detalle => detalle.ProductoId).Distinct().ToArray();
        var productos = await dbContext.Productos
            .Include(producto => producto.ProductosBodega)
            .Where(producto => productIds.Contains(producto.Id))
            .ToDictionaryAsync(producto => producto.Id, cancellationToken);

        if (productos.Count != productIds.Length)
        {
            throw new InvalidOperationException("Uno de los productos seleccionados no existe.");
        }

        var transferencia = new TransferenciaInventarioEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            BodegaOrigenId = origen.Id,
            BodegaDestinoId = destino.Id,
            FechaEmision = DateTimeOffset.UtcNow,
            Estado = "Borrador",
            MotivoTraslado = string.IsNullOrWhiteSpace(request.MotivoTraslado) ? "Transferencia interna" : request.MotivoTraslado.Trim(),
            GuiaRemisionId = request.GuiaRemisionId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        foreach (var item in request.Detalles.GroupBy(detalle => detalle.ProductoId))
        {
            var producto = productos[item.Key];
            EnsureProductoControlaStock(producto, "transferirse entre bodegas");

            transferencia.Detalles.Add(new TransferenciaInventarioDetalleEntity
            {
                Id = Guid.NewGuid(),
                ProductoId = producto.Id,
                CantidadEnviada = item.Sum(detalle => detalle.Cantidad),
                CantidadRecibida = 0,
                CostoUnitario = producto.CostoPromedio
            });
        }

        dbContext.TransferenciasInventario.Add(transferencia);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetTransferenciaByIdAsync(transferencia.Id, cancellationToken)
            ?? throw new InvalidOperationException("No se pudo recuperar la transferencia creada.");
    }

    public async Task<TransferenciaInventarioResponse?> DespacharTransferenciaAsync(Guid id, CancellationToken cancellationToken = default)
    {
        TransferenciaInventarioEntity? transferencia = null;

        await ExecuteWithConcurrencyRetryAsync(
            async token =>
            {
                transferencia = await BuildTransferenciasQuery()
                    .FirstOrDefaultAsync(current => current.Id == id, token);

                if (transferencia is null)
                {
                    return;
                }

                if (!string.Equals(transferencia.Estado, "Borrador", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Solo se pueden despachar transferencias en estado Borrador.");
                }

                foreach (var detalle in transferencia.Detalles)
                {
                    var producto = detalle.Producto;
                    EnsureProductoControlaStock(producto, "despacharse");
                    var existenciaOrigen = await GetOrCreateProductoBodegaAsync(producto, transferencia.BodegaOrigen, token);

                    RegistrarMovimientoInternal(
                        producto,
                        existenciaOrigen,
                        transferencia.BodegaOrigen,
                        TipoMovimientoInventario.TransferenciaSalida,
                        TipoMovimientoInventario.TransferenciaSalida,
                        BuildTransferenciaReferencia(transferencia),
                        detalle.CantidadEnviada,
                        producto.CostoPromedio,
                        recalcularCostoPromedioEnEntrada: false,
                        stockInsuficienteMensaje: $"No existe stock suficiente en la bodega {transferencia.BodegaOrigen.Nombre} para despachar la transferencia.",
                        transferenciaInventarioId: transferencia.Id);
                }

                transferencia.Estado = "EnTransito";
                transferencia.FechaTraslado = DateTimeOffset.UtcNow;
                transferencia.UpdatedAt = DateTimeOffset.UtcNow;
            },
            $"despacho de transferencia {id}",
            cancellationToken);

        return transferencia is null ? null : await GetTransferenciaByIdAsync(id, cancellationToken);
    }

    public async Task<TransferenciaInventarioResponse?> RecibirTransferenciaAsync(
        Guid id,
        RecepcionTransferenciaInventarioRequest request,
        CancellationToken cancellationToken = default)
    {
        TransferenciaInventarioEntity? transferencia = null;

        await ExecuteWithConcurrencyRetryAsync(
            async token =>
            {
                transferencia = await BuildTransferenciasQuery()
                    .FirstOrDefaultAsync(current => current.Id == id, token);

                if (transferencia is null)
                {
                    return;
                }

                if (string.Equals(transferencia.Estado, "Completado", StringComparison.OrdinalIgnoreCase)) return;
                if (!string.Equals(transferencia.Estado, "EnTransito", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Solo se pueden recibir transferencias en estado EnTransito.");
                }

                if (request.Detalles.Count == 0 || request.Detalles.Select(x => x.DetalleId).Distinct().Count() != request.Detalles.Count ||
                    request.Detalles.Any(x => !transferencia.Detalles.Any(d => d.Id == x.DetalleId)))
                    throw new InvalidOperationException("La recepción contiene detalles vacíos, duplicados o ajenos a la transferencia.");
                var cantidades = request.Detalles.ToDictionary(detalle => detalle.DetalleId, detalle => detalle.CantidadRecibida);

                foreach (var detalle in transferencia.Detalles)
                {
                    var cantidadRecibida = cantidades.TryGetValue(detalle.Id, out var cantidad) ? cantidad : detalle.CantidadRecibida;
                    if (cantidadRecibida < detalle.CantidadRecibida || cantidadRecibida > detalle.CantidadEnviada)
                    {
                        throw new InvalidOperationException($"La cantidad recibida de {detalle.Producto.Nombre} no puede superar la cantidad enviada.");
                    }

                    var incremento = cantidadRecibida - detalle.CantidadRecibida;
                    detalle.CantidadRecibida = cantidadRecibida;
                    if (incremento == 0)
                    {
                        continue;
                    }

                    var existenciaDestino = await GetOrCreateProductoBodegaAsync(detalle.Producto, transferencia.BodegaDestino, token);
                    RegistrarMovimientoInternal(
                        detalle.Producto,
                        existenciaDestino,
                        transferencia.BodegaDestino,
                        TipoMovimientoInventario.TransferenciaEntrada,
                        TipoMovimientoInventario.TransferenciaEntrada,
                        BuildTransferenciaReferencia(transferencia),
                        incremento,
                        detalle.CostoUnitario,
                        recalcularCostoPromedioEnEntrada: false,
                        transferenciaInventarioId: transferencia.Id);
                }

                transferencia.Estado = transferencia.Detalles.All(d => d.CantidadRecibida == d.CantidadEnviada) ? "Completado" : "EnTransito";
                transferencia.UpdatedAt = DateTimeOffset.UtcNow;
            },
            $"recepcion de transferencia {id}",
            cancellationToken);

        return transferencia is null ? null : await GetTransferenciaByIdAsync(id, cancellationToken);
    }

    public async Task<TransferenciaInventarioResponse?> RevertirTransferenciaAsync(Guid id, RevertirTransferenciaRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Motivo) || request.Motivo.Trim().Length > 200)
            throw new InvalidOperationException("Ingresa un motivo de hasta 200 caracteres.");
        TransferenciaInventarioEntity? transferencia = null;
        await ExecuteWithConcurrencyRetryAsync(async token =>
        {
            transferencia = await BuildTransferenciasQuery().FirstOrDefaultAsync(x => x.Id == id, token);
            if (transferencia is null || transferencia.Estado is "Revertido" or "CerradoParcial") return;
            if (transferencia.Estado != "EnTransito")
                throw new InvalidOperationException("Solo se puede revertir una transferencia en tránsito.");
            foreach (var detalle in transferencia.Detalles)
            {
                var pendiente = detalle.CantidadEnviada - detalle.CantidadRecibida;
                if (pendiente <= 0) continue;
                var stock = await GetOrCreateProductoBodegaAsync(detalle.Producto, transferencia.BodegaOrigen, token);
                RegistrarMovimientoInternal(detalle.Producto, stock, transferencia.BodegaOrigen,
                    TipoMovimientoInventario.TransferenciaEntrada, $"Reversión: {request.Motivo.Trim()}",
                    BuildTransferenciaReferencia(transferencia), pendiente, detalle.CostoUnitario, false,
                    transferenciaInventarioId: transferencia.Id);
            }
            transferencia.Estado = transferencia.Detalles.Any(x => x.CantidadRecibida > 0) ? "CerradoParcial" : "Revertido";
            transferencia.UpdatedAt = DateTimeOffset.UtcNow;
        }, $"reversión de transferencia {id}", cancellationToken);
        return transferencia is null ? null : await GetTransferenciaByIdAsync(id, cancellationToken);
    }

    public async Task<TomaFisicaResultado> ProcesarTomaFisicaAsync(
        Guid bodegaId,
        string concepto,
        IReadOnlyCollection<(Guid ProductoId, decimal CantidadContada)> items,
        CancellationToken cancellationToken = default)
    {
        var resultado = new TomaFisicaResultado(bodegaId, string.Empty, 0, 0);

        await ExecuteWithConcurrencyRetryAsync(
            async token =>
            {
                var bodega = await GetBodegaEntityByIdAsync(bodegaId, token);
                var productos = await dbContext.Productos
                    .Include(current => current.ProductosBodega)
                    .Where(current => items.Select(item => item.ProductoId).Contains(current.Id))
                    .ToDictionaryAsync(current => current.Id, token);

                var productosProcesados = 0;
                var movimientosGenerados = 0;

                foreach (var item in items)
                {
                    if (!productos.TryGetValue(item.ProductoId, out var producto))
                    {
                        throw new InvalidOperationException("Uno de los productos enviados en la toma fisica no existe.");
                    }

                    if (!producto.ControlaStock)
                    {
                        logger.LogInformation(
                            "Se omite la toma fisica para el producto {ProductoId} porque no controla stock.",
                            producto.Id);
                        continue;
                    }

                    var existencia = await GetOrCreateProductoBodegaAsync(producto, bodega, token);
                    var diferencia = Math.Round(item.CantidadContada - existencia.StockActual, 4);
                    productosProcesados++;

                    if (diferencia == 0)
                    {
                        continue;
                    }

                    var isIngreso = diferencia > 0;
                    RegistrarMovimientoInternal(
                        producto,
                        existencia,
                        bodega,
                        isIngreso ? TipoMovimientoInventario.AjusteIngreso : TipoMovimientoInventario.AjusteEgreso,
                        isIngreso ? TipoMovimientoInventario.AjusteIngreso : TipoMovimientoInventario.AjusteEgreso,
                        concepto,
                        Math.Abs(diferencia),
                        producto.CostoPromedio,
                        recalcularCostoPromedioEnEntrada: false,
                        stockInsuficienteMensaje: $"No existe stock suficiente en la bodega {bodega.Nombre} para conciliar la toma fisica.");

                    movimientosGenerados++;
                }

                resultado = new TomaFisicaResultado(
                    bodega.Id,
                    bodega.Nombre,
                    productosProcesados,
                    movimientosGenerados);

                logger.LogInformation(
                    "Toma fisica procesada para la bodega {BodegaId} ({BodegaNombre}). Productos: {ProductosProcesados}. Ajustes: {MovimientosGenerados}.",
                    bodega.Id,
                    bodega.Nombre,
                    productosProcesados,
                    movimientosGenerados);
            },
            $"toma fisica en bodega {bodegaId}",
            cancellationToken);

        return resultado;
    }

    public async Task<IReadOnlyCollection<SugerenciaReposicionResponse>> GetSugerenciasReposicionAsync(
        Guid? bodegaId,
        Guid? proveedorId,
        int diasAnalisis,
        bool incluirTodos,
        CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa para consultar reposición.");
        if (empresaId == Guid.Empty) throw new InvalidOperationException("La empresa activa no es válida.");
        var dias = Math.Clamp(diasAnalisis, 7, 180);
        var desde = DateTimeOffset.UtcNow.AddDays(-dias);

        var stocks = await dbContext.ProductosBodega.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.EsActivo && (!bodegaId.HasValue || x.BodegaId == bodegaId.Value)
                && (!proveedorId.HasValue || x.ProveedorId == proveedorId.Value))
            .Select(x => new
            {
                x.ProductoId, x.BodegaId, x.ProveedorId, x.StockActual, x.StockMinimo, x.StockObjetivo, x.DiasEntregaProveedor,
                Codigo = x.Producto.Codigo, Producto = x.Producto.Nombre, Bodega = x.Bodega.Nombre,
                Proveedor = x.Proveedor == null ? "Sin proveedor" : x.Proveedor.Persona.RazonSocialONombresCompletos
            })
            .ToListAsync(cancellationToken);
        if (stocks.Count == 0) return [];

        var productIds = stocks.Select(x => x.ProductoId).Distinct().ToArray();
        var salesQuery = dbContext.KardexMovimientos.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && productIds.Contains(x.ProductoId)
                && x.TipoMovimiento == TipoMovimientoInventario.SalidaVenta);
        if (bodegaId.HasValue) salesQuery = salesQuery.Where(x => x.BodegaId == bodegaId.Value);
        var salesRows = string.Equals(dbContext.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal)
            ? (await salesQuery.Select(x => new { x.ProductoId, x.BodegaId, x.CantidadSalida, x.FechaMovimiento }).ToListAsync(cancellationToken))
                .Where(x => x.FechaMovimiento >= desde).GroupBy(x => new { x.ProductoId, x.BodegaId })
                .Select(group => new { group.Key.ProductoId, group.Key.BodegaId, Unidades = group.Sum(x => x.CantidadSalida) }).ToList()
            : await salesQuery.Where(x => x.FechaMovimiento >= desde)
                .GroupBy(x => new { x.ProductoId, x.BodegaId })
                .Select(group => new { group.Key.ProductoId, group.Key.BodegaId, Unidades = group.Sum(x => x.CantidadSalida) })
                .ToListAsync(cancellationToken);
        var sales = salesRows.ToDictionary(x => (x.ProductoId, x.BodegaId), x => x.Unidades);

        return stocks.Select(x =>
        {
            var sold = sales.TryGetValue((x.ProductoId, x.BodegaId), out var quantity) ? quantity : 0m;
            var calculation = CalculoReposicion.Calcular(sold, dias, x.StockActual, x.StockMinimo, x.StockObjetivo, x.DiasEntregaProveedor);
            return new SugerenciaReposicionResponse
            {
                ProductoId = x.ProductoId, Codigo = x.Codigo, Producto = x.Producto, BodegaId = x.BodegaId, Bodega = x.Bodega,
                ProveedorId = x.ProveedorId, Proveedor = x.Proveedor, StockActual = x.StockActual, StockMinimo = x.StockMinimo,
                StockObjetivo = x.StockObjetivo, DiasEntregaProveedor = x.DiasEntregaProveedor,
                SalidaPromedioDiaria = calculation.PromedioDiario, DiasCobertura = calculation.DiasCobertura, CantidadSugerida = calculation.CantidadSugerida
            };
        }).Where(x => incluirTodos || x.CantidadSugerida > 0 || x.StockActual <= x.StockMinimo).OrderBy(x => x.DiasCobertura).ToArray();
    }

    public async Task<bool> ActualizarParametrosReposicionAsync(Guid productoId, ActualizarParametrosReposicionRequest request, CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa.");
        if (empresaId == Guid.Empty) throw new InvalidOperationException("La empresa activa no es válida.");
        var updated = false;
        await ExecuteWithConcurrencyRetryAsync(async token =>
        {
            var stock = await dbContext.ProductosBodega.FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.ProductoId == productoId && x.BodegaId == request.BodegaId, token)
                ?? throw new InvalidOperationException("El producto no está asociado a la bodega de la empresa activa.");
            if (request.ProveedorId.HasValue && !await dbContext.Proveedores.AnyAsync(x => x.EmpresaId == empresaId && x.PersonaId == request.ProveedorId.Value && x.IsActive, token))
                throw new InvalidOperationException("El proveedor no existe o no pertenece a la empresa activa.");
            stock.StockMinimo = request.StockMinimo;
            stock.StockObjetivo = request.StockObjetivo;
            stock.DiasEntregaProveedor = request.DiasEntregaProveedor;
            stock.ProveedorId = request.ProveedorId;
            updated = true;
        }, $"actualizar parámetros reposición producto {productoId}", cancellationToken);
        return updated;
    }

    public async Task<CrearOrdenCompraBorradorResponse> CrearOrdenCompraBorradorAsync(CrearOrdenCompraBorradorRequest request, CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa.");
        if (empresaId == Guid.Empty || request.BodegaId == Guid.Empty || request.Items.Count == 0) throw new InvalidOperationException("Bodega e items son obligatorios.");
        var userId = tenantContextAccessor.UserId ?? throw new InvalidOperationException("No se pudo identificar al usuario que genera la orden.");
        var id = Guid.NewGuid();
        await ExecuteWithConcurrencyRetryAsync(async token =>
        {
            var lines = request.Items.Where(x => x.Cantidad > 0).GroupBy(x => x.ProductoId).Select(g => new { ProductoId = g.Key, Cantidad = g.Sum(x => x.Cantidad) }).ToArray();
            var products = await dbContext.ProductosBodega.Where(x => x.EmpresaId == empresaId && x.BodegaId == request.BodegaId && lines.Select(l => l.ProductoId).Contains(x.ProductoId)).ToListAsync(token);
            if (products.Count != lines.Length) throw new InvalidOperationException("Uno o más productos no pertenecen a la empresa/bodega indicada.");
            if (request.ProveedorId == Guid.Empty || !await dbContext.Proveedores.AnyAsync(x => x.EmpresaId == empresaId && x.PersonaId == request.ProveedorId && x.IsActive, token))
                throw new InvalidOperationException("El proveedor de la orden no está activo en la empresa.");
            var order = new OrdenCompraBorradorEntity
            {
                Id = id, EmpresaId = empresaId, ProveedorId = request.ProveedorId, BodegaId = request.BodegaId,
                Estado = "Borrador", FechaCreacion = DateTimeOffset.UtcNow, UsuarioCreacionId = userId,
                Detalles = lines.Select(line => new OrdenCompraBorradorDetalleEntity { Id = Guid.NewGuid(), EmpresaId = empresaId, ProductoId = line.ProductoId, CantidadSugerida = line.Cantidad }).ToList()
            };
            dbContext.OrdenesCompraBorrador.Add(order);
        }, $"crear orden de compra borrador {id}", cancellationToken);
        return new CrearOrdenCompraBorradorResponse { OrdenId = id, Items = request.Items.Count };
    }

    public async Task<ConteoInventarioResponse> AbrirConteoInventarioAsync(AbrirConteoInventarioRequest request, CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa.");
        var userId = tenantContextAccessor.UserId ?? throw new InvalidOperationException("No se pudo identificar al usuario.");
        if (empresaId == Guid.Empty || request.BodegaId == Guid.Empty) throw new InvalidOperationException("Empresa y bodega son obligatorias.");
        var id = Guid.NewGuid();
        await ExecuteWithConcurrencyRetryAsync(async token =>
        {
            var bodega = await dbContext.Bodegas.FirstOrDefaultAsync(x => x.Id == request.BodegaId && x.EmpresaId == empresaId && x.IsActive, token)
                ?? throw new InvalidOperationException("La bodega no existe o no pertenece a la empresa activa.");
            var open = await dbContext.ConteosInventario.AnyAsync(x => x.EmpresaId == empresaId && x.BodegaId == bodega.Id && x.Estado == "Abierto", token);
            if (open) throw new InvalidOperationException("Ya existe un conteo abierto para esta bodega.");
            var selectedIds = request.ProductoIds.Where(x => x != Guid.Empty).Distinct().ToArray();
            var productQuery = dbContext.Productos.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.IsActive && x.ControlaStock);
            if (selectedIds.Length > 0) productQuery = productQuery.Where(x => selectedIds.Contains(x.Id));
            var products = await productQuery
                .Select(x => new { x.Id, Stock = x.ProductosBodega.Where(p => p.EmpresaId == empresaId && p.BodegaId == bodega.Id).Select(p => (decimal?)p.StockActual).FirstOrDefault() ?? 0m })
                .ToListAsync(token);
            if (selectedIds.Length > 0 && products.Count != selectedIds.Length)
                throw new InvalidOperationException("Uno o más productos seleccionados no pertenecen a la empresa o no controlan stock.");
            var count = new ConteoInventarioEntity
            {
                Id = id, EmpresaId = empresaId, BodegaId = bodega.Id, Estado = "Abierto", Concepto = request.Observacion?.Trim(), Observacion = request.Observacion?.Trim(),
                FechaApertura = DateTimeOffset.UtcNow, UsuarioAperturaId = userId,
                Detalles = products.Select(x => new ConteoInventarioDetalleEntity { Id = Guid.NewGuid(), EmpresaId = empresaId, ProductoId = x.Id, StockTeorico = x.Stock }).ToList()
            };
            dbContext.ConteosInventario.Add(count);
        }, $"abrir conteo inventario {id}", cancellationToken);
        return (await GetConteoInventarioAsync(id, cancellationToken))!;
    }

    public async Task<ConteoInventarioResponse?> GetConteoInventarioAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa.");
        return await dbContext.ConteosInventario.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.Id == id)
            .Select(x => new ConteoInventarioResponse
            {
                Id = x.Id, BodegaId = x.BodegaId, Bodega = x.Bodega.Nombre, Estado = x.Estado, FechaApertura = x.FechaApertura,
                UsuarioAprobacionId = x.UsuarioAprobacionId,
                Detalles = x.Detalles.OrderBy(d => d.Producto.Codigo).Select(d => new ConteoInventarioDetalleResponse
                {
                    ProductoId = d.ProductoId, Codigo = d.Producto.Codigo, Producto = d.Producto.Nombre, StockTeorico = d.StockTeorico,
                    CantidadContada = d.CantidadContada, Diferencia = d.Diferencia
                }).ToList()
            }).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<ConteoInventarioResponse>> GetConteosInventarioAbiertosAsync(CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa.");
        return await dbContext.ConteosInventario.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.Estado == "Abierto")
            .OrderByDescending(x => x.FechaApertura)
            .Select(x => new ConteoInventarioResponse
            {
                Id = x.Id, BodegaId = x.BodegaId, Bodega = x.Bodega.Nombre, Estado = x.Estado, FechaApertura = x.FechaApertura,
                Detalles = x.Detalles.OrderBy(d => d.Producto.Codigo).Select(d => new ConteoInventarioDetalleResponse
                {
                    ProductoId = d.ProductoId, Codigo = d.Producto.Codigo, Producto = d.Producto.Nombre, StockTeorico = d.StockTeorico,
                    CantidadContada = d.CantidadContada, Diferencia = d.Diferencia
                }).ToList()
            }).ToListAsync(cancellationToken);
    }

    public async Task<bool> RegistrarConteoInventarioAsync(RegistrarConteoInventarioRequest request, CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa.");
        await ExecuteWithConcurrencyRetryAsync(async token =>
        {
            var count = await dbContext.ConteosInventario.Include(x => x.Detalles)
                .FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.Id == request.ConteoId, token);
            if (count is null) throw new InvalidOperationException("No existe el conteo solicitado.");
            if (count.Estado != "Abierto") throw new InvalidOperationException("Solo se puede editar un conteo abierto.");
            // Detail edits must also advance the header rowversion against approval/cancellation.
            dbContext.Entry(count).Property(x => x.Estado).IsModified = true;
            foreach (var item in request.Items)
            {
                var detail = count.Detalles.FirstOrDefault(x => x.ProductoId == item.ProductoId) ?? throw new InvalidOperationException("Producto no incluido en el conteo.");
                if (item.CantidadContada < 0) throw new InvalidOperationException("La cantidad contada no puede ser negativa.");
                detail.CantidadContada = item.CantidadContada;
                detail.Diferencia = Math.Round(item.CantidadContada - detail.StockTeorico, 4);
            }
        }, $"registrar conteo inventario {request.ConteoId}", cancellationToken);
        return true;
    }

    public async Task<ConteoInventarioResponse?> AprobarConteoInventarioAsync(Guid id, Guid autorizadoPor, CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa.");
        if (tenantContextAccessor.UserId is null || autorizadoPor == Guid.Empty) throw new InvalidOperationException("No se pudo identificar al usuario aprobador.");
        if (empresaId == Guid.Empty) throw new InvalidOperationException("La empresa activa no es válida.");
        await ExecuteWithConcurrencyRetryAsync(async token =>
        {
            var count = await dbContext.ConteosInventario.Include(x => x.Detalles).ThenInclude(x => x.Producto)
                .FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.Id == id, token);
            if (count is null) throw new InvalidOperationException("No existe el conteo solicitado.");
            if (count.Estado != "Abierto") throw new InvalidOperationException("El conteo ya fue procesado.");
            if (count.Detalles.Count == 0 || count.Detalles.Any(x => !x.CantidadContada.HasValue)) throw new InvalidOperationException("Completa todas las cantidades antes de aprobar.");
            var warehouse = await dbContext.Bodegas.FirstAsync(x => x.EmpresaId == empresaId && x.Id == count.BodegaId, token);
            foreach (var detail in count.Detalles)
            {
                var stock = await GetOrCreateProductoBodegaAsync(detail.Producto, warehouse, token);
                if (stock.StockActual != detail.StockTeorico)
                    throw new InvalidOperationException("El stock cambió desde la apertura del conteo. Revisa y realiza un nuevo conteo antes de ajustar.");
                var delta = Math.Round(detail.CantidadContada!.Value - stock.StockActual, 4);
                detail.Diferencia = Math.Round(detail.CantidadContada.Value - detail.StockTeorico, 4);
                if (delta == 0) continue;
                var entry = delta > 0;
                RegistrarMovimientoInternal(detail.Producto, stock, warehouse,
                    entry ? TipoMovimientoInventario.AjusteIngreso : TipoMovimientoInventario.AjusteEgreso,
                    $"Toma física aprobada {count.Concepto}".Trim(), $"Conteo aprobado {count.Id}", Math.Abs(delta), detail.Producto.CostoPromedio,
                    recalcularCostoPromedioEnEntrada: false,
                    stockInsuficienteMensaje: "El conteo requiere revisar el saldo actual de la bodega antes de aprobar.");
            }
            count.Estado = "Aprobado";
            count.FechaAprobacion = DateTimeOffset.UtcNow;
            count.UsuarioAprobacionId = autorizadoPor;
        }, $"aprobar conteo inventario {id}", cancellationToken);
        return await GetConteoInventarioAsync(id, cancellationToken);
    }

    public async Task<ConteoInventarioResponse?> CancelarConteoInventarioAsync(Guid id, CancelarConteoRequest request, CancellationToken cancellationToken = default)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa.");
        if (string.IsNullOrWhiteSpace(request.Motivo) || request.Motivo.Trim().Length > 250)
            throw new InvalidOperationException("Ingresa un motivo de hasta 250 caracteres.");
        await ExecuteWithConcurrencyRetryAsync(async token =>
        {
            var count = await dbContext.ConteosInventario.SingleOrDefaultAsync(x => x.EmpresaId == empresaId && x.Id == id, token);
            if (count is null || count.Estado == "Cancelado") return;
            if (count.Estado != "Abierto") throw new InvalidOperationException("Solo se puede cancelar un conteo abierto.");
            count.Estado = "Cancelado";
            count.Observacion = request.Motivo.Trim();
        }, $"cancelar conteo {id}", cancellationToken);
        return await GetConteoInventarioAsync(id, cancellationToken);
    }

    public async Task DescontarStockPorFacturaAsync(
        Guid facturaId,
        Guid? bodegaId,
        string referenciaFactura,
        string concepto,
        IReadOnlyCollection<(Guid ProductoId, decimal Cantidad, decimal? CostoHistoricoUnitario)> items,
        CancellationToken cancellationToken = default)
    {
        await ExecuteWithConcurrencyRetryAsync(
            async token =>
            {
                var operationalBodega = await GetBodegaByIdOrPrincipalAsync(bodegaId, token);

                foreach (var item in items)
                {
                    var producto = await dbContext.Productos
                        .Include(current => current.ProductosBodega)
                        .FirstOrDefaultAsync(current => current.Id == item.ProductoId, token)
                        ?? throw new InvalidOperationException("No se encontro uno de los productos de la factura.");

                    if (!producto.ControlaStock)
                    {
                        logger.LogInformation(
                            "Se omite kardex y descuento de stock para el producto {ProductoId} en la factura {FacturaId} porque ControlaStock es false. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}",
                            producto.Id,
                            facturaId,
                            tenantContextAccessor.EmpresaId,
                            tenantContextAccessor.UserId);
                        continue;
                    }

                    var existenciaPrincipal = await GetOrCreateProductoBodegaAsync(producto, operationalBodega, token);

                    RegistrarMovimientoInternal(
                        producto,
                        existenciaPrincipal,
                        operationalBodega,
                        TipoMovimientoInventario.SalidaVenta,
                        concepto,
                        referenciaFactura,
                        item.Cantidad,
                        item.CostoHistoricoUnitario.GetValueOrDefault(producto.CostoPromedio),
                        recalcularCostoPromedioEnEntrada: false,
                        stockInsuficienteMensaje: $"No existe stock suficiente en la bodega {operationalBodega.Nombre} para facturar.",
                        facturaId: facturaId);
                }

                logger.LogInformation(
                    "Kardex de salida aplicado para factura {FacturaId} con referencia {ReferenciaFactura} y {TotalItems} items sobre bodega {BodegaNombre}. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}",
                    facturaId,
                    referenciaFactura,
                    items.Count,
                    operationalBodega.Nombre,
                    tenantContextAccessor.EmpresaId,
                    tenantContextAccessor.UserId);
            },
            $"descuento de stock por factura {referenciaFactura}",
            cancellationToken);
    }

    private void RegistrarMovimientoInternal(
        ProductoEntity producto,
        ProductoBodegaEntity productoBodega,
        BodegaEntity bodega,
        string tipoMovimiento,
        string concepto,
        string? referencia,
        decimal cantidad,
        decimal costoUnitario,
        bool recalcularCostoPromedioEnEntrada,
        string? stockInsuficienteMensaje = null,
        Guid? facturaId = null,
        Guid? compraId = null,
        Guid? transferenciaInventarioId = null,
        Guid? creadoPorUsuarioId = null)
    {
        var normalizedTipoMovimiento = TipoMovimientoInventario.Normalize(tipoMovimiento);
        var isEntrada = TipoMovimientoInventario.EsEntrada(normalizedTipoMovimiento);
        var isSalida = TipoMovimientoInventario.EsSalida(normalizedTipoMovimiento);

        if (!isEntrada && !isSalida)
        {
            throw new InvalidOperationException("El tipo de movimiento de inventario no esta soportado.");
        }

        if (cantidad <= 0)
        {
            throw new InvalidOperationException("La cantidad debe ser mayor a cero.");
        }

        if (costoUnitario < 0)
        {
            throw new InvalidOperationException("El costo unitario no puede ser negativo.");
        }

        if (isSalida && productoBodega.StockActual < cantidad)
        {
            throw new InvalidOperationException(stockInsuficienteMensaje ?? $"No existe stock suficiente en la bodega {bodega.Nombre} para registrar la salida.");
        }

        var stockAnteriorBodega = productoBodega.StockActual;
        var stockGlobalAnterior = producto.ProductosBodega.Sum(current => current.StockActual);
        var costoAnterior = producto.CostoPromedio;
        var nuevoStockBodega = isEntrada ? stockAnteriorBodega + cantidad : stockAnteriorBodega - cantidad;
        var nuevoCostoPromedio = recalcularCostoPromedioEnEntrada && isEntrada
            ? CalculateCostoPromedioEntrada(
                stockGlobalAnterior,
                costoAnterior,
                cantidad,
                costoUnitario)
            : costoAnterior;

        productoBodega.StockActual = nuevoStockBodega;
        producto.CostoPromedio = isEntrada && recalcularCostoPromedioEnEntrada ? nuevoCostoPromedio : costoAnterior;
        producto.UpdatedAt = DateTimeOffset.UtcNow;

        dbContext.KardexMovimientos.Add(new KardexMovimientoEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa para el movimiento de inventario."),
            ProductoId = producto.Id,
            BodegaId = bodega.Id,
            TipoMovimiento = normalizedTipoMovimiento,
            Concepto = concepto,
            Referencia = referencia,
            CantidadEntrada = isEntrada ? cantidad : 0,
            CantidadSalida = isSalida ? cantidad : 0,
            SaldoCantidad = productoBodega.StockActual,
            CostoUnitario = costoUnitario,
            CostoTotal = Math.Round(cantidad * costoUnitario, 4, MidpointRounding.AwayFromZero),
            CostoPromedio = producto.CostoPromedio,
            StockAnterior = stockAnteriorBodega,
            StockNuevo = productoBodega.StockActual,
            SaldoValor = productoBodega.StockActual * producto.CostoPromedio,
            FacturaId = facturaId,
            CompraId = compraId,
            TransferenciaInventarioId = transferenciaInventarioId,
            CreadoPorUsuarioId = creadoPorUsuarioId ?? tenantContextAccessor.UserId,
            FechaMovimiento = DateTimeOffset.UtcNow
        });
    }

    private async Task ExecuteWithConcurrencyRetryAsync(
        Func<CancellationToken, Task> work,
        string operationName,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxConcurrencyRetries; attempt++)
        {
            var operationWatch = Stopwatch.StartNew();
            var transactionWait = Stopwatch.StartNew();
            var ownsTransaction = dbContext.Database.CurrentTransaction is null;
            await using var transaction = ownsTransaction
                ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
                : null;
            transactionWait.Stop();

            try
            {
                await work(cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);

                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                operationWatch.Stop();
                logger.LogDebug(
                    "Operación de inventario confirmada. Operacion: {Operation}, EmpresaId: {EmpresaId}, Intento: {Attempt}, EsperaTransaccionMs: {TransactionWaitMs}, DuracionMs: {DurationMs}.",
                    operationName,
                    tenantContextAccessor.EmpresaId,
                    attempt,
                    transactionWait.Elapsed.TotalMilliseconds,
                    operationWatch.Elapsed.TotalMilliseconds);

                return;
            }
            catch (DbUpdateConcurrencyException exception) when (attempt < MaxConcurrencyRetries)
            {
                logger.LogWarning(
                    exception,
                    "Colision de concurrencia durante {Operation}. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}, Reintento {Attempt} de {MaxRetries}. Error: {Mensaje}",
                    operationName,
                    tenantContextAccessor.EmpresaId,
                    tenantContextAccessor.UserId,
                    attempt,
                    MaxConcurrencyRetries,
                    exception.Message);

                if (transaction is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                }

                dbContext.ChangeTracker.Clear();
                var backoffMilliseconds = 25 * (1 << Math.Min(attempt - 1, 4));
                var jitterMilliseconds = Random.Shared.Next(10, 60);
                await Task.Delay(TimeSpan.FromMilliseconds(backoffMilliseconds + jitterMilliseconds), cancellationToken);
            }
            catch (Exception exception)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                }

                dbContext.ChangeTracker.Clear();
                logger.LogError(
                    exception,
                    "Error en operacion de inventario/kardex. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}, Operacion: {Operation}, Error: {Mensaje}",
                    tenantContextAccessor.EmpresaId,
                    tenantContextAccessor.UserId,
                    operationName,
                    exception.Message);
                throw;
            }
        }

        throw new InvalidOperationException($"No se pudo completar {operationName} por concurrencia luego de {MaxConcurrencyRetries} intentos.");
    }

    private async Task<BodegaEntity> GetOrCreatePrincipalBodegaAsync(CancellationToken cancellationToken)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa para inventario.");

        var principal = await dbContext.Bodegas
            .FirstOrDefaultAsync(current => current.EmpresaId == empresaId && (current.EsPrincipal || current.Nombre == PrincipalBodegaName), cancellationToken);

        if (principal is not null)
        {
            return principal;
        }

        principal = new BodegaEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            Codigo = "001",
            Nombre = PrincipalBodegaName,
            Direccion = null,
            EsPrincipal = true,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.Bodegas.Add(principal);
        await dbContext.SaveChangesAsync(cancellationToken);
        return principal;
    }

    private async Task<BodegaEntity> GetBodegaByIdOrPrincipalAsync(Guid? bodegaId, CancellationToken cancellationToken)
    {
        if (bodegaId.HasValue && bodegaId.Value != Guid.Empty)
        {
            return await GetBodegaEntityByIdAsync(bodegaId.Value, cancellationToken);
        }

        return await GetOrCreatePrincipalBodegaAsync(cancellationToken);
    }

    private async Task<BodegaEntity> GetBodegaEntityByIdAsync(Guid bodegaId, CancellationToken cancellationToken)
    {
        var empresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa para inventario.");
        var bodega = await dbContext.Bodegas
            .FirstOrDefaultAsync(current => current.Id == bodegaId && current.EmpresaId == empresaId, cancellationToken)
            ?? throw new InvalidOperationException("La bodega seleccionada no pertenece a la empresa activa.");

        if (!bodega.IsActive)
        {
            throw new InvalidOperationException($"La bodega {bodega.Nombre} no se encuentra activa.");
        }

        return bodega;
    }

    private async Task<ProductoBodegaEntity> GetOrCreateProductoBodegaAsync(
        ProductoEntity producto,
        BodegaEntity bodega,
        CancellationToken cancellationToken)
    {
        var existencia = producto.ProductosBodega.FirstOrDefault(current => current.BodegaId == bodega.Id);
        if (existencia is not null)
        {
            return existencia;
        }

        existencia = await dbContext.ProductosBodega
            .FirstOrDefaultAsync(current => current.ProductoId == producto.Id && current.BodegaId == bodega.Id, cancellationToken);

        if (existencia is not null)
        {
            producto.ProductosBodega.Add(existencia);
            return existencia;
        }

        existencia = new ProductoBodegaEntity
        {
            ProductoId = producto.Id,
            BodegaId = bodega.Id,
            EmpresaId = bodega.EmpresaId,
            StockActual = 0
        };

        dbContext.ProductosBodega.Add(existencia);
        producto.ProductosBodega.Add(existencia);
        return existencia;
    }

    private static IQueryable<ProductoEntity> ApplyFilter(IQueryable<ProductoEntity> query, string? term)
    {
        var normalizedTerm = string.IsNullOrWhiteSpace(term) ? null : term.Trim();
        if (string.IsNullOrWhiteSpace(normalizedTerm))
        {
            return query;
        }

        return query.Where(producto =>
            producto.Codigo.Contains(normalizedTerm) ||
            producto.Nombre.Contains(normalizedTerm) ||
            (producto.Descripcion != null && producto.Descripcion.Contains(normalizedTerm)) ||
            producto.UnidadMedida.Contains(normalizedTerm) ||
            producto.NaturalezaItem.Contains(normalizedTerm) ||
            producto.CodigoIva.Contains(normalizedTerm));
    }

    private IQueryable<ProductoEntity> BuildProductReadQuery(Guid empresaId, string? term, Guid? bodegaId)
    {
        var query = ApplyFilter(
            dbContext.Productos.AsNoTracking().Where(producto => producto.EmpresaId == empresaId),
            term);

        if (!bodegaId.HasValue || bodegaId.Value == Guid.Empty)
        {
            return query;
        }

        return query.Where(producto => producto.ProductosBodega.Any(stock =>
            stock.EmpresaId == empresaId && stock.BodegaId == bodegaId.Value));
    }

    private IQueryable<TransferenciaInventarioEntity> BuildTransferenciasQuery()
    {
        return dbContext.TransferenciasInventario
            .Include(transferencia => transferencia.BodegaOrigen)
            .Include(transferencia => transferencia.BodegaDestino)
            .Include(transferencia => transferencia.Detalles)
                .ThenInclude(detalle => detalle.Producto)
                    .ThenInclude(producto => producto.ProductosBodega);
    }

    private static string BuildTransferenciaReferencia(TransferenciaInventarioEntity transferencia)
    {
        return $"TRF-{transferencia.FechaEmision:yyyyMMdd}-{transferencia.Id.ToString()[..8]}";
    }

    private static decimal CalculateCostoPromedioEntrada(
        decimal stockGlobalAnterior,
        decimal costoAnterior,
        decimal cantidadEntrada,
        decimal costoUnitarioEntrada)
    {
        var nuevoStock = stockGlobalAnterior + cantidadEntrada;
        if (nuevoStock == 0)
        {
            return 0;
        }

        var valorAnterior = stockGlobalAnterior * costoAnterior;
        var valorEntrada = cantidadEntrada * costoUnitarioEntrada;

        return Math.Round((valorAnterior + valorEntrada) / nuevoStock, 6);
    }

    private static Producto MapProducto(ProductoEntity entity, Guid? bodegaId = null)
    {
        var stockActual = bodegaId.HasValue && bodegaId.Value != Guid.Empty
            ? entity.ProductosBodega
                .Where(current => current.BodegaId == bodegaId.Value)
                .Select(current => current.StockActual)
                .FirstOrDefault()
            : entity.ProductosBodega.Sum(current => current.StockActual);

        return new Producto(
            entity.Id,
            entity.Codigo,
            entity.Nombre,
            entity.Descripcion,
            entity.CategoriaId,
            entity.UnidadMedida,
            entity.NaturalezaItem,
            entity.CodigoIva,
            entity.PorcentajeIva,
            entity.PrecioVenta,
            entity.CostoReferencial,
            stockActual,
            entity.StockMinimo,
            entity.CostoPromedio,
            entity.ControlaStock,
            entity.AplicaComision,
            entity.TipoComision,
            entity.ValorComision,
            entity.IsActive,
            entity.CreatedAt,
            entity.UpdatedAt);
    }

    private static Producto MapProducto(ProductoPageProjection row) => new(
        row.Id,
        row.Codigo,
        row.Nombre,
        row.Descripcion,
        row.CategoriaId,
        row.UnidadMedida,
        row.NaturalezaItem,
        row.CodigoIva,
        row.PorcentajeIva,
        row.PrecioVenta,
        row.CostoReferencial,
        row.StockActual,
        row.StockMinimo,
        row.CostoPromedio,
        row.ControlaStock,
        row.AplicaComision,
        row.TipoComision,
        row.ValorComision,
        row.IsActive,
        row.CreatedAt,
        row.UpdatedAt);

    private sealed class ProductoPageProjection
    {
        public Guid Id { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public string? Descripcion { get; init; }
        public Guid? CategoriaId { get; init; }
        public string UnidadMedida { get; init; } = string.Empty;
        public string NaturalezaItem { get; init; } = string.Empty;
        public string CodigoIva { get; init; } = string.Empty;
        public decimal PorcentajeIva { get; init; }
        public decimal PrecioVenta { get; init; }
        public decimal CostoReferencial { get; init; }
        public decimal StockActual { get; init; }
        public decimal? StockMinimo { get; init; }
        public decimal CostoPromedio { get; init; }
        public bool ControlaStock { get; init; }
        public bool AplicaComision { get; init; }
        public string? TipoComision { get; init; }
        public decimal? ValorComision { get; init; }
        public bool IsActive { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset? UpdatedAt { get; init; }
    }

    private ProductoEntity MapProductoEntity(Producto producto)
    {
        return new ProductoEntity
        {
            Id = producto.Id,
            EmpresaId = tenantContextAccessor.EmpresaId ?? throw new InvalidOperationException("No existe una empresa activa para el producto."),
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            Descripcion = producto.Descripcion,
            CategoriaId = producto.CategoriaId,
            UnidadMedida = producto.UnidadMedida,
            NaturalezaItem = producto.NaturalezaItem,
            CodigoIva = producto.CodigoIva,
            PorcentajeIva = producto.PorcentajeIva,
            PrecioVenta = producto.PrecioVenta,
            CostoReferencial = producto.CostoReferencial,
            StockMinimo = producto.StockMinimo,
            CostoPromedio = producto.CostoPromedio,
            ControlaStock = producto.ControlaStock,
            AplicaComision = producto.AplicaComision,
            TipoComision = producto.TipoComision,
            ValorComision = producto.ValorComision,
            IsActive = producto.IsActive,
            CreatedAt = producto.CreatedAt,
            UpdatedAt = producto.UpdatedAt
        };
    }

    private static KardexMovimiento MapKardex(KardexMovimientoEntity entity)
    {
        return new KardexMovimiento(
            entity.Id,
            entity.ProductoId,
            entity.BodegaId,
            entity.Bodega.Nombre,
            entity.TipoMovimiento,
            entity.Concepto,
            entity.Referencia,
            entity.CantidadEntrada,
            entity.CantidadSalida,
            entity.SaldoCantidad,
            entity.CostoUnitario,
            entity.CostoPromedio,
            entity.SaldoValor,
            entity.FechaMovimiento);
    }

    private static void EnsureProductoControlaStock(ProductoEntity producto, string operation)
    {
        if (!producto.ControlaStock)
        {
            throw new InvalidOperationException($"El producto {producto.Nombre} no controla stock, por lo que no puede {operation}.");
        }
    }

    private static Bodega MapBodega(BodegaEntity entity)
    {
        return new Bodega(
            entity.Id,
            entity.EmpresaId,
            entity.Codigo,
            entity.Nombre,
            entity.Direccion,
            entity.EsPrincipal,
            entity.IsActive,
            entity.CreatedAt,
            entity.UpdatedAt);
    }

    private static TransferenciaInventarioResponse MapTransferencia(TransferenciaInventarioEntity entity)
    {
        var detalles = entity.Detalles
            .OrderBy(detalle => detalle.Producto.Nombre)
            .Select(detalle => new TransferenciaInventarioDetalleResponse
            {
                Id = detalle.Id,
                ProductoId = detalle.ProductoId,
                ProductoCodigo = detalle.Producto.Codigo,
                ProductoNombre = detalle.Producto.Nombre,
                CantidadEnviada = detalle.CantidadEnviada,
                CantidadRecibida = detalle.CantidadRecibida,
                CostoUnitario = detalle.CostoUnitario
            })
            .ToArray();

        return new TransferenciaInventarioResponse
        {
            Id = entity.Id,
            BodegaOrigenId = entity.BodegaOrigenId,
            BodegaOrigenNombre = entity.BodegaOrigen.Nombre,
            BodegaDestinoId = entity.BodegaDestinoId,
            BodegaDestinoNombre = entity.BodegaDestino.Nombre,
            FechaEmision = entity.FechaEmision,
            FechaTraslado = entity.FechaTraslado,
            Estado = entity.Estado,
            MotivoTraslado = entity.MotivoTraslado,
            GuiaRemisionId = entity.GuiaRemisionId,
            TotalUnidades = detalles.Sum(detalle => detalle.CantidadEnviada),
            TotalRecibido = detalles.Sum(detalle => detalle.CantidadRecibida),
            Detalles = detalles
        };
    }
}

