/*
 EasyMarket: diagnóstico del dashboard gerencial (SQL Server).
 Seleccione la base correcta en SSMS y asigne @EmpresaId antes de ejecutar.
 Solo lectura de tablas de negocio. No ejecuta la evaluación/escritura de alertas.
 Es una reconstrucción de las consultas del código, no el SQL literal emitido por EF.
*/
SET NOCOUNT ON;
DECLARE @EmpresaId uniqueidentifier = NULL; -- Sustituir por el Id real de la empresa autorizada
DECLARE @OffsetMinutos int = -300; -- Ajustar a la zona local del proceso API para igualar DateTimeOffset.Now
DECLARE @Ahora datetimeoffset = SWITCHOFFSET(SYSDATETIMEOFFSET(), @OffsetMinutos);
DECLARE @Desde datetimeoffset = TODATETIMEOFFSET(
    CONVERT(datetime2, DATEFROMPARTS(YEAR(@Ahora), MONTH(@Ahora), 1)), @OffsetMinutos);
DECLARE @Hasta datetimeoffset = DATEADD(month, 1, @Desde);
DECLARE @AnteriorDesde datetimeoffset = DATEADD(year, -1, @Desde);
DECLARE @AnteriorHasta datetimeoffset = DATEADD(year, -1, @Hasta);
DECLARE @HistorialDesde datetimeoffset = DATEADD(day, -60, @Desde);

IF @EmpresaId IS NULL OR @EmpresaId = '00000000-0000-0000-0000-000000000000'
    THROW 50000, 'Asigne un EmpresaId válido antes de consultar.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.EmpresasEmisoras WHERE Id = @EmpresaId)
    THROW 50001, 'La empresa no existe en esta base.', 1;

-- 1. Contexto del período
SELECT DB_NAME() AS BaseActual, @EmpresaId AS EmpresaId, @Desde AS DesdeInclusivo,
       @Hasta AS HastaExclusivo, @HistorialDesde AS InicioHistorial;

-- 2. Indicadores financieros: facturas autorizadas o pendientes y compras registradas.
-- El código usa el total de cada detalle para separar inventario y servicios.
;WITH Ventas AS (
    SELECT Id, Total FROM dbo.Facturas
    WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
      AND Estado IN ('AUTORIZADO', 'PENDIENTE')
), Detalles AS (
    SELECT d.Total, d.CostoHistoricoTotal, p.ControlaStock
    FROM Ventas v JOIN dbo.FacturaDetalles d ON d.FacturaId = v.Id
    JOIN dbo.Productos p ON p.Id = d.ProductoId AND p.EmpresaId = @EmpresaId
), S AS (
    SELECT COALESCE(SUM(CASE WHEN ControlaStock = 1 THEN Total ELSE 0 END), 0) AS Inventario,
           COALESCE(SUM(CASE WHEN ControlaStock = 0 THEN Total ELSE 0 END), 0) AS Servicios,
           COALESCE(SUM(CASE WHEN ControlaStock = 1 THEN CostoHistoricoTotal ELSE 0 END), 0) AS Costo
    FROM Detalles
), V AS (SELECT COALESCE(SUM(Total), 0) AS Total FROM Ventas),
C AS (
    SELECT COALESCE(SUM(ImporteTotal), 0) AS Total FROM dbo.Compras
    WHERE EmpresaId = @EmpresaId AND EstadoCompra = 'Registrada'
      AND FechaEmision >= @Desde AND FechaEmision < @Hasta
), K AS (
    SELECT COALESCE(SUM(CostoTotal), 0) AS Costo FROM dbo.KardexMovimientos
    WHERE EmpresaId = @EmpresaId AND TipoMovimiento = 'SALIDA_VENTA'
      AND FechaMovimiento >= @Desde AND FechaMovimiento < @Hasta
)
SELECT ROUND(V.Total, 2) AS VentasFacturadas, ROUND(S.Inventario, 2) AS VentasInventario,
       ROUND(S.Servicios, 2) AS IngresosServicios, ROUND(C.Total, 2) AS ComprasRegistradas,
       ROUND(V.Total - CASE WHEN S.Costo > 0 THEN S.Costo ELSE K.Costo END, 2) AS MargenEstimado
FROM V CROSS JOIN S CROSS JOIN C CROSS JOIN K;

-- 3. Top 5 productos por cantidad, luego importe (el código no filtra ControlaStock aquí).
SELECT TOP (5) d.ProductoId, d.CodigoProducto, d.NombreProducto,
       ROUND(SUM(d.Cantidad), 2) AS CantidadVendida, ROUND(SUM(d.Total), 2) AS TotalVendido,
       ROUND(SUM(d.CostoHistoricoTotal), 2) AS CostoEstimado,
       ROUND(SUM(d.Total) - SUM(d.CostoHistoricoTotal), 2) AS MargenEstimado
FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
JOIN dbo.Productos p ON p.Id = d.ProductoId AND p.EmpresaId = @EmpresaId
WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
  AND f.Estado IN ('AUTORIZADO', 'PENDIENTE') AND p.ControlaStock = 1
GROUP BY d.ProductoId, d.CodigoProducto, d.NombreProducto
ORDER BY SUM(d.Cantidad) DESC, SUM(d.Total) DESC;

-- 4. Top 5 servicios (importe, luego cantidad).
SELECT TOP (5) d.ProductoId, d.CodigoProducto, d.NombreProducto,
       ROUND(SUM(d.Cantidad), 2) AS CantidadVendida, ROUND(SUM(d.Total), 2) AS TotalVendido,
       CAST(0 AS decimal(18,2)) AS CostoEstimado, ROUND(SUM(d.Total), 2) AS MargenEstimado
FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
JOIN dbo.Productos p ON p.Id = d.ProductoId AND p.EmpresaId = @EmpresaId
WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
  AND f.Estado IN ('AUTORIZADO', 'PENDIENTE') AND p.ControlaStock = 0
GROUP BY d.ProductoId, d.CodigoProducto, d.NombreProducto
ORDER BY SUM(d.Total) DESC, SUM(d.Cantidad) DESC;

-- 5. Comparativo interanual. La variación final se calcula en .NET.
SELECT ROUND(COALESCE(SUM(Total), 0), 2) AS VentasMismoMesAnioAnterior
FROM dbo.Facturas
WHERE EmpresaId = @EmpresaId AND FechaEmision >= @AnteriorDesde AND FechaEmision < @AnteriorHasta
  AND Estado IN ('AUTORIZADO', 'PENDIENTE');

-- 6. Productividad: usuarios activos con roles Cajero o AsesorComercial.
-- Se exige acceso activo a la empresa; incluye usuarios sin ventas.
SELECT TOP (8) u.Id AS UsuarioId, u.DisplayName AS Usuario, COUNT(f.Id) AS Comprobantes,
       ROUND(COALESCE(SUM(f.Total), 0), 2) AS TotalVentas
FROM dbo.SecurityUsers u
LEFT JOIN dbo.Facturas f ON f.UsuarioId = u.Id AND f.EmpresaId = @EmpresaId
    AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
    AND f.Estado IN ('AUTORIZADO', 'PENDIENTE')
WHERE u.IsActive = 1
  AND EXISTS (SELECT 1 FROM dbo.SecurityUserEmpresas ue
              WHERE ue.SecurityUserId = u.Id AND ue.EmpresaId = @EmpresaId AND ue.IsActive = 1)
  AND EXISTS (SELECT 1 FROM dbo.SecurityUserRoles ur JOIN dbo.SecurityRoles r ON r.Id = ur.RoleId
              WHERE ur.UserId = u.Id AND (r.EmpresaId IS NULL OR r.EmpresaId = @EmpresaId)
                AND r.Name IN ('Cajero', 'AsesorComercial'))
GROUP BY u.Id, u.DisplayName
ORDER BY COALESCE(SUM(f.Total), 0) DESC, u.DisplayName;

-- 7. Insumos de predicción: los 15 productos de mayor consumo y movimientos.
-- La aplicación agrupa por producto/bodega/día y calcula el pronóstico en .NET.
;WITH TopIds AS (
    SELECT TOP (15) d.ProductoId
    FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
    WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @HistorialDesde AND f.FechaEmision < @Hasta
      AND f.Estado IN ('AUTORIZADO', 'PENDIENTE')
    GROUP BY d.ProductoId ORDER BY SUM(d.Cantidad) DESC
)
SELECT pb.ProductoId, p.Codigo, p.Nombre, pb.BodegaId, b.Nombre AS Bodega,
       pb.StockActual, p.StockMinimo, p.CostoPromedio
FROM dbo.ProductosBodega pb
JOIN TopIds t ON t.ProductoId = pb.ProductoId
JOIN dbo.Productos p ON p.Id = pb.ProductoId AND p.EmpresaId = @EmpresaId
JOIN dbo.Bodegas b ON b.Id = pb.BodegaId AND b.EmpresaId = @EmpresaId
WHERE pb.EmpresaId = @EmpresaId AND p.IsActive = 1 AND p.ControlaStock = 1 AND b.IsActive = 1;

;WITH TopIds AS (
    SELECT TOP (15) d.ProductoId
    FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
    WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @HistorialDesde AND f.FechaEmision < @Hasta
      AND f.Estado IN ('AUTORIZADO', 'PENDIENTE')
    GROUP BY d.ProductoId ORDER BY SUM(d.Cantidad) DESC
)
SELECT k.ProductoId, k.BodegaId, k.FechaMovimiento, k.CantidadSalida
FROM dbo.KardexMovimientos k JOIN TopIds t ON t.ProductoId = k.ProductoId
WHERE k.EmpresaId = @EmpresaId AND k.FechaMovimiento >= @HistorialDesde AND k.FechaMovimiento < @Hasta
  AND k.TipoMovimiento IN ('SALIDA_VENTA', 'Salida') AND k.Concepto LIKE '%Factura%'
ORDER BY k.ProductoId, k.BodegaId, k.FechaMovimiento;

-- 8. Semáforo: estado persistido, no recalcula alertas como lo hace el endpoint.
SELECT Severidad, COUNT(*) AS Cantidad
FROM dbo.EmpresaAlertas
WHERE EmpresaId = @EmpresaId AND Estado = 'Activa'
GROUP BY Severidad;
