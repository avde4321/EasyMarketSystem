# Pruebas SQL Server aisladas

## Requisitos y protección contra bases no aisladas

- Usar una instancia local o de CI y una base **exclusiva de pruebas**, por ejemplo `EasyMarket_Integration_Test`.
- No reutilizar cadenas de conexión de producción ni bases compartidas. Las pruebas insertan y eliminan datos sintéticos.
- Las pruebas SQL con `[SqlQuotaFact]` solo se habilitan cuando `EASYMARKET_TEST_SQL` contiene una cadena SQL Server válida y el nombre del catálogo incluye `Test`, `QA` o `Integration`. Si no se cumple, xUnit las omite.
- Las fixtures generan identificadores de empresa/datos únicos por ejecución y limpian dentro de su ámbito; no llaman `EnsureDeleted` ni eliminan la base.
- Mantener la cadena únicamente en variables de entorno locales o secretos protegidos de CI; no añadirla a `appsettings*.json`, `.env`, scripts versionados ni logs.

## Preparar una base local (PowerShell)

Ejemplo con autenticación integrada de Windows; crea la base solo si no existe:

```powershell
sqlcmd -S localhost -E -b -Q "IF DB_ID(N'EasyMarket_Integration_Test') IS NULL CREATE DATABASE [EasyMarket_Integration_Test];"
$env:EASYMARKET_TEST_SQL = 'Server=localhost;Database=EasyMarket_Integration_Test;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;'
$env:ConnectionStrings__DefaultConnection = $env:EASYMARKET_TEST_SQL
dotnet ef database update --project TestDeIa.Infrastructure\TestDeIa.Infrastructure.csproj --startup-project TestDeIa.Api\TestDeIa.Api.csproj --context TestDeIaDbContext
```

La variable de EF se usa solo para aplicar migraciones a esa base local aislada. Para CI, inyectar `EASYMARKET_TEST_SQL` desde el almacén de secretos del proveedor y crear/limpiar una base exclusiva por job. No imprimir la cadena en logs.

## Ejecutar los flujos SQL prioritarios

Con `EASYMARKET_TEST_SQL` configurada en la misma sesión:

```powershell
dotnet test TestDeIa.Tests\TestDeIa.Tests.csproj --no-restore --filter "FullyQualifiedName~TestDeIa.Tests.Saas.SaasQuotaSqlConcurrencyTests|FullyQualifiedName~TestDeIa.Tests.Saas.SaasPlatformSqlTests|FullyQualifiedName~TestDeIa.Tests.Saas.SaasBillingTests|FullyQualifiedName~TestDeIa.Tests.Saas.PublicTenantRegistrationTests|FullyQualifiedName~TestDeIa.Tests.Proformas.ProformaIntegrityTests" --logger "console;verbosity=minimal"
```

Repetición de solo concurrencia:

```powershell
dotnet test TestDeIa.Tests\TestDeIa.Tests.csproj --no-build --no-restore --filter "FullyQualifiedName~TestDeIa.Tests.Saas.SaasQuotaSqlConcurrencyTests" --logger "console;verbosity=detailed"
```

Los casos cubren reservas de cuota, numeración, inventario/Kardex, límites de usuarios/sucursales, onboarding, pagos SaaS y conversión simultánea de una proforma. Los tiempos de contención se emiten en la salida detallada de las pruebas que instrumentan esas métricas.

## Casos externos

`SriStoredCertificateDiagnosticTests` requiere además `EASYMARKET_SRI_DIAGNOSTIC_FACTURA_ID` y un comprobante/certificado de diagnóstico disponible en la base. No se ejecuta por defecto. Su propósito es diagnóstico de lectura y no sustituye pruebas contra el endpoint oficial del SRI. SMTP/Gmail tampoco forma parte de esta suite SQL.

## Resultado de la ejecución local de referencia

Ejecutado contra `localhost` y la base nueva `EasyMarket_Integration_Test`, con migraciones aplicadas:

- Grupo SQL SaaS, concurrencia y proformas: **53 aprobadas, 0 fallidas, 0 omitidas**.
- La primera pasada encontró dos incidencias: una aserción que esperaba varias filas para un contador que por diseño es único por serie, y agotamiento de tres intentos ante diez escrituras simultáneas de inventario. La aserción se corrigió y el reintento de concurrencia usa hasta ocho intentos con backoff exponencial y jitter.
- Repetir la ejecución después de cambios o migraciones. El reporte de referencia no reemplaza una nueva ejecución en CI ni una prueba de estrés de producción.

## Ejecución de certificación local (2026-12-09)

Se usó exclusivamente la base local `EasyMarket_Integration_Test` en `localhost`, con autenticación integrada de Windows. La cadena se definió temporalmente en la sesión de PowerShell y no se guardó en el repositorio.

La base estaba migrada hasta `20261202041957_WhatsAppTenantConfiguration`. `dotnet ef database update` aplicó las migraciones faltantes hasta `20261209120406_AddOfflineOperationIdempotency`. Se confirmó en SQL Server que `Facturas.OfflineOperacionId` existe y que `IX_Facturas_EmpresaId_OfflineOperacionId` es único y filtrado para operaciones no nulas.

Resultados observados:

- `dotnet build TestDeIa.sln --no-restore`: 0 errores, 0 advertencias.
- Grupo de pruebas SQL SaaS, concurrencia, onboarding y proformas: 53 aprobadas, 0 fallidas, 0 omitidas (12 s de duración reportada por VSTest).
- Suite completa con SQL configurado: 254 aprobadas, 0 fallidas, 1 omitida. La omitida es el diagnóstico que necesita `EASYMARKET_SRI_DIAGNOSTIC_FACTURA_ID` y un certificado `.p12` real disponible en la base.
- La prueba de medición de inventario con SQLite en memoria generó 180 productos y 540 relaciones de stock: consulta sin límite 274,89 ms frente a proyección paginada 56,46 ms; materializó 180 productos/540 relaciones frente a 12 DTOs/0 relaciones. Es una comparación de fixture local, no un plan SQL Server ni un benchmark representativo de producción.

La ejecución confirma migraciones y consistencia funcional en la base local aislada; no certifica rendimiento de producción, conectividad real con el SRI ni entrega real de correo/WhatsApp.
