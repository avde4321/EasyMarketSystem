# Cómo se arma el dashboard gerencial

La pantalla de inicio elige el componente según el rol. Este documento se refiere a AdministradorSistema / Administrador y al componente DashboardGerencial; Gerente / AdministradorEmpresa usa DashboardOperativo y otros perfiles tienen vistas distintas.

## Flujo

| Origen | Responsabilidad |
|---|---|
| Home.razor | Selección por rol |
| DashboardGerencial.razor.cs | Solicita resumen e insights en paralelo |
| GET /api/dashboard/resumen | Indicadores financieros del mes |
| GET /api/dashboard/insights | Rankings, comparación interanual, productividad y predicción |
| GET /api/alertas/resumen | Semáforo preventivo; evalúa y persiste alertas antes de contar |
| DashboardUseCase | Orquesta consultas y construye estrategias y variaciones |
| EfDashboardAnalyticsRepository | Consultas EF filtradas por empresa |
| InventarioPredictivoService | Calcula predicción en .NET a partir del historial |

El script [dashboard-gerencial-consulta.sql](sql/dashboard-gerencial-consulta.sql) reconstruye los principales resultados financieros y los insumos de análisis, con un EmpresaId explícito. No es el SQL literal de EF; no reproduce la predicción, estrategias, evaluación ni escritura de alertas. El semáforo del script solo lee el estado persistido. El ranking de productos del código no filtra por ControlaStock. El período se basa en la hora local del proceso API; ajuste el offset del script si difiere.

## Obtener el SQL literal generado por EF

La herramienta DashboardSqlTrace ejecuta secuencialmente las consultas de analítica del repositorio real e imprime los comandos SQL, sin imprimir resultados. La ruta de predicción depende de si existen productos y movimientos. No ejecuta el semáforo ni reproduce el paralelismo HTTP. Requiere una conexión SQL **de solo lectura**, preferiblemente a una copia de pruebas. Puede generar carga: no ejecutarla sin autorización sobre producción.

Configure las variables de entorno de forma segura en la sesión local, sin compartir ni guardar credenciales en Git:

- EASYMARKET_READONLY_CONNECTION: cadena de conexión de una cuenta SQL con permisos SELECT únicamente.
- EASYMARKET_EMPRESA_ID: GUID de una empresa autorizada.

Luego:

    dotnet run --project tools/DashboardSqlTrace/DashboardSqlTrace.csproj -- --execute

Por defecto muestra tipos de parámetros, no valores. La opción --include-parameters imprime valores y puede revelar identificadores; úsela solo en un entorno seguro. La hora se toma del equipo que ejecuta la herramienta; use la misma zona horaria de la API para comparar períodos. No se ha ejecutado contra un servidor SQL real como parte de la generación de este documento.
