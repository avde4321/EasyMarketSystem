-- SQL Server / SSMS. Ejecutar TODO en la misma ventana/conexion.
-- Crea solo un procedimiento TEMPORAL (#) y tablas temporales; no modifica
-- tablas de negocio. No ejecutar dentro de una transaccion de la aplicacion.
-- Devuelve la parte SQL del dashboard gerencial, NO el entrenamiento ML.NET.
-- Cambiar @EmpresaId al final si el nombre de la demo no coincide.
SET NOCOUNT ON;
IF OBJECT_ID('tempdb..#EmDashboardBenchmark') IS NOT NULL DROP PROCEDURE #EmDashboardBenchmark;
GO
CREATE PROCEDURE #EmDashboardBenchmark
    @EmpresaId uniqueidentifier,
    @Desde datetimeoffset,
    @Hasta datetimeoffset,
    @Offset varchar(6) = '-05:00'
AS
BEGIN
    SET NOCOUNT ON;
    IF @EmpresaId IS NULL OR @EmpresaId = '00000000-0000-0000-0000-000000000000'
        THROW 50000, 'EmpresaId requerido.', 1;
    IF @Desde IS NULL OR @Hasta IS NULL OR @Hasta <= @Desde
        THROW 50001, 'Rango invalido.', 1;

    DECLARE @AnteriorDesde datetimeoffset = DATEADD(year, -1, @Desde),
            @AnteriorHasta datetimeoffset = DATEADD(year, -1, @Hasta),
            @HistDesde datetimeoffset = DATEADD(day, -60, @Desde);

    -- 1. Resumen financiero. Estados y fallback de costo segun EF.
    DECLARE @Ventas decimal(28, 8), @Compras decimal(28, 8), @Inventario decimal(28, 8),
            @Servicios decimal(28, 8), @CostoDetalle decimal(28, 8), @CostoKardex decimal(28, 8),
            @VentasAnterior decimal(28, 8);
    SELECT @Ventas = COALESCE(SUM(Total), 0) FROM dbo.Facturas
    WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
      AND Estado IN ('AUTORIZADO', 'PENDIENTE');
    SELECT @Compras = COALESCE(SUM(ImporteTotal), 0) FROM dbo.Compras
    WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
      AND EstadoCompra = 'Registrada';
    SELECT @Inventario = COALESCE(SUM(CASE WHEN p.ControlaStock = 1 THEN d.Total ELSE 0 END), 0),
           @Servicios = COALESCE(SUM(CASE WHEN p.ControlaStock = 0 THEN d.Total ELSE 0 END), 0),
           @CostoDetalle = COALESCE(SUM(CASE WHEN p.ControlaStock = 1 THEN d.CostoHistoricoTotal ELSE 0 END), 0)
    FROM dbo.Facturas f
    JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
    JOIN dbo.Productos p ON p.Id = d.ProductoId AND p.EmpresaId = @EmpresaId
    WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
      AND f.Estado IN ('AUTORIZADO', 'PENDIENTE');
    SELECT @CostoKardex = ROUND(COALESCE(SUM(CostoTotal), 0), 2) FROM dbo.KardexMovimientos
    WHERE EmpresaId = @EmpresaId AND FechaMovimiento >= @Desde AND FechaMovimiento < @Hasta
      AND TipoMovimiento = 'SALIDA_VENTA';
    SELECT @VentasAnterior = COALESCE(SUM(Total), 0) FROM dbo.Facturas
    WHERE EmpresaId = @EmpresaId AND FechaEmision >= @AnteriorDesde AND FechaEmision < @AnteriorHasta
      AND Estado IN ('AUTORIZADO', 'PENDIENTE');
    SELECT ROUND(@Ventas, 2) AS TotalVentasFacturadas, ROUND(@Inventario, 2) AS VentasInventario,
           ROUND(@Servicios, 2) AS IngresosPorServicios, ROUND(@Compras, 2) AS TotalComprasRegistradas,
           ROUND(@Ventas - CASE WHEN @CostoDetalle > 0 THEN @CostoDetalle ELSE @CostoKardex END, 2) AS MargenGananciaEstimado,
           ROUND(@VentasAnterior, 2) AS VentasMismoMesAnterior,
           CASE WHEN ROUND(@VentasAnterior, 2) = 0 THEN CASE WHEN ROUND(@Ventas, 2) > 0 THEN 100.0 ELSE 0 END
                ELSE ROUND((ROUND(@Ventas, 2) - ROUND(@VentasAnterior, 2)) / NULLIF(ROUND(@VentasAnterior, 2), 0) * 100, 2) END AS VariacionInteranual;

    -- 2. Top de la consulta actual: el primer ranking incluye todos los tipos;
    -- el segundo solo servicios. Se ordena antes del redondeo.
    ;WITH Lineas AS (
        SELECT d.ProductoId, d.CodigoProducto, d.NombreProducto, p.ControlaStock,
               SUM(d.Cantidad) AS Cantidad, SUM(d.Total) AS Total, SUM(d.CostoHistoricoTotal) AS Costo
        FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
        JOIN dbo.Productos p ON p.Id = d.ProductoId AND p.EmpresaId = @EmpresaId
        WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
          AND f.Estado IN ('AUTORIZADO', 'PENDIENTE')
        GROUP BY d.ProductoId, d.CodigoProducto, d.NombreProducto, p.ControlaStock
    )
    SELECT * INTO #Lineas FROM Lineas;
    SELECT TOP (5) ProductoId, CodigoProducto, NombreProducto, ROUND(Cantidad, 2) AS CantidadVendida,
           ROUND(Total, 2) AS TotalVendido, ROUND(Costo, 2) AS CostoEstimado, ROUND(Total-Costo, 2) AS MargenEstimado
    FROM #Lineas ORDER BY Cantidad DESC, Total DESC;
    SELECT TOP (5) ProductoId, CodigoProducto, NombreProducto, ROUND(Cantidad, 2) AS CantidadVendida,
           ROUND(Total, 2) AS TotalVendido, CAST(0 AS decimal(18,2)) AS CostoEstimado, ROUND(Total, 2) AS MargenEstimado
    FROM #Lineas WHERE ControlaStock = 0 ORDER BY Total DESC, Cantidad DESC;

    -- 3. Productividad: incluye usuarios operativos activos sin ventas.
    ;WITH Ventas AS (
        SELECT UsuarioId, COUNT_BIG(*) AS Comprobantes, SUM(Total) AS Total
        FROM dbo.Facturas WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
          AND Estado IN ('AUTORIZADO', 'PENDIENTE') GROUP BY UsuarioId
    )
    SELECT TOP (8) u.Id AS UsuarioId, u.DisplayName AS Usuario, COALESCE(v.Comprobantes, 0) AS Comprobantes,
           ROUND(COALESCE(v.Total, 0), 2) AS TotalVentas
    FROM dbo.SecurityUsers u LEFT JOIN Ventas v ON v.UsuarioId = u.Id
    WHERE u.EmpresaId = @EmpresaId AND u.IsActive = 1 AND EXISTS (
        SELECT 1 FROM dbo.SecurityUserRoles ur JOIN dbo.SecurityRoles r ON r.Id = ur.RoleId
        WHERE ur.UserId = u.Id AND (r.EmpresaId IS NULL OR r.EmpresaId = @EmpresaId)
          AND r.Name IN ('Cajero', 'AsesorComercial'))
    ORDER BY ROUND(COALESCE(v.Total, 0), 2) DESC, u.DisplayName;

    -- 4. Entradas para prediccion: top 15 por cantidad desde inicio de mes - 60 dias.
    SELECT TOP (15) d.ProductoId INTO #TopIds
    FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
    WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @HistDesde AND f.FechaEmision < @Hasta
      AND f.Estado IN ('AUTORIZADO', 'PENDIENTE')
    GROUP BY d.ProductoId ORDER BY SUM(d.Cantidad) DESC;
    SELECT pb.ProductoId, pb.BodegaId, p.Codigo, p.Nombre, b.Nombre AS BodegaNombre,
           pb.StockActual, COALESCE(p.StockMinimo, 0) AS StockMinimo, p.CostoPromedio
    FROM dbo.ProductosBodega pb JOIN #TopIds t ON t.ProductoId = pb.ProductoId
    JOIN dbo.Productos p ON p.Id = pb.ProductoId AND p.EmpresaId = @EmpresaId
    JOIN dbo.Bodegas b ON b.Id = pb.BodegaId AND b.EmpresaId = @EmpresaId
    WHERE pb.EmpresaId = @EmpresaId AND p.IsActive = 1 AND p.ControlaStock = 1 AND b.IsActive = 1;
    -- Consumos diarios para .NET. Mantiene el filtro legado de Concepto.
    SELECT k.ProductoId, k.BodegaId, CONVERT(date, SWITCHOFFSET(k.FechaMovimiento, @Offset)) AS Fecha,
           ROUND(SUM(k.CantidadSalida), 4) AS Cantidad
    FROM dbo.KardexMovimientos k JOIN #TopIds t ON t.ProductoId = k.ProductoId
    WHERE k.EmpresaId = @EmpresaId AND k.FechaMovimiento >= @HistDesde AND k.FechaMovimiento < @Hasta
      AND k.TipoMovimiento IN ('SALIDA_VENTA', 'Salida') AND k.Concepto LIKE N'%Factura%'
    GROUP BY k.ProductoId, k.BodegaId, CONVERT(date, SWITCHOFFSET(k.FechaMovimiento, @Offset))
    ORDER BY k.ProductoId, k.BodegaId, Fecha;
END;
GO
-- 5. Prueba. Si hace falta, sustituya NULL por 'GUID-DE-LA-EMPRESA-DEMO'.
DECLARE @EmpresaId uniqueidentifier = NULL;
IF @EmpresaId IS NULL
BEGIN
    IF (SELECT COUNT(*) FROM dbo.EmpresasEmisoras WHERE RazonSocial = N'EasyMarket Demo S.A.' OR NombreComercial = N'EasyMarket Demo S.A.') <> 1
    BEGIN
        SELECT Id, RazonSocial, NombreComercial FROM dbo.EmpresasEmisoras
        WHERE RazonSocial LIKE N'%Demo%' OR NombreComercial LIKE N'%Demo%';
        THROW 50002, 'Seleccione el Id correcto de demo y asignelo a @EmpresaId.', 1;
    END;
    SELECT @EmpresaId = Id FROM dbo.EmpresasEmisoras
    WHERE RazonSocial = N'EasyMarket Demo S.A.' OR NombreComercial = N'EasyMarket Demo S.A.';
END;
IF NOT EXISTS (SELECT 1 FROM dbo.EmpresasEmisoras WHERE Id = @EmpresaId)
    THROW 50003, 'Empresa inexistente.', 1;
-- Ajuste el offset si la API usa otra zona horaria local.
DECLARE @Ahora datetimeoffset = SWITCHOFFSET(SYSDATETIMEOFFSET(), '-05:00');
DECLARE @Desde datetimeoffset = TODATETIMEOFFSET(CAST(DATEFROMPARTS(YEAR(@Ahora), MONTH(@Ahora), 1) AS datetime2), '-05:00');
DECLARE @Hasta datetimeoffset = DATEADD(month, 1, @Desde);
SELECT @EmpresaId AS EmpresaId, @Desde AS Desde, @Hasta AS Hasta;
DECLARE @Inicio datetime2(7) = SYSDATETIME();
SET STATISTICS IO ON;
SET STATISTICS TIME ON;
EXEC #EmDashboardBenchmark @EmpresaId, @Desde, @Hasta, '-05:00';
SET STATISTICS TIME OFF;
SET STATISTICS IO OFF;
SELECT DATEDIFF_BIG(millisecond, @Inicio, SYSDATETIME()) AS DuracionTotalMs;
GO
DROP PROCEDURE #EmDashboardBenchmark;
GO
-- Compare CPU time, elapsed time y logical reads en Mensajes. Repita 3 veces
-- con iguales parametros y carga similar; no use DBCC FREEPROCCACHE en VPS.
-- La duracion total incluye envio/render de resultados en SSMS. No equivale
-- al tiempo del endpoint: faltan red, EF, prediccion ML.NET y alertas generales.
