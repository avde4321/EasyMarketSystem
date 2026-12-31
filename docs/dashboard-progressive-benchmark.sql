-- Ejecutar en SSMS sobre la misma base, con un usuario de solo lectura con EXECUTE.
-- Sustituir NULL por el Id de la empresa autorizada. No limpia cachés ni modifica datos.
DECLARE @EmpresaId uniqueidentifier = NULL;
IF @EmpresaId IS NULL OR @EmpresaId = '00000000-0000-0000-0000-000000000000'
    THROW 50000, 'Indique EmpresaId.', 1;
-- Usar la misma ventana y zona horaria que la API.
DECLARE @Desde datetimeoffset(7) = '2026-12-01T00:00:00-05:00',
        @Hasta datetimeoffset(7) = '2027-01-01T00:00:00-05:00',
        @Zona nvarchar(128) = N'SA Pacific Standard Time',
        @Inicio datetime2(7);
SET STATISTICS IO ON;
SET STATISTICS TIME ON;
-- Activar "Include Actual Execution Plan" en SSMS para inspeccionar scans/spills.
SET @Inicio = SYSUTCDATETIME();
EXEC dbo.DashboardGerencialV1 @EmpresaId, @Desde, @Hasta, @Zona, 1, 1;
EXEC dbo.DashboardGerencialV1 @EmpresaId, @Desde, @Hasta, @Zona, 0, 0;
SELECT N'Antes: resumen + insights SQL' AS Medicion, DATEDIFF_BIG(microsecond,@Inicio,SYSUTCDATETIME()) / 1000.0 AS Milisegundos;
SET @Inicio = SYSUTCDATETIME();
EXEC dbo.DashboardGerencialV1 @EmpresaId, @Desde, @Hasta, @Zona, 1, 1;
EXEC dbo.DashboardWidgetsV1 @EmpresaId, @Desde, @Hasta, @Zona, 0;
SELECT N'Después: carga inicial SQL' AS Medicion, DATEDIFF_BIG(microsecond,@Inicio,SYSUTCDATETIME()) / 1000.0 AS Milisegundos;
SET @Inicio = SYSUTCDATETIME();
EXEC dbo.DashboardWidgetsV1 @EmpresaId, @Desde, @Hasta, @Zona, 1;
SELECT N'Después: predicción SQL bajo demanda' AS Medicion, DATEDIFF_BIG(microsecond,@Inicio,SYSUTCDATETIME()) / 1000.0 AS Milisegundos;
SET STATISTICS TIME OFF;
SET STATISTICS IO OFF;
-- Repetir alternando orden y comparar lecturas lógicas, CPU y mediana/p95.
-- Estos tiempos incluyen transferencia al cliente SSMS; no incluyen HTTP, ML.NET,
-- semáforo ni caché de aplicación. No equivalen a latencia de pantalla.
