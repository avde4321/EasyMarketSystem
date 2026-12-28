# Control adaptativo del dashboard

El regulador es único por proceso de API. Controla operaciones de analítica del dashboard y evaluación del semáforo; no limita ventas, escrituras generales ni consultas de otros módulos. Cada operación conserva su ámbito y su contexto EF independiente cuando corresponde. No modifica el pool SQL.

Muestrea CPU y memoria de la máquina visible para el proceso cada 2 segundos como mínimo, bajo demanda. Reduce un permiso con CPU >= 80% o memoria >= 85%. Recupera uno tras tres muestras saludables (CPU < 60%, memoria < 75%) con cola pendiente. Sin métricas suficientes no aumenta. La CPU virtual no revela necesariamente contención del hipervisor. En Linux se leen /proc; en contenedores esas cifras pueden reflejar el host.

La concurrencia inicial es como máximo 2 y está limitada por los procesadores visibles. El techo es el menor entre MaxConcurrency, dos veces los procesadores visibles y 16. MaxPerEmpresa limita las operaciones simultáneas de una misma empresa. La cola es acotada; se atienden solicitudes elegibles en orden. Al llenarse o superar MaxWaitSeconds se devuelve HTTP 503 con Retry-After. Las solicitudes canceladas liberan su turno.

Configuración: sección `DashboardQueryGovernor` de appsettings o variables de entorno equivalentes. Valores iniciales: MaxConcurrency=8, MaxPerEmpresa=2, MaxQueue=64, SampleSeconds=2, MaxWaitSeconds=15, SlowQueryMs=1000. Ajustar según mediciones, no subir límites automáticamente ante lentitud SQL.

## Medición en el VPS

En PowerShell del servidor ejecutar `& .\scripts\Measure-DashboardVps.ps1 -Samples 60` mientras se abre el dashboard desde el navegador. Es una lectura de contadores Windows, no cambia configuración. Comparar CPU, memoria disponible y actividad de disco con F12 → Network (dashboard/resumen, insights y alertas/resumen). Los tiempos incluyen red y no equivalen a tiempo SQL.

La API emite histogramas `dashboard.query.wait` y `dashboard.query.duration`, y contador `dashboard.query.rejected` en el meter `EasyMarket.DashboardQueries`. Con herramientas .NET instaladas y permisos de diagnóstico, usar `dotnet-counters monitor --process-id <PID_API> --counters EasyMarket.DashboardQueries`. Los logs de nivel Information incluyen operaciones lentas y cambios de límite; Debug incluye muestras de recursos. En IIS identificar el PID del proceso de API correcto. No exponer estos diagnósticos públicamente.

El control es por proceso: varios workers/instancias no comparten la cola. La medición no sustituye los planes de ejecución, esperas y métricas de SQL Server ni acredita capacidad en producción.
