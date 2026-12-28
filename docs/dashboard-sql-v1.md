# Dashboard gerencial: SQL V1

## Estado y alcance

`dbo.DashboardGerencialV1` agrupa el resumen, rankings, productividad, comparativo e insumos de predicción. El DTO público no cambia. El ranking legado de productos incluye servicios; se preserva esa semántica. El pronóstico SDCA y las estrategias siguen en .NET. El SP no ejecuta el semáforo de alertas ni sustituye otros reportes.

La ruta nueva está desactivada por defecto en desarrollo; el flujo de publicación IIS la habilita en producción después de instalar y verificar la migración. No se midieron lecturas, planes ni tiempos reales del VPS. No se agregan hints de recompilación ni índices sin planes que los justifiquen. Se reutilizan los índices cubiertos de `OptimizeDashboardIndexes`.

El flujo IIS activa `DashboardSql:ApplyMigrationOnStartup` en producción. La API aplica y verifica V1 al arrancar con su propia identidad SQL. Solo admite la migración V1 pendiente; si hay otras pendientes, falla el arranque y el despliegue restaura los archivos anteriores. La identidad del pool necesita permisos para migrar y `EXECUTE` sobre el SP. El health check verifica existencia y permiso de ejecución. La migración es aditiva; restaurar archivos IIS no revierte cambios de base.

| Bloque | Antes | V1 | Medición real |
|---|---|---|---|
| Resumen | Varias consultas EF de sumas | Sumas condicionadas y fallback de costo en SQL | Pendiente |
| Rankings | Consultas EF separadas | Agrupación compartida en `#Lineas` | Pendiente |
| Productividad | Usuarios y ventas por separado | Agrupación y asignación activa por empresa | Pendiente |
| Histórico | Top 15, existencias y movimientos; agrupa días en .NET | Top 15 reutilizado y días agrupados en SQL | Pendiente |
| Predicción | SDCA por producto/bodega | Igual, caché por empresa y huella de entradas | Pendiente |

Se conserva `Concepto LIKE '%Factura%'` por compatibilidad histórica. Reemplazarlo por `FacturaId` exige comprobar equivalencia. El día de consumo usa la zona horaria local de la API; SQL debe reconocer su identificador en `sys.time_zone_info`.

## Validación controlada

1. En una copia de la base con volumen representativo, aplique la migración `DashboardGerencialStoredProcedureV1` con el mecanismo habitual de EF. El SQL idempotente del tramo está en `docs/sql/migration-dashboard-gerencial-v1.sql`. No ejecute el script de migración sobre producción sin respaldo y revisión. El usuario de ejecución requiere permiso `EXECUTE` sobre el procedimiento.
2. En una terminal con el repositorio y acceso SQL **de solo lectura y EXECUTE**, configure `EASYMARKET_READONLY_CONNECTION` y `EASYMARKET_EMPRESA_ID` mediante su mecanismo seguro; no publique la cadena de conexión. Ejecute:

   ```powershell
   dotnet run --project tools/DashboardSqlTrace -- --execute --compare
   ```

   Alterna tres ejecuciones EF secuencial/SP sin caché; muestra milisegundos, filas lógicas, mensajes de `STATISTICS IO/TIME` y equivalencia por bloque. Código de salida 3 indica diferencias. EF secuencial no representa la latencia HTTP del flujo paralelo anterior; mida también el endpoint y CPU IIS bajo carga comparable.
3. Para obtener el BEFORE exacto **emitido por EF en esa base** y AFTER ejecutable en SSMS:

   ```powershell
   dotnet run --project tools/DashboardSqlTrace -- --execute --capture-ssms dashboard-before-after.sql
   ```

   Abra el archivo generado en la misma base donde está instalado el SP. Actúe con cuidado: contiene identificadores y parámetros del período. Active el plan real con Ctrl+M y revise *Messages* (lecturas lógicas, CPU y elapsed), operadores, estimaciones y spills. El BEFORE reproduce las consultas SQL capturadas, no el mapeo ni la predicción .NET. Compare varias pasadas con carga similar; no vacíe la caché de SQL compartida.
4. Para volver a EF, establezca `DashboardSql__Enabled=false` en el pool API y reinícielo; quite esa sobrescritura antes de un despliegue que deba habilitar SQL. `CacheSeconds` es TTL absoluto (0 desactiva; máximo 60 s), `CommandTimeoutSeconds` es el timeout. La caché incluye empresa, período, modo y zona. No guarda errores; puede haber cálculos duplicados en fallos de caché simultáneos. Los cambios recientes pueden tardar hasta el TTL en verse.

## Riesgos

Estadísticas desactualizadas o distribuciones muy distintas entre empresas pueden producir planes sensibles a parámetros. Revisar planes reales, memoria y spills de `#Lineas`/`#TopIds` antes de añadir `OPTION (RECOMPILE)`. El límite de CPU/RAM de SQL Server Express y la competencia con IIS siguen aplicando. Los resultados con empates exactos pueden variar por el orden no especificado del ranking; una diferencia debe investigarse antes de activar V1.
