BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228054135_DashboardGerencialStoredProcedureV1'
)
BEGIN
    EXEC(N'CREATE OR ALTER PROCEDURE dbo.DashboardGerencialV1
        @EmpresaId uniqueidentifier,
        @Desde datetimeoffset(7),
        @Hasta datetimeoffset(7),
        @ZonaHoraria nvarchar(128),
        @SoloResumen bit,
        @ResumenCompleto bit
    AS
    BEGIN
        SET NOCOUNT ON;
        IF @EmpresaId IS NULL OR @EmpresaId = ''00000000-0000-0000-0000-000000000000''
            THROW 50000, ''EmpresaId requerido.'', 1;
        IF @Desde IS NULL OR @Hasta IS NULL OR @Hasta <= @Desde OR @SoloResumen IS NULL OR @ResumenCompleto IS NULL
            THROW 50001, ''Parametros de periodo invalidos.'', 1;
        IF NOT EXISTS (SELECT 1 FROM sys.time_zone_info WHERE name = @ZonaHoraria)
            THROW 50002, ''Zona horaria no disponible en SQL Server.'', 1;

        DECLARE @Ventas decimal(28,8), @Compras decimal(28,8) = 0, @Inventario decimal(28,8) = 0,
                @Servicios decimal(28,8) = 0, @CostoDetalle decimal(28,8) = 0,
                @CostoKardex decimal(28,8) = 0, @Anterior decimal(28,8) = 0;
        SELECT @Ventas = COALESCE(SUM(Total), 0) FROM dbo.Facturas
        WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
          AND Estado IN (''AUTORIZADO'', ''PENDIENTE'');
        IF @ResumenCompleto = 1
        BEGIN
            SELECT @Compras = COALESCE(SUM(ImporteTotal), 0) FROM dbo.Compras
            WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
              AND EstadoCompra = ''Registrada'';
            SELECT @Inventario = COALESCE(SUM(CASE WHEN p.ControlaStock = 1 THEN d.Total ELSE 0 END), 0),
                   @Servicios = COALESCE(SUM(CASE WHEN p.ControlaStock = 0 THEN d.Total ELSE 0 END), 0),
                   @CostoDetalle = COALESCE(SUM(CASE WHEN p.ControlaStock = 1 THEN d.CostoHistoricoTotal ELSE 0 END), 0)
            FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
            JOIN dbo.Productos p ON p.Id = d.ProductoId AND p.EmpresaId = @EmpresaId
            WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
              AND f.Estado IN (''AUTORIZADO'', ''PENDIENTE'');
            IF @CostoDetalle <= 0
                SELECT @CostoKardex = ROUND(COALESCE(SUM(CostoTotal), 0), 2) FROM dbo.KardexMovimientos
                WHERE EmpresaId = @EmpresaId AND FechaMovimiento >= @Desde AND FechaMovimiento < @Hasta
                  AND TipoMovimiento = ''SALIDA_VENTA'';
        END;
        IF @SoloResumen = 0
            SELECT @Anterior = COALESCE(SUM(Total), 0) FROM dbo.Facturas
            WHERE EmpresaId = @EmpresaId AND FechaEmision >= DATEADD(year, -1, @Desde)
              AND FechaEmision < DATEADD(year, -1, @Hasta) AND Estado IN (''AUTORIZADO'', ''PENDIENTE'');

        -- 1. Resumen; en modo insights solo se utiliza TotalVentasFacturadas.
        SELECT ROUND(@Ventas, 2) AS TotalVentasFacturadas, ROUND(@Inventario, 2) AS VentasInventario,
               ROUND(@Servicios, 2) AS IngresosPorServicios, ROUND(@Compras, 2) AS TotalComprasRegistradas,
               ROUND(@Ventas - CASE WHEN @CostoDetalle > 0 THEN @CostoDetalle ELSE @CostoKardex END, 2) AS MargenGananciaEstimado,
               ROUND(@Anterior, 2) AS VentasAnterior;
        IF @SoloResumen = 1 RETURN;

        -- Agrega una vez los detalles del mes para ambos rankings.
        SELECT d.ProductoId, d.CodigoProducto, d.NombreProducto, p.ControlaStock,
               SUM(d.Cantidad) AS Cantidad, SUM(d.Total) AS Total, SUM(d.CostoHistoricoTotal) AS Costo
        INTO #Lineas FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
        JOIN dbo.Productos p ON p.Id = d.ProductoId AND p.EmpresaId = @EmpresaId
        WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @Desde AND f.FechaEmision < @Hasta
          AND f.Estado IN (''AUTORIZADO'', ''PENDIENTE'')
        GROUP BY d.ProductoId, d.CodigoProducto, d.NombreProducto, p.ControlaStock;
        -- 2. El ranking legado de productos incluye tambien servicios.
        SELECT TOP (5) ProductoId, CodigoProducto, NombreProducto, ROUND(Cantidad, 2) AS CantidadVendida,
               ROUND(Total, 2) AS TotalVendido, ROUND(Costo, 2) AS CostoEstimado, ROUND(Total-Costo, 2) AS MargenEstimado
        FROM #Lineas ORDER BY Cantidad DESC, Total DESC;
        -- 3. Servicios.
        SELECT TOP (5) ProductoId, CodigoProducto, NombreProducto, ROUND(Cantidad, 2) AS CantidadVendida,
               ROUND(Total, 2) AS TotalVendido, CAST(0 AS decimal(18,2)) AS CostoEstimado, ROUND(Total, 2) AS MargenEstimado
        FROM #Lineas WHERE ControlaStock = 0 ORDER BY Total DESC, Cantidad DESC;
        -- 4. Usuarios operativos, incluidos los de cero ventas.
        ;WITH Ventas AS (
            SELECT UsuarioId, COUNT_BIG(*) AS Comprobantes, SUM(Total) AS Total
            FROM dbo.Facturas WHERE EmpresaId = @EmpresaId AND FechaEmision >= @Desde AND FechaEmision < @Hasta
              AND Estado IN (''AUTORIZADO'', ''PENDIENTE'') GROUP BY UsuarioId
        )
        SELECT TOP (8) u.Id AS UsuarioId, u.DisplayName AS Usuario, COALESCE(v.Comprobantes, 0) AS Comprobantes,
               ROUND(COALESCE(v.Total, 0), 2) AS TotalVentas
        FROM dbo.SecurityUsers u LEFT JOIN Ventas v ON v.UsuarioId = u.Id
        WHERE u.IsActive = 1 AND EXISTS (
            SELECT 1 FROM dbo.SecurityUserEmpresas ue
            WHERE ue.SecurityUserId = u.Id AND ue.EmpresaId = @EmpresaId AND ue.IsActive = 1) AND EXISTS (
            SELECT 1 FROM dbo.SecurityUserRoles ur JOIN dbo.SecurityRoles r ON r.Id = ur.RoleId
            WHERE ur.UserId = u.Id AND (r.EmpresaId IS NULL OR r.EmpresaId = @EmpresaId)
              AND r.Name IN (''Cajero'', ''AsesorComercial''))
        ORDER BY ROUND(COALESCE(v.Total, 0), 2) DESC, u.DisplayName;

        -- 5 y 6. Historial para el pronostico .NET; no se entrena en SQL.
        DECLARE @HistDesde datetimeoffset(7) = DATEADD(day, -60, @Desde);
        SELECT TOP (15) d.ProductoId INTO #TopIds
        FROM dbo.Facturas f JOIN dbo.FacturaDetalles d ON d.FacturaId = f.Id
        WHERE f.EmpresaId = @EmpresaId AND f.FechaEmision >= @HistDesde AND f.FechaEmision < @Hasta
          AND f.Estado IN (''AUTORIZADO'', ''PENDIENTE'')
        GROUP BY d.ProductoId ORDER BY SUM(d.Cantidad) DESC;
        SELECT pb.ProductoId, pb.BodegaId, p.Codigo, p.Nombre, b.Nombre AS BodegaNombre,
               pb.StockActual, COALESCE(p.StockMinimo, 0) AS StockMinimo, p.CostoPromedio
        FROM dbo.ProductosBodega pb JOIN #TopIds t ON t.ProductoId = pb.ProductoId
        JOIN dbo.Productos p ON p.Id = pb.ProductoId AND p.EmpresaId = @EmpresaId
        JOIN dbo.Bodegas b ON b.Id = pb.BodegaId AND b.EmpresaId = @EmpresaId
        WHERE pb.EmpresaId = @EmpresaId AND p.IsActive = 1 AND p.ControlaStock = 1 AND b.IsActive = 1;
        SELECT k.ProductoId, k.BodegaId, CONVERT(date, k.FechaMovimiento AT TIME ZONE @ZonaHoraria) AS Fecha,
               SUM(k.CantidadSalida) AS Cantidad
        FROM dbo.KardexMovimientos k JOIN #TopIds t ON t.ProductoId = k.ProductoId
        WHERE k.EmpresaId = @EmpresaId AND k.FechaMovimiento >= @HistDesde AND k.FechaMovimiento < @Hasta
          AND k.TipoMovimiento IN (''SALIDA_VENTA'', ''Salida'') AND k.Concepto LIKE N''%Factura%''
        GROUP BY k.ProductoId, k.BodegaId, CONVERT(date, k.FechaMovimiento AT TIME ZONE @ZonaHoraria)
        ORDER BY k.ProductoId, k.BodegaId, Fecha;
    END;
    ');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228054135_DashboardGerencialStoredProcedureV1'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261228054135_DashboardGerencialStoredProcedureV1', N'10.0.16');
END;

COMMIT;
GO
