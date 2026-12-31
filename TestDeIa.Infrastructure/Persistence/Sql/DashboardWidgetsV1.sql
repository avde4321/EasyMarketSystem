CREATE OR ALTER PROCEDURE dbo.DashboardWidgetsV1
    @EmpresaId uniqueidentifier,
    @Desde datetimeoffset(7),
    @Hasta datetimeoffset(7),
    @ZonaHoraria nvarchar(128),
    @Prediccion bit
AS
BEGIN
    SET NOCOUNT ON;
    IF @EmpresaId IS NULL OR @EmpresaId = '00000000-0000-0000-0000-000000000000'
        THROW 50000, 'EmpresaId requerido.', 1;
    IF @Desde IS NULL OR @Hasta IS NULL OR @Hasta <= @Desde OR @Prediccion IS NULL
        THROW 50001, 'Periodo invalido.', 1;
    IF NOT EXISTS (SELECT 1 FROM sys.time_zone_info WHERE name = @ZonaHoraria)
        THROW 50002, 'Zona horaria invalida.', 1;

    IF @Prediccion = 0
    BEGIN
        DECLARE @Actual decimal(28,8), @Anterior decimal(28,8);
        SELECT @Actual = COALESCE(SUM(Total), 0) FROM dbo.Facturas
        WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
          AND Estado IN ('AUTORIZADO', 'PENDIENTE');
        SELECT @Anterior = COALESCE(SUM(Total), 0) FROM dbo.Facturas
        WHERE EmpresaId = @EmpresaId AND FechaEmision >= DATEADD(year,-1,@Desde)
          AND FechaEmision < DATEADD(year,-1,@Hasta) AND Estado IN ('AUTORIZADO', 'PENDIENTE');
        SELECT ROUND(@Actual,2), ROUND(@Anterior,2);
        SELECT d.ProductoId, d.CodigoProducto, d.NombreProducto, p.ControlaStock,
               SUM(d.Cantidad) AS Cantidad, SUM(d.Total) AS Total, SUM(d.CostoHistoricoTotal) AS Costo
        INTO #Lineas FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
        JOIN dbo.Productos p ON p.Id = d.ProductoId AND p.EmpresaId = @EmpresaId
        WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
          AND f.Estado IN ('AUTORIZADO', 'PENDIENTE')
        GROUP BY d.ProductoId, d.CodigoProducto, d.NombreProducto, p.ControlaStock;
        SELECT TOP (5) ProductoId, CodigoProducto, NombreProducto, ROUND(Cantidad,2),
               ROUND(Total,2), ROUND(Costo,2), ROUND(Total-Costo,2)
        FROM #Lineas ORDER BY Cantidad DESC, Total DESC;
        SELECT TOP (5) ProductoId, CodigoProducto, NombreProducto, ROUND(Cantidad,2),
               ROUND(Total,2), CAST(0 AS decimal(18,2)), ROUND(Total,2)
        FROM #Lineas WHERE ControlaStock = 0 ORDER BY Total DESC, Cantidad DESC;
        ;WITH Ventas AS (
            SELECT UsuarioId, COUNT_BIG(*) AS Comprobantes, SUM(Total) AS Total
            FROM dbo.Facturas WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
              AND Estado IN ('AUTORIZADO', 'PENDIENTE') GROUP BY UsuarioId
        )
        SELECT TOP (8) u.Id, u.DisplayName, COALESCE(v.Comprobantes,0), ROUND(COALESCE(v.Total,0),2)
        FROM dbo.SecurityUsers u LEFT JOIN Ventas v ON v.UsuarioId = u.Id
        WHERE u.IsActive = 1 AND EXISTS (
            SELECT 1 FROM dbo.SecurityUserEmpresas ue WHERE ue.SecurityUserId = u.Id
              AND ue.EmpresaId = @EmpresaId AND ue.IsActive = 1) AND EXISTS (
            SELECT 1 FROM dbo.SecurityUserRoles ur JOIN dbo.SecurityRoles r ON r.Id = ur.RoleId
            WHERE ur.UserId = u.Id AND (r.EmpresaId IS NULL OR r.EmpresaId = @EmpresaId)
              AND r.Name IN ('Cajero','AsesorComercial'))
        ORDER BY ROUND(COALESCE(v.Total,0),2) DESC, u.DisplayName;
        RETURN;
    END;

    DECLARE @HistDesde datetimeoffset(7) = DATEADD(day,-60,@Desde);
    SELECT TOP (15) d.ProductoId INTO #TopIds
    FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
    WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @HistDesde AND f.FechaEmision < @Hasta
      AND f.Estado IN ('AUTORIZADO','PENDIENTE')
    GROUP BY d.ProductoId ORDER BY SUM(d.Cantidad) DESC;
    SELECT pb.ProductoId, pb.BodegaId, p.Codigo, p.Nombre, b.Nombre, pb.StockActual,
           COALESCE(p.StockMinimo,0), p.CostoPromedio
    FROM dbo.ProductosBodega pb JOIN #TopIds t ON t.ProductoId = pb.ProductoId
    JOIN dbo.Productos p ON p.Id = pb.ProductoId AND p.EmpresaId = @EmpresaId
    JOIN dbo.Bodegas b ON b.Id = pb.BodegaId AND b.EmpresaId = @EmpresaId
    WHERE pb.EmpresaId = @EmpresaId AND p.IsActive = 1 AND p.ControlaStock = 1 AND b.IsActive = 1;
    SELECT k.ProductoId, k.BodegaId, CONVERT(date,k.FechaMovimiento AT TIME ZONE @ZonaHoraria),
           SUM(k.CantidadSalida)
    FROM dbo.KardexMovimientos k JOIN #TopIds t ON t.ProductoId = k.ProductoId
    WHERE k.EmpresaId = @EmpresaId AND k.FechaMovimiento >= @HistDesde AND k.FechaMovimiento < @Hasta
      AND k.TipoMovimiento IN ('SALIDA_VENTA','Salida') AND k.Concepto LIKE N'%Factura%'
    GROUP BY k.ProductoId, k.BodegaId, CONVERT(date,k.FechaMovimiento AT TIME ZONE @ZonaHoraria)
    ORDER BY k.ProductoId, k.BodegaId, CONVERT(date,k.FechaMovimiento AT TIME ZONE @ZonaHoraria);
END;
