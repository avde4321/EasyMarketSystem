# Despliegue automático en IIS desde GitHub

El workflow `.github/workflows/deploy-iis.yml` compila y prueba la solución en un runner hospedado por GitHub. Si todo pasa en un `push` a `main`, transfiere ese mismo artefacto a un runner autoalojado en el VPS Windows y lo publica en dos sitios IIS: el cliente Blazor y la API.

El despliegue **no** guarda credenciales del servidor ni secretos de EasyMarket en GitHub. La API lee su configuración sensible de variables de entorno locales del VPS. El proceso conserva la versión anterior y revierte los archivos si las comprobaciones HTTPS de API y cliente fallan.

## 1. Preparar Windows e IIS en el VPS

Cuando InterServer termine el aprovisionamiento:

1. Conéctate por Escritorio remoto y aplica Windows Update.
2. Instala IIS, WebSocket Protocol, el módulo **IIS URL Rewrite** y el **ASP.NET Core Hosting Bundle de .NET 10**. La solución y el workflow apuntan a .NET 10 LTS.
3. El despliegue de este VPS usa estos sitios y pools dedicados (se conserva el nombre existente `Cleinte`):
   - `EasyMarketCleinte` / sitio `EasyMarketCleinte`, ruta `C:\inetpub\EasyMarket\cliente`.
   - `EasyMarketApiPool` / sitio `EasyMarketApi`, ruta `C:\inetpub\EasyMarket\api`.
   - Ambos pools deben usar **No Managed Code**. El API requiere ASP.NET Core Hosting Bundle instalado.
4. Configura HTTPS en IIS con certificados válidos. El sitio cliente puede usar `demo.midominio.com`; el API, `api.demo.midominio.com`. Configura DNS para ambos nombres hacia la IP del VPS.
5. Crea las carpetas anteriores y concede a la identidad del pool API acceso de escritura solo a los directorios persistentes que la aplicación necesite (Data Protection, documentos, logs y respaldos). No des permisos amplios al sitio completo.
6. Configura las variables de entorno de la API en Windows/IIS antes del primer inicio: conexión SQL local, JWT fuerte, `Cors__AllowedOrigins__0` con el origen HTTPS del cliente, `DataProtection__KeysPath` persistente, credenciales iniciales requeridas y demás opciones que falle al arrancar por estar ausentes. Mantén los secretos fuera del repositorio. Reinicia el pool API después de cambiar variables.
7. Instala SQL Server Express y crea la base de datos en el VPS. No expongas el puerto 1433 a Internet; la API debe conectarse por loopback. Configura y prueba backups antes de cargar datos importantes.

## 2. Instalar el runner de GitHub Actions en el VPS

En GitHub abre el repositorio `EasyMarketSystem` → **Settings → Actions → Runners → New self-hosted runner** y selecciona Windows x64. Sigue las instrucciones que GitHub muestra para descargar, registrar y dejar el runner como servicio de Windows. Al registrarlo, añade la etiqueta adicional `easymarket-iis` junto a `self-hosted`, `Windows` y `X64`.

El runner debe pertenecer únicamente a este repositorio. Para el servicio existente de este VPS, ejecuta una sola vez desde PowerShell como administrador, fuera de un despliegue:

```powershell
Get-Service -Name 'actions.runner*' | Select-Object Name, Status
& 'C:\EasyMarketSetup\Grant-RunnerDeployAccess.ps1'
```

Copia antes `deploy/iis/Grant-RunnerDeployAccess.ps1` desde el repositorio a `C:\EasyMarketSetup` del VPS. El script habilita el SID del servicio indicado, concede modificación sobre `C:\inetpub\EasyMarket` y reinicia el servicio. Si el nombre difiere, usa `-ServiceName 'nombre-exacto'`. No concede permisos administrativos al runner. Verifica que el servicio vuelva a Running. El acceso permite reemplazar el código de ambas aplicaciones; protege `main` y el workflow.

No habilites el runner para ejecutar workflows de pull requests de forks. Protege la rama `main` y restringe quién puede aprobar y fusionar cambios: un workflow que despliega código no confiable en el servidor sería un riesgo crítico.

## 3. Definir variables en GitHub

Antes de publicar, `Test-IisReadiness.ps1` permite revisar sin cambios el VPS desde PowerShell como administrador. Ejecútalo desde una copia confiable del repositorio: `& .\deploy\iis\Test-IisReadiness.ps1`. No verifica credenciales, certificados ni conectividad SQL; estos requieren validaciones adicionales. Si los nombres de sitios o pools difieren, alinea su configuración con el despliegue antes de continuar.

En **Settings → Secrets and variables → Actions → Variables**, crea estas variables de repositorio (son direcciones públicas, no secretos):

| Variable | Ejemplo |
| --- | --- |
| `EASYMARKET_API_BASE_URL` | `https://api.demo.midominio.com/` |
| `EASYMARKET_API_HEALTH_URL` | `https://api.demo.midominio.com/health` |
| `EASYMARKET_CLIENT_HEALTH_URL` | `https://demo.midominio.com/` |

La URL base de API debe ser un origen HTTPS sin ruta distinta de `/`. El origen del cliente debe estar permitido en CORS en la configuración local del VPS. No configures contraseñas, JWT, cadenas SQL, certificados `.p12` ni tokens como variables públicas de GitHub. El workflow no los necesita.

## 4. Funcionamiento

- Un `push` a `main` inicia restore, compilación Release y pruebas. Si cualquiera falla, no se publica.
- Si compilación y pruebas terminan bien, GitHub almacena temporalmente un artefacto por cinco días y el runner del VPS lo descarga.
- El script respalda ambos directorios, pone la API en mantenimiento con `app_offline.htm`, sincroniza los archivos y comprueba API y cliente por HTTPS. No requiere administrar pools IIS.
- Si falla el cambio o una comprobación, intenta restaurar ambos directorios anteriores. Si falla la restauración, revisa el respaldo y el estado de mantenimiento manualmente.
- También se puede iniciar desde **Actions → Build and deploy EasyMarket to IIS → Run workflow**, siempre en `main`.

El primer despliegue requiere crear manualmente los dos sitios IIS, pools, certificados, DNS, configuración segura de API/SQL y carpetas persistentes. El pipeline no instala Windows, IIS ni configura secretos de producción. Tampoco certifica SRI, correo, WhatsApp o seguridad de producción.

## Notas importantes

- En despliegues sucesivos el script conserva `.deploy-backup-<id>` para recuperación manual. Elimina respaldos antiguos solo después de confirmar que no se necesitan.
- Revisa el límite de almacenamiento de SQL Server Express y configura copias externas de base, documentos y claves de Data Protection.
- No habilites procesamiento SRI de producción ni uses datos/credenciales reales en el demo hasta completar una revisión de seguridad y operación.
