# Primera publicación de EasyMarket Systems en VPS

Plantilla para el VPS-2 de 8 GB. Está pensada para una demo pública de bajo tráfico, con Blazor WebAssembly y la API bajo el mismo dominio HTTPS, Nginx como proxy inverso y SQL Server Express local. No equivale a una certificación de producción.

## Antes de publicar

- La rama `main` está actualmente en el mismo commit que `PruebasTST` (`c6db61a`).
- El código todavía apunta a .NET 9. Su soporte terminó el 10 de noviembre de 2026; antes de exponerlo a Internet, migrar y probar toda la solución con .NET 10 LTS.
- Usar datos ficticios durante el demo. No habilitar emisión SRI de producción ni credenciales reales de clientes hasta completar la validación correspondiente.
- El VPS debe ser x86-64 y usar una distribución soportada por SQL Server; Microsoft lista Ubuntu, RHEL y SUSE. Elegir una versión de Ubuntu expresamente compatible con la versión de SQL Server seleccionada.

## Topología propuesta

```text
Navegador --HTTPS--> Nginx :443
                         |-- contenido estático Blazor
                         `-- /api/* y /health --> API 127.0.0.1:5002
                                                   |
                                                   `-- SQL Server Express local
```

Configurar el DNS del dominio de demo al VPS. Abrir únicamente SSH restringido, HTTP y HTTPS; no publicar SQL Server (1433) ni el puerto 5002. Nginx termina TLS y `Program.cs` confía en `X-Forwarded-*` solo cuando viene de loopback.

## Variables requeridas

1. Copiar `api.env.example` a `/etc/easymarket/api.env`; reemplazar todos los valores `CAMBIAR_` y `GENERAR_`. Ese archivo real no debe entrar al repositorio. En Linux asignarle `root:root` y modo `600`.
2. Para la instancia SQL local, crear una base dedicada y un usuario SQL exclusivo. Mantener el puerto 1433 limitado a loopback; usar una contraseña aleatoria sin punto y coma para que la cadena de conexión no requiera escapado adicional.
3. Generar secretos en el servidor, no en Git:

   ```bash
   openssl rand -base64 48   # Security__Jwt__SigningKeys__0__Secret
   openssl rand -base64 32   # DocumentoStorage__EncryptionKeyBase64 (32 bytes antes de Base64)
   openssl rand -base64 24   # contraseñas iniciales robustas, sin espacios
   ```

   La clave JWT debe ser distinta a la clave AES. No usar valores del ejemplo.
4. Crear `/var/lib/easymarket/dataprotection` y `/var/lib/easymarket/storage`, propiedad del usuario del servicio API y con permisos mínimos. Ambos directorios deben persistir entre despliegues y estar incluidos en respaldos protegidos. Perder las claves de Data Protection impediría descifrar credenciales SMTP/WhatsApp ya guardadas.
5. En una base nueva, configurar las credenciales `AdminSettings__*` y `Saas__SuperAdminBootstrap__*` antes del primer arranque. Son dos identidades distintas. El bootstrap del SuperAdmin es idempotente; al terminar la instalación, se puede cambiar `Saas__SuperAdminBootstrap__Enabled` a `false` y retirar sus variables sensibles.
6. Poner el dominio real en `Cors__AllowedOrigins__0`, `Security__Jwt__Issuer` y las URL públicas. Si se activa WhatsApp/portal, `Integraciones__WhatsApp__PublicDocumentBaseUrl` debe apuntar al origen HTTPS público desde el que la API entrega los documentos.

## Publicación

Desde la raíz del repositorio, una vez migrada y compilada la solución con .NET 10:

```powershell
dotnet publish TestDeIa.Api/TestDeIa.Api.csproj -c Release -o ./publish/api
dotnet publish TestDeIa.Client/TestDeIa.Client.csproj -c Release -o ./publish/client
```

Copiar el contenido de `publish/client/wwwroot` al directorio `/var/www/easymarket` de Nginx y `publish/api` a `/opt/easymarket/api/current`. Los ejemplos `nginx.conf.example` y `easymarket-api.service.example` deben copiarse y adaptarse: reemplazar el dominio/rutas del certificado, traducir el servicio a `/etc/systemd/system/easymarket-api.service` y ejecutar `systemctl daemon-reload`. Ejecutar la API con systemd usando `EnvironmentFile=/etc/easymarket/api.env`; enlazar Nginx a `http://127.0.0.1:5002` y aplicar un certificado HTTPS de Let's Encrypt. El cliente usa automáticamente su propio origen cuando `Api:BaseUrl` está vacío; la API y el cliente deben estar publicados bajo el mismo origen para esta topología.

La API aplica migraciones e inicializa datos al arrancar. Si no puede completar la inicialización, ahora falla el arranque en lugar de aceptar tráfico con un esquema posiblemente incompleto. Antes de actualizar una base con información, tomar y verificar un respaldo restaurable.

## Comprobaciones posteriores

- `https://<dominio>/health` informa estado saludable de SQL Server.
- El inicio de sesión funciona y el rol/empresa esperados aparecen; revisar que el selector de empresa y los datos iniciales carguen.
- Las rutas del cliente y `/api/*` conservan HTTPS y no apuntan a `localhost`.
- Revisar logs de systemd sin exponer secretos; confirmar migraciones y bootstrap solo con identificadores/estado.
- Revisar expiración/restauración de respaldos de base, documentos y claves de Data Protection.
- Probar correo/WhatsApp únicamente con cuentas de demostración y el SRI en ambiente de pruebas.

El límite de SQL Server Express es 10 GB por base de datos; vigilar crecimiento de comprobantes, logs y archivos. Los archivos grandes se guardan en el directorio persistente, no dentro de SQL.
