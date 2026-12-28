-- Solo lectura. En SSMS indique una empresa autorizada y conserve el mismo rango
-- antes y después de aplicar OptimizeDashboardIndexes. Fin exclusivo.
DECLARE @EmpresaId uniqueidentifier = NULL;
DECLARE @Desde datetimeoffset = '2026-12-01T00:00:00-05:00';
DECLARE @Hasta datetimeoffset = '2027-01-01T00:00:00-05:00';
IF @EmpresaId IS NULL OR @EmpresaId = '00000000-0000-0000-0000-000000000000'
    THROW 50000, 'Indique un EmpresaId valido.', 1;
IF @Hasta <= @Desde THROW 50001, 'Rango invalido.', 1;

SET STATISTICS IO ON;
SET STATISTICS TIME ON;

SELECT SUM(Total) AS Ventas
FROM dbo.Facturas
WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
  AND Estado IN ('AUTORIZADO', 'PENDIENTE');

SELECT TOP (15) d.ProductoId, SUM(d.Cantidad) AS Cantidad, SUM(d.Total) AS Total
FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
  AND f.Estado IN ('AUTORIZADO', 'PENDIENTE')
GROUP BY d.ProductoId ORDER BY SUM(d.Cantidad) DESC;

-- Diferencias entre el filtro legado y FacturaId: revisar antes de sustituir LIKE.
SELECT COUNT_BIG(CASE WHEN Concepto LIKE N'%Factura%' AND FacturaId IS NULL THEN 1 END) AS SoloTexto,
       COUNT_BIG(CASE WHEN (Concepto NOT LIKE N'%Factura%' OR Concepto IS NULL) AND FacturaId IS NOT NULL THEN 1 END) AS SoloFacturaId
FROM dbo.KardexMovimientos
WHERE EmpresaId = @EmpresaId AND FechaMovimiento >= @Desde AND FechaMovimiento < @Hasta
  AND TipoMovimiento IN ('SALIDA_VENTA', 'Salida');

SET STATISTICS IO OFF;
SET STATISTICS TIME OFF;
-- Compare lecturas logicas y tiempos con los mismos parametros y carga similar.
-- No limpie caches compartidas en produccion. Repita varias veces.
