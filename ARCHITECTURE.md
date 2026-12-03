# Arquitectura del Proyecto

Este proyecto usa una base de Clean Architecture con ideas de arquitectura hexagonal para permitir crecimiento por modulos.

## Capas

- `TestDeIa.Domain`: reglas del negocio, entidades, value objects y eventos de dominio.
- `TestDeIa.Application`: casos de uso, puertos de entrada, puertos de salida e interfaces.
- `TestDeIa.Infrastructure`: adaptadores externos, persistencia, repositorios, servicios externos y configuraciones.
- `TestDeIa.Api`: entrada HTTP del backend.
- `TestDeIa.Client`: frontend Blazor/Razor.
- `TestDeIa.Shared`: contratos compartidos entre API y frontend.

## Direccion de Dependencias

```text
Api -> Application, Infrastructure, Shared
Application -> Domain, Shared
Infrastructure -> Application, Domain
Client -> Shared
Domain -> nada
Shared -> nada
```

## Estructura de Modulos

Cada modulo debe agrupar su propio negocio sin depender directamente de otros modulos.

Ejemplo para un modulo `Usuarios`:

```text
TestDeIa.Domain
+-- Modules
    +-- Usuarios
        +-- Entities
        +-- ValueObjects
        +-- Events
        +-- Rules

TestDeIa.Application
+-- Modules
    +-- Usuarios
        +-- Ports
        |   +-- In
        |   +-- Out
        +-- UseCases
        +-- DTOs

TestDeIa.Infrastructure
+-- Adapters
    +-- In
    +-- Out
```

## Regla Hexagonal

La aplicacion define puertos. La infraestructura implementa adaptadores.

- Puerto de entrada: contrato que describe una accion disponible del sistema.
- Caso de uso: implementa la accion.
- Puerto de salida: contrato que necesita el caso de uso para hablar con base de datos, APIs externas u otros recursos.
- Adaptador de salida: implementacion real del puerto usando Entity Framework, HTTP, archivos, etc.

## Regla Practica

El dominio no debe saber que existe API, Blazor, Entity Framework, SQL Server, HTTP ni archivos.

Si una clase de negocio necesita algo externo, primero define un puerto en `Application` y luego implementa el adaptador en `Infrastructure`.

## Modulo Seguridad

El primer modulo implementado es `Security`.

- `Domain`: contiene la entidad `SecurityUser`.
- `Application`: contiene el caso de uso `LoginUseCase`, el puerto de entrada `ILoginUseCase` y los puertos de salida para usuarios, hashing y generacion de tokens.
- `Infrastructure`: contiene adaptadores para SQL Server con Entity Framework Core, hashing SHA256 y generacion de JWT.
- `Api`: expone `POST /api/security/login` mediante controladores MVC clasicos.
- `Client`: contiene la pantalla `/login`, cierre de sesion y almacenamiento del token en `localStorage`.

El usuario administrador inicial debe aprovisionarse mediante el proceso seguro de bootstrap
documentado en `docs/superadministrador-inicializacion.md`. No almacenar credenciales de acceso
ni ejemplos de contraseñas reales en el repositorio.

## Auditoría técnica inicial — 3 de diciembre de 2026

Este diagnóstico es una línea base estática para priorizar el trabajo. No reemplaza una medición
con datos de producción, un plan de ejecución real de SQL ni pruebas de carga. La auditoría integral
debe continuar por fases y registrar cada hallazgo con evidencia y pruebas.

### Mapa observado

- La solución está separada en `Domain`, `Application`, `Infrastructure`, `Api`, `Client`, `Shared`
  y `Tests`. Las referencias de proyectos observadas respetan la dirección principal documentada:
  `Api → Application/Infrastructure`, `Infrastructure → Application/Domain` y
  `Application → Domain/Shared`.
- `Application` define casos de uso y puertos; los adaptadores EF Core y de servicios externos viven
  en `Infrastructure`. Blazor consume contratos de `Shared` a través de clientes HTTP.
- El aislamiento multiempresa está aplicado mediante filtros globales en `TestDeIaDbContext`, con
  consultas de sistema como excepción explícita. Los repositorios revisados usan `AsNoTracking()`
  para lecturas y reciben `CancellationToken` en operaciones EF asíncronas.
- La UI tiene grupos SaaS, comercial, ventas/caja, inventario, compras, contabilidad/finanzas,
  facturación electrónica, reportería y configuración. Antes de esta entrega inventario estaba
  junto a POS/caja y comprobantes dentro de contabilidad; proveedores permanece bajo Comercial,
  aunque puede resultar más natural junto a Compras para algunos usuarios.

### Hallazgos priorizados

1. **Límites DDD parciales (riesgo medio).** Existen entidades de dominio, casos de uso y puertos,
   pero varias operaciones de negocio coordinan reglas y persistencia en servicios/adaptadores de
   infraestructura. También hay modelos de persistencia paralelos a los modelos de dominio. Antes
   de mover lógica, se deben identificar invariantes por agregado y cubrirlas con pruebas; un cambio
   masivo de nombres o carpetas no mejoraría por sí solo la arquitectura.
2. **Lecturas sin límite (riesgo alto con crecimiento).** `EfClienteRepository.GetAllAsync` y
   `EfInventarioRepository.GetProductosAsync` pueden devolver colecciones completas. La consulta de
   clientes carga además relaciones de persona/empleado/proveedor/usuario; la de productos incluye
   existencias de bodega. Mantenerlas para catálogos pequeños o migrar consumidores a endpoints
   paginados y proyecciones compactas antes de que el volumen crezca.
3. **Sobrelectura en inventario (riesgo medio).** Incluso el listado paginado de productos incluye
   `ProductosBodega`; conviene proyectar solo las existencias requeridas por la bodega seleccionada
   y medir la diferencia con datos representativos.
4. **Concurrencia y colas (riesgo medio-alto).** Las transacciones serializables y bloqueos por
   empresa protegen operaciones críticas, pero pueden reducir concurrencia bajo carga. La cola de
   facturación usa un canal en memoria y un barrido periódico de pendientes como recuperación; la
   entrega durable debería migrar a outbox persistente con reintentos e idempotencia verificables.
5. **Índices y rendimiento no certificados aún.** Esta revisión no ejecutó el sistema contra una
   base representativa ni inspeccionó planes reales. Se requiere contrastar índices compuestos
   (EmpresaId, estado, fecha/secuencial) con filtros, ordenamientos y cardinalidades de producción;
   no agregar índices a ciegas porque encarecen escrituras.
6. **Navegación con un grupo aún discutible (riesgo bajo).** Se separaron Inventario/Bodegas de
   Ventas/Caja y comprobantes de Contabilidad. Proveedores sigue en Comercial: moverlo requiere
   revisar cómo combinar permisos de proveedores y compras sin ocultar enlaces a roles válidos.

### Plan de refactorización por fases

1. **Navegación segura:** agrupar enlaces por flujo de trabajo, conservar cada ruta y `AuthorizeView`
   exactamente, y validar acceso visual por rol/política.
2. **Lecturas de alto uso:** eliminar usos operativos de `GetAll`, añadir paginación estable,
   proyectar DTOs mínimos y filtrar existencias por bodega. Agregar pruebas de tenant y mediciones
   antes/después.
3. **Integridad bajo carga:** probar carreras de POS, cuotas, secuenciales, inventario y conversión;
   instrumentar duración/espera de transacciones. Diseñar outbox durable sin perder los pendientes
   actuales.
4. **DDD/Hexagonal:** mover invariantes al dominio/casos de uso en cambios pequeños, reducir
   dependencias entre módulos y dejar EF/API/servicios externos detrás de puertos.
5. **Cierre de seguridad y rendimiento:** pruebas multiempresa, límites de paginación, carga
   representativa, análisis de planes/índices y build de solución con cero advertencias.

### Cambios de esta iteración

La primera entrega separa Inventario/Bodegas, Ventas/Caja y Facturación electrónica sin cambiar
rutas ni retirar políticas `AuthorizeView`; conserva la paleta, datos y comportamiento de
facturación. Las optimizaciones de persistencia que necesitan medir consultas reales quedan
programadas en las fases anteriores y no se aplican a ciegas.
