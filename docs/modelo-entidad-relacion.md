# Modelo entidad–relación de EasyMarket Systems

Generado desde el modelo EF Core del proveedor SQL Server. No se conecta a la base ni lee datos. Describe el modelo de la aplicación, no certifica que el servidor tenga todas las migraciones aplicadas.

**100 entidades mapeadas**, **100 tablas**, **135 relaciones FK**, **246 índices**.

## Guía de lectura

PK = clave primaria; FK = clave foránea; UQ = índice único. En los diagramas, la entidad izquierda es la principal y la derecha la dependiente. Una FK opcional permite cero o un principal; una FK única limita la dependiente a una. Las relaciones corresponden al modelo EF, no a referencias de negocio sin FK declarada.

El agrupamiento es orientativo por nombre de tabla. Una referencia a otra sección aparece también en el diagrama. Los filtros EF pueden depender de relaciones y del contexto; su presencia no reemplaza una auditoría de aislamiento.

### Por dónde empezar

- EmpresasEmisoras representa la empresa operativa. SecurityUserEmpresas vincula usuarios con empresas; SecurityUserRoles y SecurityRolPermisos enlazan usuarios, roles y permisos.
- Facturas y FacturaDetalles representan la venta y sus líneas; Compras y CompraDetalles hacen lo propio para compras. KardexMovimientos registra movimientos de inventario.
- AsientosContables y AsientosDetalle organizan los asientos; CuentasContables es el catálogo contable. SaasSuscripciones pertenece al ámbito de suscripciones.
- EmpresaId identifica el ámbito de empresa en muchas tablas, pero no toda columna terminada en Id es una FK. Consulte las relaciones declaradas de cada tabla.

| Módulo | Entidades |
|---|---:|
| 01 · Seguridad e integraciones | 14 |
| 02 · SaaS y suscripciones | 5 |
| 03 · Contactos y geografía | 9 |
| 04 · Empresa y configuración | 13 |
| 05 · Inventario | 8 |
| 06 · Ventas, caja y emisión | 16 |
| 07 · Compras y XML recibidos | 8 |
| 08 · Contabilidad y activos | 9 |
| 09 · Tesorería y cobranza | 6 |
| 10 · Precios | 4 |
| 11 · Retenciones | 2 |
| 12 · Catálogos | 2 |
| 13 · Catálogos y estados SRI | 3 |
| 14 · Documentos | 1 |

## 01 · Seguridad e integraciones

~~~mermaid
erDiagram
    T2["ApiKeys"]
    T5["AuditoriaForense"]
    T24["ContextualPins"]
    T38["EmpresaSupervisorPins"]
    T81["SecurityAuditLogs"]
    T82["SecurityPermisos"]
    T83["SecurityRolPermisos"]
    T84["SecurityRoles"]
    T85["SecurityUserEmpresas"]
    T86["SecurityUserPuntosEmision"]
    T87["SecurityUserRoles"]
    T88["SecurityUsers"]
    T97["WebhookDeliveries"]
    T98["WebhookSubscriptions"]
    T40["EmpresasEmisoras"]
    T36["EmpresaPuntosEmision"]
    T64["Personas"]
    T40 ||--o{ T2 : "EmpresaId"
    T40 ||--o{ T5 : "EmpresaId"
    T88 ||--o{ T5 : "UsuarioAutorizadorId"
    T88 ||--o{ T5 : "UsuarioEjecutorId"
    T40 ||--o{ T24 : "EmpresaId"
    T88 ||--o{ T24 : "RecipientId"
    T88 ||--o{ T24 : "SupervisorId"
    T40 ||--o{ T38 : "EmpresaId"
    T88 ||--o{ T38 : "UsuarioSupervisorId"
    T82 ||--o{ T83 : "PermisoId"
    T84 ||--o{ T83 : "RoleId"
    T40 |o--o{ T84 : "EmpresaId"
    T40 ||--o{ T85 : "EmpresaId"
    T88 ||--o{ T85 : "SecurityUserId"
    T36 ||--o{ T86 : "EmpresaPuntoEmisionId"
    T88 ||--o{ T86 : "SecurityUserId"
    T84 ||--o{ T87 : "RoleId"
    T88 ||--o{ T87 : "UserId"
    T64 ||--o| T88 : "PersonaId"
    T40 ||--o{ T97 : "EmpresaId"
    T98 ||--o{ T97 : "SubscriptionId"
    T40 ||--o{ T98 : "EmpresaId"
~~~

### ApiKeys

Entidad: `ApiKeyEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| ExpiraAt | datetimeoffset | sí |  |
| HashLlave | nvarchar(64) | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(100) | no |  |
| PrefijoVisible | nvarchar(24) | no |  |
| RevocadaAt | datetimeoffset | sí |  |
| ScopesJson | nvarchar(500) | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, PrefijoVisible`).
- UQ (`HashLlave`).

### AuditoriaForense

Entidad: `AuditoriaForenseEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Accion | nvarchar(80) | no |  |
| CorrelationId | varchar(64) | no |  |
| DireccionIp | varchar(64) | sí |  |
| EmpresaId | uniqueidentifier | no | FK |
| Entidad | nvarchar(120) | no |  |
| EntidadId | uniqueidentifier | sí |  |
| FechaUtc | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| UsuarioAutorizadorId | uniqueidentifier | no | FK |
| UsuarioEjecutorId | uniqueidentifier | no | FK |
| ValoresAntesJson | nvarchar(max) | sí |  |
| ValoresDespuesJson | nvarchar(max) | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `UsuarioAutorizadorId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Restrict.
- `UsuarioEjecutorId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, Accion, FechaUtc`).
- (`EmpresaId, FechaUtc`).
- (`UsuarioAutorizadorId`).
- (`UsuarioEjecutorId`).

### ContextualPins

Entidad: `ContextualPinEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| ExpiresAt | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| PinHash | nvarchar(512) | no |  |
| Purpose | nvarchar(64) | no |  |
| RecipientId | uniqueidentifier | no | FK |
| State | int | no |  |
| SupervisorId | uniqueidentifier | no | FK |
| UsedAt | datetimeoffset | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `RecipientId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Restrict.
- `SupervisorId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, RecipientId, Purpose, State`).
- (`RecipientId`).
- (`SupervisorId`).

### EmpresaSupervisorPins

Entidad: `EmpresaSupervisorPinEntity`. PK: `EmpresaId, UsuarioSupervisorId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ActualizadoAt | datetimeoffset | no |  |
| CreadoAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | PK, FK |
| PinHash | nvarchar(512) | no |  |
| UsuarioSupervisorId | uniqueidentifier | no | PK, FK |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `UsuarioSupervisorId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, UsuarioSupervisorId`).
- (`UsuarioSupervisorId`).

### SecurityAuditLogs

Entidad: `SecurityAuditLogEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Detalles | nvarchar(500) | sí |  |
| DireccionIP | nvarchar(80) | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| FechaEvento | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| TipoEvento | nvarchar(40) | no |  |
| UsuarioId | uniqueidentifier | no |  |

Índices:
- (`EmpresaId, FechaEvento`).
- (`UsuarioId, FechaEvento`).

### SecurityPermisos

Entidad: `SecurityPermisoEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Descripcion | nvarchar(240) | no |  |
| Id | nvarchar(120) | no | PK |
| Modulo | nvarchar(80) | no |  |
| NombrePermiso | nvarchar(120) | no |  |

Índices:
- UQ (`NombrePermiso`).

### SecurityRolPermisos

Entidad: `SecurityRolPermisoEntity`. PK: `RoleId, PermisoId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| PermisoId | nvarchar(120) | no | PK, FK |
| RoleId | uniqueidentifier | no | PK, FK |

Relaciones salientes (FK → principal):
- `PermisoId` → `SecurityPermisos(Id)`; N:1, obligatoria, borrado: Cascade.
- `RoleId` → `SecurityRoles(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`PermisoId`).

### SecurityRoles

Entidad: `SecurityRoleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| EmpresaId | uniqueidentifier | sí | FK |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Name | nvarchar(80) | no |  |
| NormalizedName | nvarchar(80) | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- UQ (`EmpresaId, NormalizedName`).
- UQ (`NormalizedName`).

### SecurityUserEmpresas

Entidad: `SecurityUserEmpresaEntity`. PK: `SecurityUserId, EmpresaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | PK, FK |
| IsActive | bit | no |  |
| IsDefault | bit | no |  |
| SecurityUserId | uniqueidentifier | no | PK, FK |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Cascade.
- `SecurityUserId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`EmpresaId`).

### SecurityUserPuntosEmision

Entidad: `SecurityUserPuntoEmisionEntity`. PK: `SecurityUserId, EmpresaPuntoEmisionId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EmpresaPuntoEmisionId | uniqueidentifier | no | PK, FK |
| SecurityUserId | uniqueidentifier | no | PK, FK |

Relaciones salientes (FK → principal):
- `EmpresaPuntoEmisionId` → `EmpresaPuntosEmision(Id)`; N:1, obligatoria, borrado: Cascade.
- `SecurityUserId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`EmpresaId, EmpresaPuntoEmisionId`).
- (`EmpresaId, SecurityUserId`).
- (`EmpresaPuntoEmisionId`).

### SecurityUserRoles

Entidad: `SecurityUserRoleEntity`. PK: `UserId, RoleId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| RoleId | uniqueidentifier | no | PK, FK |
| UserId | uniqueidentifier | no | PK, FK |

Relaciones salientes (FK → principal):
- `RoleId` → `SecurityRoles(Id)`; N:1, obligatoria, borrado: Cascade.
- `UserId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`RoleId`).

### SecurityUsers

Entidad: `SecurityUserEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BloqueadoHasta | datetimeoffset | sí |  |
| BloqueadoManualmente | bit | no |  |
| CreatedAt | datetimeoffset | no |  |
| DisplayName | nvarchar(150) | no |  |
| Email | nvarchar(180) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| IntentosFallidos | int | no |  |
| IsActive | bit | no |  |
| NormalizedEmail | nvarchar(180) | no |  |
| NormalizedUserName | nvarchar(180) | no |  |
| PasswordHash | nvarchar(512) | no |  |
| PersonaId | uniqueidentifier | no | FK |
| TokensInvalidosDesde | datetimeoffset | sí |  |
| UltimoAcceso | datetimeoffset | sí |  |
| UserName | nvarchar(180) | no |  |

Relaciones salientes (FK → principal):
- `PersonaId` → `Personas(Id)`; 1:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, NormalizedEmail`).
- UQ (`EmpresaId, NormalizedUserName`).
- UQ (`EmpresaId, PersonaId`).
- UQ (`NormalizedEmail`).
- UQ (`NormalizedUserName`).
- UQ (`PersonaId`).

### WebhookDeliveries

Entidad: `WebhookDeliveryEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| EntregadoAt | datetimeoffset | sí |  |
| Estado | nvarchar(20) | no |  |
| EventId | uniqueidentifier | no |  |
| Evento | nvarchar(80) | no |  |
| Id | uniqueidentifier | no | PK |
| Intentos | int | no |  |
| PayloadJson | nvarchar(max) | no |  |
| ProximoIntentoAt | datetimeoffset | no |  |
| RespuestaHttp | int | sí |  |
| RespuestaResumen | nvarchar(1000) | sí |  |
| SubscriptionId | uniqueidentifier | no | FK |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `SubscriptionId` → `WebhookSubscriptions(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, SubscriptionId, EventId`).
- (`Estado, ProximoIntentoAt`).
- (`SubscriptionId`).

### WebhookSubscriptions

Entidad: `WebhookSubscriptionEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| EventosJson | nvarchar(500) | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(100) | no |  |
| SecretoProtegido | nvarchar(4000) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UrlDestino | nvarchar(2048) | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, IsActive`).


## 02 · SaaS y suscripciones

~~~mermaid
erDiagram
    T74["SaasFacturaCupos"]
    T75["SaasInicializaciones"]
    T76["SaasPagoRegistros"]
    T77["SaasPlanes"]
    T78["SaasSuscripciones"]
    T40["EmpresasEmisoras"]
    T40 ||--o{ T74 : "EmpresaId"
    T40 ||--o{ T76 : "EmpresaId"
    T77 ||--o{ T76 : "SaasPlanId"
    T40 ||--o{ T78 : "EmpresaId"
    T77 ||--o{ T78 : "SaasPlanId"
    T78 |o--o{ T78 : "SuscripcionPrincipalId"
~~~

### SaasFacturaCupos

Entidad: `SaasFacturaCupoEntity`. PK: `FacturaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| EmpresaId | uniqueidentifier | no | FK |
| Estado | varchar(12) | no |  |
| FacturaId | uniqueidentifier | no | PK |
| FechaConfirmacion | datetimeoffset | sí |  |
| FechaReserva | datetimeoffset | no |  |
| PeriodoAutorizacion | date | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, Estado, PeriodoAutorizacion`).

### SaasInicializaciones

Entidad: `SaasInicializacionEntity`. PK: `Clave`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Clave | varchar(50) | no | PK |
| FechaCreacion | datetimeoffset | no |  |
| UsuarioId | uniqueidentifier | no |  |

### SaasPagoRegistros

Entidad: `SaasPagoRegistroEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ComprobanteReferencia | nvarchar(200) | no |  |
| ConfirmadoPorUsuarioId | uniqueidentifier | sí |  |
| EmpresaId | uniqueidentifier | no | FK |
| EstadoPago | varchar(15) | no |  |
| FechaConfirmacion | datetime2 | sí |  |
| FechaPago | datetime2 | no |  |
| FechaPagoInformada | date | sí |  |
| Id | uniqueidentifier | no | PK |
| MetodoPago | varchar(30) | no |  |
| Monto | decimal(18,4) | no |  |
| Observaciones | nvarchar(2000) | sí |  |
| ObservacionesConfirmacion | nvarchar(2000) | sí |  |
| PeriodoMeses | int | no |  |
| RegistradoPorUsuarioId | uniqueidentifier | no |  |
| RowVersion | rowversion | no |  |
| SaasPlanId | int | no | FK |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `SaasPlanId` → `SaasPlanes(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, EstadoPago, FechaPago`).
- UQ (`EmpresaId, MetodoPago, ComprobanteReferencia`).
- (`SaasPlanId`).

### SaasPlanes

Entidad: `SaasPlanEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| EsActivo | bit | no |  |
| Id | int | no | PK |
| LimiteFacturasMensuales | int | no |  |
| LimiteSucursales | int | no |  |
| LimiteUsuarios | int | no |  |
| Nombre | nvarchar(100) | no |  |
| PermiteModuloKardexAvanzado | bit | no |  |
| PermiteModuloSRI | bit | no |  |
| PermiteMultiempresa | bit | no |  |
| PrecioMensual | decimal(18,2) | no |  |

Índices:
- UQ (`Nombre`).

### SaasSuscripciones

Entidad: `SaasSuscripcionEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ContadorFacturasPeriodo | datetime2 | sí |  |
| EmpresaId | uniqueidentifier | no | FK |
| EstadoSuscripcion | nvarchar(20) | no |  |
| FacturasEmitidasMesActual | int | no |  |
| FechaInicio | datetime2 | no |  |
| FechaReinicioCupo | datetimeoffset | sí |  |
| FechaVencimiento | datetime2 | no |  |
| Id | uniqueidentifier | no | PK |
| SaasPlanId | int | no | FK |
| SuscripcionPrincipalId | uniqueidentifier | sí | FK |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `SaasPlanId` → `SaasPlanes(Id)`; N:1, obligatoria, borrado: Restrict.
- `SuscripcionPrincipalId` → `SaasSuscripciones(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`EmpresaId, EstadoSuscripcion`).
- (`SaasPlanId`).
- (`SuscripcionPrincipalId`).


## 03 · Contactos y geografía

~~~mermaid
erDiagram
    T13["Clientes"]
    T29["Empleados"]
    T50["GeoCiudades"]
    T51["GeoProvincias"]
    T52["GeoRegiones"]
    T53["GeoSectores"]
    T64["Personas"]
    T65["PersonasNaturales"]
    T73["Proveedores"]
    T64 ||--o| T13 : "PersonaId"
    T64 ||--o| T29 : "PersonaId"
    T51 ||--o{ T50 : "ProvinciaId"
    T52 ||--o{ T51 : "RegionId"
    T50 ||--o{ T53 : "CiudadId"
    T64 ||--o| T73 : "PersonaId"
~~~

### Clientes

Entidad: `ClienteEntity`. PK: `PersonaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CorreoFacturacionElectronica | nvarchar(180) | sí |  |
| CreatedAt | datetimeoffset | no |  |
| DiasCreditoMaximo | int | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EsContribuyenteEspecial | bit | no |  |
| EstadoCredito | nvarchar(20) | no |  |
| IsActive | bit | no |  |
| LimiteCredito | decimal(18,2) | no |  |
| ObligadoContabilidad | bit | no |  |
| PermiteCredito | bit | no |  |
| PersonaId | uniqueidentifier | no | PK, FK |
| TipoCliente | nvarchar(20) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `PersonaId` → `Personas(Id)`; 1:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, PersonaId`).

### Empleados

Entidad: `EmpleadoEntity`. PK: `PersonaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CargoPuesto | nvarchar(120) | sí |  |
| CodigoBiometrico | nvarchar(50) | sí |  |
| CodigoEmpleado | nvarchar(50) | sí |  |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EstadoLaboral | nvarchar(30) | no |  |
| FechaIngreso | date | sí |  |
| FechaSalida | date | sí |  |
| IsActive | bit | no |  |
| NombreContactoEmergencia | nvarchar(150) | sí |  |
| PersonaId | uniqueidentifier | no | PK, FK |
| PorcentajeComisionVentas | decimal(5,2) | no |  |
| SueldoBase | decimal(18,2) | no |  |
| TelefonoEmergencia | nvarchar(40) | sí |  |
| TipoContrato | nvarchar(30) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `PersonaId` → `Personas(Id)`; 1:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, PersonaId`).

### GeoCiudades

Entidad: `GeoCiudadEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Codigo | nvarchar(40) | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(120) | no |  |
| Orden | int | no |  |
| ProvinciaId | uniqueidentifier | no | FK |

Relaciones salientes (FK → principal):
- `ProvinciaId` → `GeoProvincias(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`Codigo`).
- (`ProvinciaId`).

### GeoProvincias

Entidad: `GeoProvinciaEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Codigo | nvarchar(40) | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(120) | no |  |
| Orden | int | no |  |
| RegionId | uniqueidentifier | no | FK |

Relaciones salientes (FK → principal):
- `RegionId` → `GeoRegiones(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`Codigo`).
- (`RegionId`).

### GeoRegiones

Entidad: `GeoRegionEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Codigo | nvarchar(40) | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(120) | no |  |
| Orden | int | no |  |

Índices:
- UQ (`Codigo`).

### GeoSectores

Entidad: `GeoSectorEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CiudadId | uniqueidentifier | no | FK |
| Codigo | nvarchar(80) | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(160) | no |  |
| Orden | int | no |  |

Relaciones salientes (FK → principal):
- `CiudadId` → `GeoCiudades(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`CiudadId, Codigo`).

### Personas

Entidad: `PersonaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CiudadCodigo | nvarchar(80) | sí |  |
| CorreoElectronicoPrincipal | nvarchar(180) | sí |  |
| CreatedAt | datetimeoffset | no |  |
| DireccionPrincipal | nvarchar(250) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EsEmpresa | bit | no |  |
| EsPersonaJuridica | bit | no |  |
| FechaNacimiento | date | sí |  |
| Genero | nvarchar(30) | sí |  |
| Id | uniqueidentifier | no | PK |
| Identificacion | nvarchar(30) | no |  |
| IsActive | bit | no |  |
| IsSystemRecord | bit | no |  |
| NombreComercial | nvarchar(150) | sí |  |
| ProvinciaCodigo | nvarchar(80) | sí |  |
| RazonSocialONombresCompletos | nvarchar(180) | no |  |
| RegionCodigo | nvarchar(80) | sí |  |
| SectorCodigo | nvarchar(80) | sí |  |
| TelefonoCelular | nvarchar(40) | sí |  |
| TipoIdentificacion | nvarchar(2) | no |  |
| UpdatedAt | datetimeoffset | sí |  |

Índices:
- UQ (`EmpresaId, Identificacion`).

### PersonasNaturales

Entidad: `PersonaNaturalEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Direccion | nvarchar(250) | no |  |
| Email | nvarchar(180) | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| NumeroDocumento | nvarchar(13) | no |  |
| PrimerApellido | nvarchar(80) | no |  |
| PrimerNombre | nvarchar(80) | no |  |
| SegundoApellido | nvarchar(80) | sí |  |
| SegundoNombre | nvarchar(80) | sí |  |
| Telefono | nvarchar(40) | sí |  |
| TieneRuc | bit | no |  |
| TipoDocumento | int | no |  |

Índices:
- UQ (`EmpresaId, NumeroDocumento`).

### Proveedores

Entidad: `ProveedorEntity`. PK: `PersonaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CodigoRetencionIvaDefault | nvarchar(20) | no |  |
| CodigoRetencionRentaDefault | nvarchar(20) | no |  |
| CreatedAt | datetimeoffset | no |  |
| DiasCredito | int | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EstadoProveedor | nvarchar(20) | no |  |
| IsActive | bit | no |  |
| PermiteCredito | bit | no |  |
| PersonaId | uniqueidentifier | no | PK, FK |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `PersonaId` → `Personas(Id)`; 1:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, PersonaId`).


## 04 · Empresa y configuración

~~~mermaid
erDiagram
    T12["CertificadosDigitalesEmpresa"]
    T30["EmpresaAlertaConfiguraciones"]
    T31["EmpresaAlertas"]
    T32["EmpresaAuditoriaConfiguraciones"]
    T33["EmpresaCobranzaConfiguraciones"]
    T34["EmpresaConfiguracionServicios"]
    T35["EmpresaOnboarding"]
    T36["EmpresaPuntosEmision"]
    T37["EmpresaSmtpConfiguraciones"]
    T39["EmpresasCliente"]
    T40["EmpresasEmisoras"]
    T66["PortalClienteTokens"]
    T99["WhatsAppNotificacionesLog"]
    T6["Bodegas"]
    T40 ||--o{ T12 : "EmpresaId"
    T40 ||--o{ T30 : "EmpresaId"
    T40 ||--o{ T31 : "EmpresaId"
    T40 ||--o{ T32 : "EmpresaId"
    T40 ||--o{ T33 : "EmpresaId"
    T40 ||--o{ T34 : "EmpresaId"
    T40 ||--o{ T35 : "EmpresaId"
    T6 |o--o{ T36 : "BodegaId"
    T40 ||--o{ T36 : "EmpresaEmisoraId"
    T40 ||--o{ T37 : "EmpresaId"
    T40 ||--o{ T66 : "EmpresaId"
    T40 ||--o{ T99 : "EmpresaId"
~~~

### CertificadosDigitalesEmpresa

Entidad: `CertificadoDigitalEmpresaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Clave | nvarchar(1024) | no |  |
| Contenido | varbinary(max) | no |  |
| CreatedAt | datetimeoffset | no |  |
| Emisor | nvarchar(500) | sí |  |
| EmpresaId | uniqueidentifier | no | FK |
| EsPrincipal | bit | no |  |
| FechaFinVigencia | datetimeoffset | no |  |
| FechaInicioVigencia | datetimeoffset | no |  |
| HuellaDigital | nvarchar(120) | sí |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(160) | no |  |
| NombreArchivo | nvarchar(260) | no |  |
| NumeroSerie | nvarchar(120) | sí |  |
| Sujeto | nvarchar(500) | sí |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | sí |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, EsPrincipal`).
- (`EmpresaId, FechaFinVigencia`).
- (`IsActive, FechaFinVigencia`).

### EmpresaAlertaConfiguraciones

Entidad: `EmpresaAlertaConfiguracionEntity`. PK: `EmpresaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CertificadoAvisoDias | int | no |  |
| EmpresaId | uniqueidentifier | no | PK, FK |
| RetencionPlazoDias | int | no |  |
| SriPendienteHoras | int | no |  |
| UpdatedAt | datetimeoffset | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

### EmpresaAlertas

Entidad: `EmpresaAlertaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Clave | nvarchar(180) | no |  |
| Detalle | nvarchar(1000) | no |  |
| DetectadaAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Enlace | nvarchar(300) | no |  |
| Estado | nvarchar(20) | no |  |
| Id | uniqueidentifier | no | PK |
| Modulo | nvarchar(40) | no |  |
| ReferenciaId | uniqueidentifier | sí |  |
| RevisadaAt | datetimeoffset | sí |  |
| Severidad | nvarchar(20) | no |  |
| Titulo | nvarchar(180) | no |  |
| UltimaEvaluacionAt | datetimeoffset | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, Clave`).
- (`EmpresaId, Estado, Severidad, UltimaEvaluacionAt`).

### EmpresaAuditoriaConfiguraciones

Entidad: `EmpresaAuditoriaConfiguracionEntity`. PK: `EmpresaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| DescuentoMaximoSinAprobacion | decimal(9,4) | no |  |
| EmpresaId | uniqueidentifier | no | PK, FK |
| RequerirPinParaAjusteInventario | bit | no |  |
| RequerirPinParaAnulacion | bit | no |  |
| RequerirPinParaCambioPrecio | bit | no |  |
| UpdatedAt | datetimeoffset | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

### EmpresaCobranzaConfiguraciones

Entidad: `EmpresaCobranzaConfiguracionEntity`. PK: `EmpresaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AutomatizacionHabilitada | bit | no |  |
| DiasAvisoPrevio | int | no |  |
| DiasCreditoPorDefecto | int | no |  |
| DiasFrecuenciaMora | int | no |  |
| DiasVigenciaToken | int | no |  |
| EmpresaId | uniqueidentifier | no | PK, FK |
| EnviarEmail | bit | no |  |
| EnviarWhatsApp | bit | no |  |
| UpdatedAt | datetimeoffset | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

### EmpresaConfiguracionServicios

Entidad: `EmpresaConfiguracionServiciosEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Id | uniqueidentifier | no | PK |
| ModopagosAmbiente | tinyint | no |  |
| PasarelaPagoActiva | tinyint | no |  |
| PayPhoneClientAppId | nvarchar(120) | sí |  |
| PayPhoneToken | nvarchar(600) | sí |  |
| UpdatedAt | datetimeoffset | sí |  |
| WhatsAppApiToken | nvarchar(2048) | sí |  |
| WhatsAppBusinessAccountId | nvarchar(80) | sí |  |
| WhatsAppComprobanteTemplateName | nvarchar(100) | sí |  |
| WhatsAppDisplayPhoneNumber | nvarchar(40) | sí |  |
| WhatsAppEnviarComprobantesAutomaticamente | bit | no |  |
| WhatsAppHabilitado | bit | no |  |
| WhatsAppHabilitadoDesde | datetimeoffset | sí |  |
| WhatsAppPermitirRecordatoriosCobro | bit | no |  |
| WhatsAppPhoneId | nvarchar(80) | sí |  |
| WhatsAppRecordatorioTemplateName | nvarchar(100) | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- UQ (`EmpresaId`).

### EmpresaOnboarding

Entidad: `EmpresaOnboardingEntity`. PK: `EmpresaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ActualizadoAt | datetimeoffset | no |  |
| Completado | bit | no |  |
| EmpresaId | uniqueidentifier | no | PK, FK |
| FechaCompletado | datetimeoffset | sí |  |
| FechaOmitido | datetimeoffset | sí |  |
| OmitidoTemporalmente | bit | no |  |
| UltimoPasoVisto | nvarchar(40) | sí |  |
| UsuarioActualizacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Cascade.

### EmpresaPuntosEmision

Entidad: `EmpresaPuntoEmisionEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BodegaId | uniqueidentifier | sí | FK |
| DireccionEstablecimiento | nvarchar(300) | sí |  |
| EmpresaEmisoraId | uniqueidentifier | no | FK |
| Establecimiento | nvarchar(3) | no |  |
| Id | uniqueidentifier | no | PK |
| IsDefault | bit | no |  |
| NombreCaja | nvarchar(100) | no |  |
| PuntoEmision | nvarchar(3) | no |  |

Relaciones salientes (FK → principal):
- `BodegaId` → `Bodegas(Id)`; N:1, opcional, borrado: Restrict.
- `EmpresaEmisoraId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`BodegaId`).
- UQ (`EmpresaEmisoraId, Establecimiento, PuntoEmision`).

### EmpresaSmtpConfiguraciones

Entidad: `EmpresaSmtpConfiguracionEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ContrasenaProtegida | nvarchar(4000) | sí |  |
| CorreoRemitente | nvarchar(180) | no |  |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Habilitado | bit | no |  |
| Host | nvarchar(255) | no |  |
| Id | uniqueidentifier | no | PK |
| NombreRemitente | nvarchar(180) | no |  |
| Puerto | int | no |  |
| RequiereAutenticacion | bit | no |  |
| UpdatedAt | datetimeoffset | no |  |
| UsarSsl | bit | no |  |
| Usuario | nvarchar(255) | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- UQ (`EmpresaId`).

### EmpresasCliente

Entidad: `EmpresaClienteEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ContribuyenteEspecial | nvarchar(30) | sí |  |
| DireccionMatriz | nvarchar(250) | no |  |
| EmailFacturacion | nvarchar(180) | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| NombreComercial | nvarchar(150) | sí |  |
| ObligadoLlevarContabilidad | bit | no |  |
| RazonSocial | nvarchar(180) | no |  |
| RepresentanteLegal | nvarchar(180) | sí |  |
| Ruc | nvarchar(13) | no |  |
| Telefono | nvarchar(40) | sí |  |

Índices:
- UQ (`EmpresaId, Ruc`).

### EmpresasEmisoras

Entidad: `EmpresaEmisoraEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AgenteRetencionResolucion | nvarchar(60) | sí |  |
| AmbienteSri | nvarchar(20) | no |  |
| CertificadoClave | nvarchar(1024) | sí |  |
| CertificadoContenido | varbinary(max) | sí |  |
| CertificadoNombreArchivo | nvarchar(260) | sí |  |
| CiudadCodigo | nvarchar(80) | sí |  |
| ContribuyenteEspecial | nvarchar(40) | sí |  |
| CreatedAt | datetimeoffset | no |  |
| DireccionEstablecimiento | nvarchar(300) | sí |  |
| DireccionMatriz | nvarchar(300) | no |  |
| Establecimiento | nvarchar(3) | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| LogoRideContenido | varbinary(max) | sí |  |
| LogoRideMimeType | nvarchar(120) | sí |  |
| ModoDesarrollo | bit | no |  |
| NombreComercial | nvarchar(300) | sí |  |
| ObligadoContabilidad | bit | no |  |
| OwnerUserId | uniqueidentifier | no |  |
| ProvinciaCodigo | nvarchar(80) | sí |  |
| PuntoEmision | nvarchar(3) | no |  |
| RazonSocial | nvarchar(300) | no |  |
| RegimenRimpe | nvarchar(60) | sí |  |
| RegionCodigo | nvarchar(80) | sí |  |
| Ruc | nvarchar(13) | no |  |
| SectorCodigo | nvarchar(80) | sí |  |
| TipoEmision | nvarchar(20) | no |  |
| UpdatedAt | datetimeoffset | sí |  |

Índices:
- UQ (`OwnerUserId, Ruc`).
- UQ (`Ruc`).

### PortalClienteTokens

Entidad: `PortalClienteTokenEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ClienteId | uniqueidentifier | no |  |
| CreadoAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| ExpiraAt | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| RevocadoAt | datetimeoffset | sí |  |
| TokenProtegido | nvarchar(2000) | no |  |
| UsuarioCreacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, ClienteId`).
- (`EmpresaId, ClienteId, ExpiraAt, RevocadoAt`).

### WhatsAppNotificacionesLog

Entidad: `WhatsAppNotificacionLogEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| DocumentoId | uniqueidentifier | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| EstadoEnvio | nvarchar(30) | no |  |
| FechaEnvio | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| IdempotencyKey | nvarchar(140) | sí |  |
| Intentos | int | no |  |
| MensajeError | nvarchar(max) | sí |  |
| NumeroDestino | nvarchar(20) | no |  |
| TipoDocumento | nvarchar(20) | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`EmpresaId, EstadoEnvio, FechaEnvio`).
- (`EmpresaId, TipoDocumento, DocumentoId`).
- UQ (`IdempotencyKey`).


## 05 · Inventario

~~~mermaid
erDiagram
    T6["Bodegas"]
    T22["ConteosInventario"]
    T23["ConteosInventarioDetalle"]
    T54["KardexMovimientos"]
    T67["Productos"]
    T68["ProductosBodega"]
    T95["TransferenciasInventario"]
    T96["TransferenciasInventarioDetalle"]
    T17["Compras"]
    T49["Facturas"]
    T73["Proveedores"]
    T6 ||--o{ T22 : "BodegaId"
    T22 ||--o{ T23 : "ConteoInventarioId"
    T67 ||--o{ T23 : "ProductoId"
    T6 ||--o{ T54 : "BodegaId"
    T17 |o--o{ T54 : "CompraId"
    T49 |o--o{ T54 : "FacturaId"
    T67 ||--o{ T54 : "ProductoId"
    T95 |o--o{ T54 : "TransferenciaInventarioId"
    T6 ||--o{ T68 : "BodegaId"
    T67 ||--o{ T68 : "ProductoId"
    T73 |o--o{ T68 : "ProveedorId"
    T6 ||--o{ T95 : "BodegaDestinoId"
    T6 ||--o{ T95 : "BodegaOrigenId"
    T67 ||--o{ T96 : "ProductoId"
    T95 ||--o{ T96 : "TransferenciaInventarioId"
~~~

### Bodegas

Entidad: `BodegaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Codigo | nvarchar(3) | no |  |
| CreatedAt | datetimeoffset | no |  |
| Direccion | nvarchar(250) | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| EsPrincipal | bit | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(120) | no |  |
| UpdatedAt | datetimeoffset | sí |  |

Índices:
- UQ (`EmpresaId, Codigo`).
- UQ (`EmpresaId, Nombre`).

### ConteosInventario

Entidad: `ConteoInventarioEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BodegaId | uniqueidentifier | no | FK |
| Concepto | nvarchar(max) | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| Estado | nvarchar(20) | no |  |
| FechaApertura | datetimeoffset | no |  |
| FechaAprobacion | datetimeoffset | sí |  |
| Id | uniqueidentifier | no | PK |
| Observacion | nvarchar(250) | sí |  |
| RowVersion | rowversion | no |  |
| UsuarioAperturaId | uniqueidentifier | no |  |
| UsuarioAprobacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `BodegaId` → `Bodegas(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`BodegaId`).
- UQ (`EmpresaId, BodegaId`).
- (`EmpresaId, Estado, FechaApertura`).

### ConteosInventarioDetalle

Entidad: `ConteoInventarioDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CantidadContada | decimal(18,4) | sí |  |
| ConteoInventarioId | uniqueidentifier | no | FK |
| Diferencia | decimal(18,4) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| ProductoId | uniqueidentifier | no | FK |
| StockTeorico | decimal(18,4) | no |  |

Relaciones salientes (FK → principal):
- `ConteoInventarioId` → `ConteosInventario(Id)`; N:1, obligatoria, borrado: Cascade.
- `ProductoId` → `Productos(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`ConteoInventarioId, ProductoId`).
- (`ProductoId`).

### KardexMovimientos

Entidad: `KardexMovimientoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BodegaId | uniqueidentifier | no | FK |
| CantidadEntrada | decimal(18,4) | no |  |
| CantidadSalida | decimal(18,4) | no |  |
| CompraId | uniqueidentifier | sí | FK |
| Concepto | nvarchar(160) | no |  |
| CostoPromedio | decimal(18,6) | no |  |
| CostoTotal | decimal(18,4) | no |  |
| CostoUnitario | decimal(18,6) | no |  |
| CreadoPorUsuarioId | uniqueidentifier | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| FacturaId | uniqueidentifier | sí | FK |
| FechaMovimiento | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| ProductoId | uniqueidentifier | no | FK |
| Referencia | nvarchar(80) | sí |  |
| SaldoCantidad | decimal(18,4) | no |  |
| SaldoValor | decimal(18,6) | no |  |
| StockAnterior | decimal(18,4) | no |  |
| StockNuevo | decimal(18,4) | no |  |
| TipoMovimiento | varchar(30) | no |  |
| TransferenciaInventarioId | uniqueidentifier | sí | FK |

Relaciones salientes (FK → principal):
- `BodegaId` → `Bodegas(Id)`; N:1, obligatoria, borrado: Restrict.
- `CompraId` → `Compras(Id)`; N:1, opcional, borrado: Restrict.
- `FacturaId` → `Facturas(Id)`; N:1, opcional, borrado: Restrict.
- `ProductoId` → `Productos(Id)`; N:1, obligatoria, borrado: Restrict.
- `TransferenciaInventarioId` → `TransferenciasInventario(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`BodegaId`).
- (`CompraId`).
- (`EmpresaId, BodegaId, ProductoId, FechaMovimiento`).
- (`EmpresaId, FechaMovimiento, BodegaId, ProductoId`).
- (`FacturaId`).
- (`ProductoId, BodegaId, FechaMovimiento`).
- (`TransferenciaInventarioId`).

### Productos

Entidad: `ProductoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AplicaComision | bit | no |  |
| CategoriaId | uniqueidentifier | sí |  |
| Codigo | nvarchar(40) | no |  |
| CodigoIva | nvarchar(20) | no |  |
| ControlaStock | bit | no |  |
| CostoPromedio | decimal(18,6) | no |  |
| CostoReferencial | decimal(18,6) | no |  |
| CreatedAt | datetimeoffset | no |  |
| Descripcion | nvarchar(300) | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| NaturalezaItem | nvarchar(30) | no |  |
| Nombre | nvarchar(160) | no |  |
| PorcentajeIva | decimal(9,2) | no |  |
| PrecioVenta | decimal(18,6) | no |  |
| StockMinimo | decimal(18,4) | sí |  |
| TipoComision | nvarchar(20) | sí |  |
| UnidadMedida | nvarchar(60) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| ValorComision | decimal(18,2) | sí |  |

Índices:
- UQ (`EmpresaId, Codigo`).

### ProductosBodega

Entidad: `ProductoBodegaEntity`. PK: `ProductoId, BodegaId`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BodegaId | uniqueidentifier | no | PK, FK |
| DiasEntregaProveedor | int | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EsActivo | bit | no |  |
| ProductoId | uniqueidentifier | no | PK, FK |
| ProveedorId | uniqueidentifier | sí | FK |
| RowVersion | rowversion | no |  |
| StockActual | decimal(18,4) | no |  |
| StockMaximo | decimal(18,4) | no |  |
| StockMinimo | decimal(18,4) | no |  |
| StockObjetivo | decimal(18,4) | no |  |

Relaciones salientes (FK → principal):
- `BodegaId` → `Bodegas(Id)`; N:1, obligatoria, borrado: Restrict.
- `ProductoId` → `Productos(Id)`; N:1, obligatoria, borrado: Restrict.
- `ProveedorId` → `Proveedores(PersonaId)`; N:1, opcional, borrado: Restrict.

Índices:
- (`BodegaId`).
- (`EmpresaId, BodegaId`).
- (`EmpresaId, BodegaId, ProductoId`).
- (`ProveedorId`).

### TransferenciasInventario

Entidad: `TransferenciaInventarioEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BodegaDestinoId | uniqueidentifier | no | FK |
| BodegaOrigenId | uniqueidentifier | no | FK |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Estado | nvarchar(20) | no |  |
| FechaEmision | datetimeoffset | no |  |
| FechaTraslado | datetimeoffset | sí |  |
| GuiaRemisionId | uniqueidentifier | sí |  |
| Id | uniqueidentifier | no | PK |
| MotivoTraslado | nvarchar(250) | no |  |
| UpdatedAt | datetimeoffset | sí |  |

Relaciones salientes (FK → principal):
- `BodegaDestinoId` → `Bodegas(Id)`; N:1, obligatoria, borrado: Restrict.
- `BodegaOrigenId` → `Bodegas(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`BodegaDestinoId`).
- (`BodegaOrigenId`).
- (`EmpresaId, BodegaOrigenId, BodegaDestinoId`).
- (`EmpresaId, Estado`).

### TransferenciasInventarioDetalle

Entidad: `TransferenciaInventarioDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CantidadEnviada | decimal(18,4) | no |  |
| CantidadRecibida | decimal(18,4) | no |  |
| CostoUnitario | decimal(18,6) | no |  |
| Id | uniqueidentifier | no | PK |
| ProductoId | uniqueidentifier | no | FK |
| TransferenciaInventarioId | uniqueidentifier | no | FK |

Relaciones salientes (FK → principal):
- `ProductoId` → `Productos(Id)`; N:1, obligatoria, borrado: Restrict.
- `TransferenciaInventarioId` → `TransferenciasInventario(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`ProductoId`).
- UQ (`TransferenciaInventarioId, ProductoId`).


## 06 · Ventas, caja y emisión

~~~mermaid
erDiagram
    T7["CajaCierreDetalles"]
    T8["CajaMovimientos"]
    T9["CajaSesiones"]
    T15["ColaProcesamientoSRI"]
    T18["ComprobanteCabecera"]
    T19["ComprobanteDetalle"]
    T45["FacturaDetalles"]
    T46["FacturaPagos"]
    T47["FacturaSecuenciales"]
    T48["FacturaSriEventos"]
    T49["Facturas"]
    T59["NumeracionHistorial"]
    T69["ProformaDetalles"]
    T70["Proformas"]
    T79["SaldoFavorCuentas"]
    T80["SaldoFavorMovimientos"]
    T3["AsientosContables"]
    T6["Bodegas"]
    T36["EmpresaPuntosEmision"]
    T40["EmpresasEmisoras"]
    T67["Productos"]
    T13["Clientes"]
    T88["SecurityUsers"]
    T9 ||--o{ T7 : "CajaSesionId"
    T9 ||--o{ T8 : "CajaSesionId"
    T3 |o--o{ T9 : "AsientoContableId"
    T6 |o--o{ T9 : "BodegaId"
    T36 |o--o{ T9 : "PuntoEmisionId"
    T49 |o--o{ T18 : "ComprobanteModificadoId"
    T18 ||--o{ T19 : "ComprobanteCabeceraId"
    T49 ||--o{ T45 : "FacturaId"
    T9 ||--o{ T46 : "CajaSesionId"
    T49 ||--o{ T46 : "FacturaId"
    T49 ||--o{ T48 : "FacturaId"
    T6 ||--o{ T49 : "BodegaId"
    T9 |o--o{ T49 : "CajaSesionId"
    T40 ||--o{ T59 : "EmpresaId"
    T67 ||--o{ T69 : "ProductoId"
    T70 ||--o{ T69 : "ProformaId"
    T6 ||--o{ T70 : "BodegaId"
    T13 ||--o{ T70 : "ClienteId"
    T40 ||--o{ T70 : "EmpresaId"
    T49 |o--o{ T70 : "FacturaId"
    T88 ||--o{ T70 : "UsuarioId"
    T40 ||--o{ T79 : "EmpresaId"
    T79 ||--o{ T80 : "CuentaId"
    T40 ||--o{ T80 : "EmpresaId"
    T49 |o--o{ T80 : "FacturaId"
~~~

### CajaCierreDetalles

Entidad: `CajaCierreDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CajaSesionId | uniqueidentifier | no | FK |
| Cantidad | int | no |  |
| CodigoMedioPago | varchar(2) | no |  |
| Denominacion | decimal(18,4) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| MontoDeclarado | decimal(18,4) | no |  |

Relaciones salientes (FK → principal):
- `CajaSesionId` → `CajaSesiones(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`CajaSesionId`).
- (`EmpresaId, CajaSesionId`).

### CajaMovimientos

Entidad: `CajaMovimientoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CajaSesionId | uniqueidentifier | no | FK |
| ComprobanteReferencia | varchar(80) | sí |  |
| Concepto | varchar(250) | no |  |
| CreadoPorUsuarioId | uniqueidentifier | no |  |
| EmpresaId | uniqueidentifier | no |  |
| FechaMovimiento | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| Monto | decimal(18,4) | no |  |
| TipoMovimiento | varchar(30) | no |  |

Relaciones salientes (FK → principal):
- `CajaSesionId` → `CajaSesiones(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`CajaSesionId`).
- (`EmpresaId, CajaSesionId, FechaMovimiento`).

### CajaSesiones

Entidad: `CajaSesionEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AsientoContableId | uniqueidentifier | sí | FK |
| BodegaId | uniqueidentifier | sí | FK |
| CreatedAt | datetimeoffset | no |  |
| Diferencia | decimal(18,4) | no |  |
| DiferenciaEfectivo | decimal(18,4) | no |  |
| DiferenciaMonto | decimal(18,4) | no |  |
| DiferenciaTarjeta | decimal(18,4) | no |  |
| DiferenciaTransferencia | decimal(18,4) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EstadoCaja | nvarchar(20) | no |  |
| FechaApertura | datetimeoffset | no |  |
| FechaCierre | datetimeoffset | sí |  |
| Id | uniqueidentifier | no | PK |
| MontoApertura | decimal(18,4) | no |  |
| MontoCalculadoEfectivo | decimal(18,4) | no |  |
| MontoCalculadoOtros | decimal(18,4) | no |  |
| MontoCalculadoTarjetas | decimal(18,4) | no |  |
| MontoCalculadoTotal | decimal(18,4) | no |  |
| MontoCalculadoTransferencias | decimal(18,4) | no |  |
| MontoDeclaradoEfectivo | decimal(18,4) | sí |  |
| MontoDeclaradoOtros | decimal(18,4) | sí |  |
| MontoDeclaradoTarjetas | decimal(18,4) | sí |  |
| MontoDeclaradoTotal | decimal(18,4) | sí |  |
| MontoDeclaradoTransferencias | decimal(18,4) | sí |  |
| MontoFisicoEfectivoReal | decimal(18,4) | no |  |
| MontoFisicoTarjetaReal | decimal(18,4) | no |  |
| MontoFisicoTransferenciaReal | decimal(18,4) | no |  |
| ObservacionesCierre | nvarchar(500) | sí |  |
| PuntoEmisionId | uniqueidentifier | sí | FK |
| RowVersion | rowversion | no |  |
| TotalVentasEfectivoCalculado | decimal(18,4) | no |  |
| TotalVentasTarjetaCalculado | decimal(18,4) | no |  |
| TotalVentasTransferenciaCalculado | decimal(18,4) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |
| UsuarioId | uniqueidentifier | no |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `AsientoContableId` → `AsientosContables(Id)`; N:1, opcional, borrado: Restrict.
- `BodegaId` → `Bodegas(Id)`; N:1, opcional, borrado: Restrict.
- `PuntoEmisionId` → `EmpresaPuntosEmision(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`AsientoContableId`).
- (`BodegaId`).
- (`EmpresaId, PuntoEmisionId, UsuarioId, EstadoCaja`).
- (`EmpresaId, UsuarioId, EstadoCaja`).
- (`PuntoEmisionId`).

### ColaProcesamientoSRI

Entidad: `ColaProcesamientoSriEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ComprobanteId | uniqueidentifier | no |  |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Estado | varchar(20) | no |  |
| Id | uniqueidentifier | no | PK |
| Intentos | int | no |  |
| Mensaje | nvarchar(400) | sí |  |
| NextRetryAt | datetimeoffset | sí |  |
| ProcessingNode | nvarchar(120) | sí |  |
| ProcessingStartedAt | datetimeoffset | sí |  |
| RowVersion | rowversion | no |  |
| TipoDocumentoId | nvarchar(10) | no |  |
| UltimoError | nvarchar(2000) | sí |  |
| UpdatedAt | datetimeoffset | sí |  |

Índices:
- (`ComprobanteId, TipoDocumentoId`).
- (`EmpresaId, ComprobanteId, TipoDocumentoId`).
- (`EmpresaId, Estado`).
- (`EmpresaId, Estado, NextRetryAt, CreatedAt`).

### ComprobanteCabecera

Entidad: `ComprobanteCabeceraEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AmbienteSri | nvarchar(20) | no |  |
| ClaveAcceso | nvarchar(49) | no |  |
| ClienteDireccion | nvarchar(300) | sí |  |
| ClienteIdentificacion | nvarchar(20) | no |  |
| ClienteNombre | nvarchar(300) | no |  |
| ClienteTipoIdentificacion | nvarchar(2) | no |  |
| CodDocModificado | nvarchar(2) | sí |  |
| ComprobanteModificadoId | uniqueidentifier | sí | FK |
| CreatedAt | datetimeoffset | no |  |
| DireccionEstablecimientoEmisor | nvarchar(300) | sí |  |
| DireccionMatrizEmisor | nvarchar(300) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Establecimiento | nvarchar(3) | no |  |
| Estado | nvarchar(30) | no |  |
| FechaAutorizacion | datetimeoffset | sí |  |
| FechaEmision | datetimeoffset | no |  |
| FechaEmisionDocSustento | datetimeoffset | sí |  |
| Id | uniqueidentifier | no | PK |
| IvaTotal | decimal(18,2) | no |  |
| MotivoModificacion | nvarchar(300) | sí |  |
| NombreComercialEmisor | nvarchar(300) | sí |  |
| NumDocModificado | nvarchar(17) | sí |  |
| NumeroAutorizacion | nvarchar(80) | sí |  |
| ObligadoContabilidad | bit | no |  |
| PuntoEmision | nvarchar(3) | no |  |
| RazonSocialEmisor | nvarchar(300) | no |  |
| RucEmisor | nvarchar(13) | no |  |
| Secuencial | bigint | no |  |
| Subtotal | decimal(18,2) | no |  |
| TipoDocumentoId | nvarchar(2) | no |  |
| TipoEmision | nvarchar(20) | no |  |
| Total | decimal(18,2) | no |  |
| TotalDescuento | decimal(18,2) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| XmlFirmado | nvarchar(max) | sí |  |
| XmlGenerado | nvarchar(max) | sí |  |

Relaciones salientes (FK → principal):
- `ComprobanteModificadoId` → `Facturas(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`ComprobanteModificadoId`).
- UQ (`EmpresaId, AmbienteSri, TipoDocumentoId, Establecimiento, PuntoEmision, Secuencial`).
- UQ (`EmpresaId, ClaveAcceso`).
- (`EmpresaId, Estado`).
- (`EmpresaId, Estado, CreatedAt`).
- (`EmpresaId, FechaEmision`).

### ComprobanteDetalle

Entidad: `ComprobanteDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Cantidad | decimal(18,4) | no |  |
| CodigoIva | nvarchar(20) | no |  |
| CodigoProducto | nvarchar(40) | no |  |
| ComprobanteCabeceraId | uniqueidentifier | no | FK |
| Descuento | decimal(18,2) | no |  |
| FacturaDetalleOrigenId | uniqueidentifier | sí |  |
| Id | uniqueidentifier | no | PK |
| IvaValor | decimal(18,2) | no |  |
| NombreProducto | nvarchar(160) | no |  |
| PorcentajeIva | decimal(9,2) | no |  |
| PrecioUnitario | decimal(18,6) | no |  |
| ProductoId | uniqueidentifier | no |  |
| Subtotal | decimal(18,2) | no |  |
| Total | decimal(18,2) | no |  |

Relaciones salientes (FK → principal):
- `ComprobanteCabeceraId` → `ComprobanteCabecera(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`ComprobanteCabeceraId`).
- (`FacturaDetalleOrigenId`).

### FacturaDetalles

Entidad: `FacturaDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Cantidad | decimal(18,4) | no |  |
| CodigoIva | nvarchar(20) | no |  |
| CodigoProducto | nvarchar(40) | no |  |
| CostoHistoricoTotal | decimal(18,4) | no |  |
| CostoHistoricoUnitario | decimal(18,6) | no |  |
| Descuento | decimal(18,2) | no |  |
| FacturaId | uniqueidentifier | no | FK |
| Id | uniqueidentifier | no | PK |
| IvaValor | decimal(18,2) | no |  |
| MontoComisionCalculado | decimal(18,2) | no |  |
| NombreProducto | nvarchar(160) | no |  |
| PorcentajeIva | decimal(9,2) | no |  |
| PrecioUnitario | decimal(18,6) | no |  |
| ProductoId | uniqueidentifier | no |  |
| Subtotal | decimal(18,2) | no |  |
| Total | decimal(18,2) | no |  |
| UsuarioIdOperador | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `FacturaId` → `Facturas(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`FacturaId`).
- (`ProductoId, FacturaId`).
- (`UsuarioIdOperador`).

### FacturaPagos

Entidad: `FacturaPagoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BancoNombre | nvarchar(120) | sí |  |
| CajaSesionId | uniqueidentifier | no | FK |
| EmpresaId | uniqueidentifier | no |  |
| EsCredito | bit | no |  |
| FacturaId | uniqueidentifier | no | FK |
| FormaPagoCodigo | varchar(2) | no |  |
| Id | uniqueidentifier | no | PK |
| LoteNumero | varchar(80) | sí |  |
| Monto | decimal(18,4) | no |  |
| NumeroReferencia | varchar(120) | sí |  |
| VoucherNumero | varchar(80) | sí |  |

Relaciones salientes (FK → principal):
- `CajaSesionId` → `CajaSesiones(Id)`; N:1, obligatoria, borrado: Restrict.
- `FacturaId` → `Facturas(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`CajaSesionId`).
- (`EmpresaId, CajaSesionId, FacturaId`).
- (`FacturaId`).

### FacturaSecuenciales

Entidad: `FacturaSecuencialEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AmbienteSri | nvarchar(1) | no |  |
| CodigoDocumento | nvarchar(2) | no |  |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Establecimiento | nvarchar(3) | no |  |
| Id | uniqueidentifier | no | PK |
| PuntoEmision | nvarchar(3) | no |  |
| UltimoSecuencial | bigint | no |  |
| UpdatedAt | datetimeoffset | sí |  |

Índices:
- UQ (`EmpresaId, AmbienteSri, CodigoDocumento, Establecimiento, PuntoEmision`).

### FacturaSriEventos

Entidad: `FacturaSriEventoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| Estado | nvarchar(30) | no |  |
| FacturaId | uniqueidentifier | no | FK |
| Id | uniqueidentifier | no | PK |
| Mensaje | nvarchar(max) | no |  |

Relaciones salientes (FK → principal):
- `FacturaId` → `Facturas(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`FacturaId, CreatedAt`).

### Facturas

Entidad: `FacturaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AgenteRetencionResolucion | nvarchar(60) | sí |  |
| AmbienteSri | nvarchar(20) | no |  |
| BodegaId | uniqueidentifier | no | FK |
| CajaSesionId | uniqueidentifier | sí | FK |
| ClaveAcceso | nvarchar(49) | no |  |
| ClienteDireccion | nvarchar(300) | sí |  |
| ClienteEmail | nvarchar(180) | sí |  |
| ClienteId | uniqueidentifier | no |  |
| ClienteIdentificacion | nvarchar(20) | no |  |
| ClienteNombre | nvarchar(300) | no |  |
| ClienteTelefono | nvarchar(40) | sí |  |
| ClienteTipoIdentificacion | nvarchar(2) | no |  |
| ContribuyenteEspecial | nvarchar(40) | sí |  |
| CreatedAt | datetimeoffset | no |  |
| DireccionEstablecimientoEmisor | nvarchar(300) | sí |  |
| DireccionMatrizEmisor | nvarchar(300) | no |  |
| EmpresaEmisoraId | uniqueidentifier | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| Establecimiento | nvarchar(3) | no |  |
| Estado | nvarchar(30) | no |  |
| FechaAutorizacion | datetimeoffset | sí |  |
| FechaEmision | datetimeoffset | no |  |
| FormaPago | nvarchar(60) | no |  |
| FormaPagoSriCodigo | nvarchar(2) | no |  |
| Id | uniqueidentifier | no | PK |
| InventarioAplicado | bit | no |  |
| InventarioAplicadoAt | datetimeoffset | sí |  |
| IvaTotal | decimal(18,2) | no |  |
| MensajeEstado | nvarchar(max) | sí |  |
| MontoRecibido | decimal(18,2) | sí |  |
| NextRetryAt | datetimeoffset | sí |  |
| NombreComercialEmisor | nvarchar(300) | sí |  |
| NumeroAutorizacion | nvarchar(80) | sí |  |
| ObligadoContabilidad | bit | no |  |
| Observacion | nvarchar(300) | sí |  |
| OfflineOperacionId | uniqueidentifier | sí |  |
| ProcessingNode | nvarchar(100) | sí |  |
| ProcessingStartedAt | datetimeoffset | sí |  |
| PuntoEmision | nvarchar(3) | no |  |
| RazonSocialEmisor | nvarchar(300) | no |  |
| RegimenRimpe | nvarchar(60) | sí |  |
| RetryCount | int | no |  |
| RucEmisor | nvarchar(13) | no |  |
| Secuencial | bigint | no |  |
| Subtotal | decimal(18,2) | no |  |
| SubtotalIva0 | decimal(18,2) | no |  |
| SubtotalIva15 | decimal(18,2) | no |  |
| SubtotalIva5 | decimal(18,2) | no |  |
| SubtotalIva8 | decimal(18,2) | no |  |
| TipoEmision | nvarchar(20) | no |  |
| Total | decimal(18,2) | no |  |
| TotalDescuento | decimal(18,2) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioId | uniqueidentifier | no |  |
| VueltoEntregado | decimal(18,2) | sí |  |
| XmlFirmado | nvarchar(max) | sí |  |
| XmlGenerado | nvarchar(max) | sí |  |

Relaciones salientes (FK → principal):
- `BodegaId` → `Bodegas(Id)`; N:1, obligatoria, borrado: Restrict.
- `CajaSesionId` → `CajaSesiones(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`BodegaId`).
- (`CajaSesionId`).
- UQ (`EmpresaId, AmbienteSri, Establecimiento, PuntoEmision, Secuencial`).
- (`EmpresaId, CajaSesionId, CreatedAt`).
- UQ (`EmpresaId, ClaveAcceso`).
- (`EmpresaId, ClienteId`).
- (`EmpresaId, Estado`).
- (`EmpresaId, Estado, CreatedAt`).
- (`EmpresaId, FechaEmision`).
- UQ (`EmpresaId, OfflineOperacionId`).
- (`EmpresaId, Secuencial`).

### NumeracionHistorial

Entidad: `NumeracionHistorialEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AmbienteSri | nvarchar(1) | no |  |
| Anterior | bigint | no |  |
| CodigoDocumento | nvarchar(2) | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Fecha | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| Motivo | nvarchar(500) | no |  |
| Nuevo | bigint | no |  |
| Serie | nvarchar(7) | no |  |
| UsuarioId | uniqueidentifier | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, Fecha`).

### ProformaDetalles

Entidad: `ProformaDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Cantidad | decimal(18,4) | no |  |
| Descuento | decimal(18,4) | no |  |
| Id | uniqueidentifier | no | PK |
| PrecioUnitario | decimal(18,4) | no |  |
| ProductoId | uniqueidentifier | no | FK |
| ProformaId | uniqueidentifier | no | FK |
| Subtotal | decimal(18,4) | no |  |
| TarifaIVA | decimal(18,4) | no |  |
| ValorIVA | decimal(18,4) | no |  |

Relaciones salientes (FK → principal):
- `ProductoId` → `Productos(Id)`; N:1, obligatoria, borrado: Restrict.
- `ProformaId` → `Proformas(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`ProductoId`).
- (`ProformaId, ProductoId`).

### Proformas

Entidad: `ProformaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BodegaId | uniqueidentifier | no | FK |
| ClienteId | uniqueidentifier | no | FK |
| CreatedAt | datetimeoffset | no |  |
| DescuentoTotal | decimal(18,4) | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Estado | tinyint | no |  |
| FacturaId | uniqueidentifier | sí | FK |
| FechaEmision | datetimeoffset | no |  |
| FechaVencimiento | datetimeoffset | sí |  |
| Id | uniqueidentifier | no | PK |
| Observacion | nvarchar(500) | sí |  |
| Secuencial | nvarchar(9) | no |  |
| SubtotalIVA | decimal(18,4) | no |  |
| SubtotalSinImpuestos | decimal(18,4) | no |  |
| Total | decimal(18,4) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioId | uniqueidentifier | no | FK |

Relaciones salientes (FK → principal):
- `BodegaId` → `Bodegas(Id)`; N:1, obligatoria, borrado: Restrict.
- `ClienteId` → `Clientes(PersonaId)`; N:1, obligatoria, borrado: Restrict.
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `FacturaId` → `Facturas(Id)`; N:1, opcional, borrado: Restrict.
- `UsuarioId` → `SecurityUsers(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`BodegaId`).
- (`ClienteId`).
- (`EmpresaId, ClienteId, FechaEmision`).
- (`EmpresaId, Estado, FechaEmision`).
- UQ (`EmpresaId, Secuencial`).
- (`FacturaId`).
- (`UsuarioId`).

### SaldoFavorCuentas

Entidad: `SaldoFavorCuentaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ClienteId | uniqueidentifier | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Id | uniqueidentifier | no | PK |
| SaldoActual | decimal(18,2) | no |  |
| UpdatedAt | datetimeoffset | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, ClienteId`).

### SaldoFavorMovimientos

Entidad: `SaldoFavorMovimientoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ClaveIdempotencia | nvarchar(120) | no |  |
| ClienteId | uniqueidentifier | no |  |
| CreatedAt | datetimeoffset | no |  |
| CuentaId | uniqueidentifier | no | FK |
| EmpresaId | uniqueidentifier | no | FK |
| FacturaId | uniqueidentifier | sí | FK |
| Id | uniqueidentifier | no | PK |
| Monto | decimal(18,2) | no |  |
| NotaCreditoId | uniqueidentifier | sí |  |
| SaldoPosterior | decimal(18,2) | no |  |
| Tipo | nvarchar(20) | no |  |

Relaciones salientes (FK → principal):
- `CuentaId` → `SaldoFavorCuentas(Id)`; N:1, obligatoria, borrado: Restrict.
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `FacturaId` → `Facturas(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`CuentaId`).
- UQ (`EmpresaId, ClaveIdempotencia`).
- (`EmpresaId, ClienteId, CreatedAt`).
- (`FacturaId`).


## 07 · Compras y XML recibidos

~~~mermaid
erDiagram
    T16["CompraDetalles"]
    T17["Compras"]
    T41["EstudiosMercadoCompra"]
    T44["FacturaCompraXmlLogs"]
    T60["OrdenesCompraBorrador"]
    T61["OrdenesCompraBorradorDetalle"]
    T90["SriComprobantesRecibidos"]
    T93["SriRecibidoLotes"]
    T67["Productos"]
    T6["Bodegas"]
    T73["Proveedores"]
    T49["Facturas"]
    T21["ComprobantesRetencion"]
    T17 ||--o{ T16 : "CompraId"
    T67 |o--o{ T16 : "ProductoId"
    T6 ||--o{ T17 : "BodegaId"
    T73 ||--o{ T17 : "ProveedorId"
    T17 |o--o{ T44 : "CompraId"
    T60 ||--o{ T61 : "OrdenCompraBorradorId"
    T67 ||--o{ T61 : "ProductoId"
    T17 |o--o{ T90 : "CompraId"
    T49 |o--o{ T90 : "FacturaId"
    T93 ||--o{ T90 : "LoteId"
    T21 |o--o{ T90 : "RetencionEmitidaId"
~~~

### CompraDetalles

Entidad: `CompraDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Cantidad | decimal(18,4) | no |  |
| CategoriaSriActivo | nvarchar(80) | sí |  |
| CodigoIva | nvarchar(10) | no |  |
| CompraId | uniqueidentifier | no | FK |
| CostoTotalSinImpuesto | decimal(18,2) | no |  |
| CostoUnitario | decimal(18,6) | no |  |
| Descuento | decimal(18,2) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| FechaEmisionCompra | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| NaturalezaCompra | nvarchar(30) | no |  |
| NombreActivo | nvarchar(200) | sí |  |
| PorcentajeIva | decimal(8,2) | no |  |
| ProductoCodigo | nvarchar(40) | no |  |
| ProductoId | uniqueidentifier | sí | FK |
| ProductoNombre | nvarchar(200) | no |  |
| SerieUbicacionActivo | nvarchar(120) | sí |  |

Relaciones salientes (FK → principal):
- `CompraId` → `Compras(Id)`; N:1, obligatoria, borrado: Cascade.
- `ProductoId` → `Productos(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`CompraId`).
- (`EmpresaId, FechaEmisionCompra, ProductoId`).
- (`ProductoId`).

### Compras

Entidad: `CompraEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AmbienteSri | nvarchar(1) | no |  |
| BodegaId | uniqueidentifier | no | FK |
| ClaveAccesoGenerada | nvarchar(49) | sí |  |
| ClaveAccesoProveedor | nvarchar(49) | sí |  |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Establecimiento | nvarchar(3) | no |  |
| EstadoCompra | nvarchar(20) | no |  |
| EstadoSri | int | sí |  |
| FechaEmision | datetimeoffset | no |  |
| FormaPagoCompra | nvarchar(40) | no |  |
| FormaPagoSriCodigo | nvarchar(2) | no |  |
| Id | uniqueidentifier | no | PK |
| ImporteTotal | decimal(18,2) | no |  |
| MensajeEstado | nvarchar(500) | sí |  |
| NaturalezaCompra | nvarchar(30) | no |  |
| NextRetryAt | datetimeoffset | sí |  |
| NumeroAutorizacion | nvarchar(64) | sí |  |
| Observacion | nvarchar(500) | sí |  |
| ProcessingNode | nvarchar(max) | sí |  |
| ProcessingStartedAt | datetimeoffset | sí |  |
| ProveedorId | uniqueidentifier | no | FK |
| PuntoEmision | nvarchar(3) | no |  |
| RequiereBancarizacion | bit | no |  |
| RetryCount | int | no |  |
| Secuencial | nvarchar(9) | no |  |
| SubtotalIva0 | decimal(18,2) | no |  |
| SubtotalIva15 | decimal(18,2) | no |  |
| SubtotalIva5 | decimal(18,2) | no |  |
| SubtotalIva8 | decimal(18,2) | no |  |
| SustentoTributarioSRI | nvarchar(2) | no |  |
| TipoComprobanteSRI | nvarchar(2) | no |  |
| TipoDocumentoCodigo | nvarchar(2) | no |  |
| TotalDescuento | decimal(18,2) | no |  |
| TotalImpuestos | decimal(18,2) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |
| XmlFirmado | nvarchar(max) | sí |  |
| XmlGenerado | nvarchar(max) | sí |  |

Relaciones salientes (FK → principal):
- `BodegaId` → `Bodegas(Id)`; N:1, obligatoria, borrado: Restrict.
- `ProveedorId` → `Proveedores(PersonaId)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`BodegaId`).
- UQ (`EmpresaId, AmbienteSri, TipoDocumentoCodigo, Establecimiento, PuntoEmision, Secuencial`).
- (`EmpresaId, ClaveAccesoProveedor`).
- (`EmpresaId, EstadoCompra, FechaEmision`).
- (`EmpresaId, ProveedorId, EstadoCompra`).
- (`EmpresaId, ProveedorId, FechaEmision`).
- (`ProveedorId`).

### EstudiosMercadoCompra

Entidad: `EstudioMercadoCompraEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AnalisisEstrategicoIA | nvarchar(max) | no |  |
| Anio | int | no |  |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| Mes | int | no |  |
| SugerenciasCompraJson | nvarchar(max) | no |  |
| TopProductosVendidosJson | nvarchar(max) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |

Índices:
- UQ (`EmpresaId, Anio, Mes`).

### FacturaCompraXmlLogs

Entidad: `FacturaCompraXmlLogEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ClaveAcceso | nvarchar(49) | no |  |
| CodDoc | nvarchar(2) | no |  |
| CompraId | uniqueidentifier | sí | FK |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EstabPuntoEmiSecuencial | nvarchar(17) | no |  |
| EstadoProcesamiento | tinyint | no |  |
| FechaEmision | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| ImporteTotal | decimal(18,4) | no |  |
| RazonSocialEmisor | nvarchar(300) | no |  |
| RucComprador | nvarchar(13) | no |  |
| RucEmisor | nvarchar(13) | no |  |
| TotalDescuento | decimal(18,4) | no |  |
| TotalSinImpuestos | decimal(18,4) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| XmlContenido | nvarchar(max) | no |  |

Relaciones salientes (FK → principal):
- `CompraId` → `Compras(Id)`; N:1, opcional, borrado: SetNull.

Índices:
- (`CompraId`).
- UQ (`EmpresaId, ClaveAcceso`).
- (`EmpresaId, EstadoProcesamiento, FechaEmision`).

### OrdenesCompraBorrador

Entidad: `OrdenCompraBorradorEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BodegaId | uniqueidentifier | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Estado | nvarchar(20) | no |  |
| FechaCreacion | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| ProveedorId | uniqueidentifier | no |  |
| UsuarioCreacionId | uniqueidentifier | no |  |

Índices:
- (`EmpresaId, Estado, FechaCreacion`).

### OrdenesCompraBorradorDetalle

Entidad: `OrdenCompraBorradorDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CantidadSugerida | decimal(18,4) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| OrdenCompraBorradorId | uniqueidentifier | no | FK |
| ProductoId | uniqueidentifier | no | FK |

Relaciones salientes (FK → principal):
- `OrdenCompraBorradorId` → `OrdenesCompraBorrador(Id)`; N:1, obligatoria, borrado: Cascade.
- `ProductoId` → `Productos(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`OrdenCompraBorradorId`).
- (`ProductoId`).

### SriComprobantesRecibidos

Entidad: `SriComprobanteRecibidoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BaseIva0 | decimal(18,4) | no |  |
| BaseIva15 | decimal(18,4) | no |  |
| BaseIva5 | decimal(18,4) | no |  |
| BaseIva8 | decimal(18,4) | no |  |
| ClaveAcceso | nvarchar(49) | no |  |
| CodigoDocumento | nvarchar(2) | no |  |
| CompraId | uniqueidentifier | sí | FK |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EsAnulado | bit | no |  |
| EstadoConciliacion | tinyint | no |  |
| FacturaId | uniqueidentifier | sí | FK |
| FechaEmision | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| IvaTotal | decimal(18,4) | no |  |
| LoteId | uniqueidentifier | no | FK |
| NumeroAutorizacion | nvarchar(49) | sí |  |
| NumeroDocumento | nvarchar(17) | no |  |
| NumeroDocumentoSustento | nvarchar(17) | sí |  |
| ObservacionConciliacion | nvarchar(1000) | sí |  |
| RazonSocialEmisor | nvarchar(300) | no |  |
| RetencionEmitidaId | uniqueidentifier | sí | FK |
| RetencionIvaRecibida | decimal(18,4) | no |  |
| RetencionRentaRecibida | decimal(18,4) | no |  |
| RucEmisor | nvarchar(13) | no |  |
| RucReceptor | nvarchar(13) | no |  |
| TipoDocumento | tinyint | no |  |
| Total | decimal(18,4) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| XmlContenido | nvarchar(max) | sí |  |

Relaciones salientes (FK → principal):
- `CompraId` → `Compras(Id)`; N:1, opcional, borrado: SetNull.
- `FacturaId` → `Facturas(Id)`; N:1, opcional, borrado: SetNull.
- `LoteId` → `SriRecibidoLotes(Id)`; N:1, obligatoria, borrado: Cascade.
- `RetencionEmitidaId` → `ComprobantesRetencion(Id)`; N:1, opcional, borrado: SetNull.

Índices:
- (`CompraId`).
- UQ (`EmpresaId, ClaveAcceso`).
- (`EmpresaId, EstadoConciliacion, FechaEmision`).
- (`FacturaId`).
- (`LoteId`).
- (`RetencionEmitidaId`).

### SriRecibidoLotes

Entidad: `SriRecibidoLoteEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CantidadArchivos | int | no |  |
| ComprobantesProcesados | int | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Errores | int | no |  |
| FechaImportacion | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| NombreArchivo | nvarchar(260) | no |  |
| UsuarioImportacionId | uniqueidentifier | sí |  |

Índices:
- (`EmpresaId, FechaImportacion`).


## 08 · Contabilidad y activos

~~~mermaid
erDiagram
    T0["ActivosFijos"]
    T1["ActivosFijosMovimientos"]
    T3["AsientosContables"]
    T4["AsientosDetalle"]
    T26["CuentasContables"]
    T27["CuentasPorPagar"]
    T57["MemoriasAnalisisFiscal"]
    T62["PagosCxP"]
    T63["PeriodosContables"]
    T16["CompraDetalles"]
    T17["Compras"]
    T73["Proveedores"]
    T16 |o--o| T0 : "CompraDetalleId"
    T0 ||--o{ T1 : "ActivoFijoId"
    T3 ||--o{ T4 : "AsientoContableId"
    T26 ||--o{ T4 : "CuentaContableId"
    T17 |o--o{ T27 : "CompraId"
    T73 ||--o{ T27 : "ProveedorId"
    T26 |o--o{ T62 : "CuentaContableSalidaId"
    T27 ||--o{ T62 : "CuentaPorPagarId"
~~~

### ActivosFijos

Entidad: `ActivoFijoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CategoriaSRI | nvarchar(40) | no |  |
| CodigoActivo | nvarchar(20) | no |  |
| CompraDetalleId | uniqueidentifier | sí | FK |
| CostoInicial | decimal(18,2) | no |  |
| CreatedAt | datetimeoffset | no |  |
| CustodioResponsable | nvarchar(160) | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| EstadoActivo | nvarchar(30) | no |  |
| FechaAdquisicion | datetime2 | no |  |
| Id | uniqueidentifier | no | PK |
| Nombre | nvarchar(160) | no |  |
| PorcentajeDepreciacionAnual | decimal(8,2) | no |  |
| RowVersion | rowversion | no |  |
| SerieMarca | nvarchar(120) | sí |  |
| UbicacionFisica | nvarchar(160) | sí |  |
| UpdatedAt | datetimeoffset | sí |  |
| ValorResidual | decimal(18,2) | no |  |
| VidaUtilAnios | int | no |  |

Relaciones salientes (FK → principal):
- `CompraDetalleId` → `CompraDetalles(Id)`; 1:1, opcional, borrado: Restrict.

Índices:
- UQ (`CompraDetalleId`).
- UQ (`EmpresaId, CodigoActivo`).

### ActivosFijosMovimientos

Entidad: `ActivoFijoMovimientoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ActivoFijoId | uniqueidentifier | no | FK |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Fecha | date | no |  |
| Id | uniqueidentifier | no | PK |
| Importe | decimal(18,2) | no |  |
| Motivo | nvarchar(500) | sí |  |
| Periodo | date | sí |  |
| Tipo | nvarchar(30) | no |  |
| UsuarioId | uniqueidentifier | no |  |

Relaciones salientes (FK → principal):
- `ActivoFijoId` → `ActivosFijos(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`ActivoFijoId`).
- UQ (`EmpresaId, ActivoFijoId, Periodo`).

### AsientosContables

Entidad: `AsientoContableEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Concepto | nvarchar(300) | no |  |
| DocumentoSoporte | nvarchar(49) | sí |  |
| EmpresaId | uniqueidentifier | no |  |
| Estado | nvarchar(20) | no |  |
| FechaContable | datetime2 | no |  |
| Id | uniqueidentifier | no | PK |
| ModuloOrigen | nvarchar(20) | no |  |
| NumeroAsiento | nvarchar(20) | no |  |

Índices:
- UQ (`EmpresaId, NumeroAsiento`).

### AsientosDetalle

Entidad: `AsientoDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AsientoContableId | uniqueidentifier | no | FK |
| CuentaContableId | uniqueidentifier | no | FK |
| Debe | decimal(18,2) | no |  |
| Haber | decimal(18,2) | no |  |
| Id | uniqueidentifier | no | PK |

Relaciones salientes (FK → principal):
- `AsientoContableId` → `AsientosContables(Id)`; N:1, obligatoria, borrado: Cascade.
- `CuentaContableId` → `CuentasContables(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`AsientoContableId`).
- (`CuentaContableId`).

### CuentasContables

Entidad: `CuentaContableEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Codigo | nvarchar(40) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EsAceptable | bit | no |  |
| Id | uniqueidentifier | no | PK |
| Nivel | int | no |  |
| Nombre | nvarchar(180) | no |  |
| SaldoActual | decimal(18,2) | no |  |
| TipoCuenta | nvarchar(20) | no |  |

Índices:
- UQ (`EmpresaId, Codigo`).

### CuentasPorPagar

Entidad: `CuentaPorPagarEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CompraId | uniqueidentifier | sí | FK |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EstadoDeuda | nvarchar(20) | no |  |
| FechaEmision | datetimeoffset | no |  |
| FechaVence | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| MontoOriginal | decimal(18,2) | no |  |
| ProveedorId | uniqueidentifier | no | FK |
| SaldoActual | decimal(18,2) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `CompraId` → `Compras(Id)`; N:1, opcional, borrado: Restrict.
- `ProveedorId` → `Proveedores(PersonaId)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`CompraId`).
- (`EmpresaId, EstadoDeuda, FechaVence`).
- (`EmpresaId, ProveedorId, EstadoDeuda`).
- (`EmpresaId, ProveedorId, FechaVence`).
- (`ProveedorId`).

### MemoriasAnalisisFiscal

Entidad: `MemoriaAnalisisFiscalEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Anio | int | no |  |
| ContextoPrevioUtilizado | nvarchar(500) | no |  |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| Mes | int | no |  |
| RazonamientoIA | nvarchar(max) | no |  |
| ResumenNumericoJson | nvarchar(max) | no |  |
| UpdatedAt | datetimeoffset | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |
| UsuarioModificacionId | uniqueidentifier | sí |  |

Índices:
- (`EmpresaId, Anio, Mes, CreatedAt`).
- UQ (`EmpresaId, Mes, Anio`).

### PagosCxP

Entidad: `PagoCxPEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| CuentaContableSalidaId | uniqueidentifier | sí | FK |
| CuentaPorPagarId | uniqueidentifier | no | FK |
| FechaPago | datetimeoffset | no |  |
| FormaPago | nvarchar(2) | no |  |
| Id | uniqueidentifier | no | PK |
| MontoPagado | decimal(18,2) | no |  |
| NumeroComprobantePago | nvarchar(120) | sí |  |
| ReferenciaTransaccion | nvarchar(100) | sí |  |
| UsuarioCreacionId | uniqueidentifier | no |  |

Relaciones salientes (FK → principal):
- `CuentaContableSalidaId` → `CuentasContables(Id)`; N:1, opcional, borrado: Restrict.
- `CuentaPorPagarId` → `CuentasPorPagar(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`CuentaContableSalidaId`).
- (`CuentaPorPagarId, FechaPago`).

### PeriodosContables

Entidad: `PeriodoContableEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Anio | int | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EstaCerrado | bit | no |  |
| FechaCierre | datetimeoffset | sí |  |
| Id | uniqueidentifier | no | PK |
| Mes | int | no |  |
| UsuarioCierreId | uniqueidentifier | sí |  |

Índices:
- UQ (`EmpresaId, Anio, Mes`).


## 09 · Tesorería y cobranza

~~~mermaid
erDiagram
    T14["CobranzaGestiones"]
    T25["CuentasBancarias"]
    T42["ExtractoBancarioDetalles"]
    T43["ExtractoBancarioHeaders"]
    T58["MovimientosTesoreria"]
    T94["TransaccionesPagosDigitales"]
    T40["EmpresasEmisoras"]
    T49["Facturas"]
    T26["CuentasContables"]
    T3["AsientosContables"]
    T17["Compras"]
    T13["Clientes"]
    T40 ||--o{ T14 : "EmpresaId"
    T49 ||--o{ T14 : "FacturaId"
    T26 ||--o{ T25 : "CuentaContableId"
    T40 ||--o{ T25 : "EmpresaId"
    T43 ||--o{ T42 : "ExtractoHeaderId"
    T58 |o--o{ T42 : "MovimientoTesoreriaId"
    T25 ||--o{ T43 : "CuentaBancariaId"
    T3 |o--o{ T58 : "AsientoContableId"
    T17 |o--o{ T58 : "CompraId"
    T25 ||--o{ T58 : "CuentaBancariaId"
    T40 ||--o{ T58 : "EmpresaId"
    T49 |o--o{ T58 : "FacturaVentaId"
    T13 ||--o{ T94 : "ClienteId"
    T40 ||--o{ T94 : "EmpresaId"
    T49 |o--o{ T94 : "FacturaId"
~~~

### CobranzaGestiones

Entidad: `CobranzaGestionEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Canal | nvarchar(20) | sí |  |
| ClaveIdempotencia | nvarchar(180) | sí |  |
| ClienteId | uniqueidentifier | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Estado | nvarchar(30) | no |  |
| Etapa | nvarchar(30) | sí |  |
| FacturaId | uniqueidentifier | no | FK |
| FechaGestion | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| Observacion | nvarchar(1000) | sí |  |
| PromesaFechaPago | date | sí |  |
| PromesaMonto | decimal(18,2) | sí |  |
| Resultado | nvarchar(1200) | sí |  |
| TipoGestion | nvarchar(30) | no |  |
| UsuarioId | uniqueidentifier | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `FacturaId` → `Facturas(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, ClaveIdempotencia`).
- (`EmpresaId, ClienteId, FechaGestion`).
- (`EmpresaId, FacturaId, FechaGestion`).
- (`FacturaId`).

### CuentasBancarias

Entidad: `CuentaBancariaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Activa | bit | no |  |
| BancoNombre | nvarchar(100) | no |  |
| CuentaContableId | uniqueidentifier | no | FK |
| EmpresaId | uniqueidentifier | no | FK |
| Id | uniqueidentifier | no | PK |
| Moneda | varchar(3) | no |  |
| NumeroCuenta | nvarchar(30) | no |  |
| SaldoConciliado | decimal(18,4) | no |  |
| SaldoContable | decimal(18,4) | no |  |
| TipoCuenta | tinyint | no |  |

Relaciones salientes (FK → principal):
- `CuentaContableId` → `CuentasContables(Id)`; N:1, obligatoria, borrado: Restrict.
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`CuentaContableId`).
- (`EmpresaId, Activa`).
- (`EmpresaId, NumeroCuenta`).

### ExtractoBancarioDetalles

Entidad: `ExtractoBancarioDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ConceptoDescripcion | nvarchar(500) | no |  |
| Conciliado | bit | no |  |
| CuentaBancariaId | uniqueidentifier | no |  |
| EmpresaId | uniqueidentifier | no |  |
| ExtractoHeaderId | uniqueidentifier | no | FK |
| FechaTransaccion | datetime2 | no |  |
| Id | uniqueidentifier | no | PK |
| Monto | decimal(18,4) | no |  |
| MovimientoTesoreriaId | uniqueidentifier | sí | FK |
| NumeroDocumentoRef | nvarchar(50) | no |  |
| TipoMovimiento | tinyint | no |  |

Relaciones salientes (FK → principal):
- `ExtractoHeaderId` → `ExtractoBancarioHeaders(Id)`; N:1, obligatoria, borrado: Cascade.
- `MovimientoTesoreriaId` → `MovimientosTesoreria(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`EmpresaId, CuentaBancariaId, Conciliado, FechaTransaccion`).
- (`EmpresaId, CuentaBancariaId, FechaTransaccion`).
- (`EmpresaId, CuentaBancariaId, NumeroDocumentoRef, Monto`).
- (`ExtractoHeaderId`).
- (`ExtractoHeaderId, Conciliado`).
- (`FechaTransaccion`).
- (`FechaTransaccion, NumeroDocumentoRef`).
- (`MovimientoTesoreriaId`).
- (`NumeroDocumentoRef`).

### ExtractoBancarioHeaders

Entidad: `ExtractoBancarioHeaderEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CuentaBancariaId | uniqueidentifier | no | FK |
| FechaDesde | datetime2 | no |  |
| FechaHasta | datetime2 | no |  |
| FechaImportacion | datetime2 | no |  |
| Id | uniqueidentifier | no | PK |
| NombreArchivoOriginal | nvarchar(255) | no |  |
| Observaciones | nvarchar(1000) | sí |  |
| TotalRegistros | int | no |  |

Relaciones salientes (FK → principal):
- `CuentaBancariaId` → `CuentasBancarias(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`CuentaBancariaId, FechaDesde, FechaHasta`).
- (`FechaImportacion`).

### MovimientosTesoreria

Entidad: `MovimientoTesoreriaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AsientoContableId | uniqueidentifier | sí | FK |
| Beneficiario | nvarchar(200) | no |  |
| CompraId | uniqueidentifier | sí | FK |
| CuentaBancariaId | uniqueidentifier | no | FK |
| EmpresaId | uniqueidentifier | no | FK |
| EstadoConciliacion | tinyint | no |  |
| FacturaVentaId | uniqueidentifier | sí | FK |
| Fecha | datetime2 | no |  |
| Id | uniqueidentifier | no | PK |
| Monto | decimal(18,4) | no |  |
| Tipo | tinyint | no |  |

Relaciones salientes (FK → principal):
- `AsientoContableId` → `AsientosContables(Id)`; N:1, opcional, borrado: Restrict.
- `CompraId` → `Compras(Id)`; N:1, opcional, borrado: Restrict.
- `CuentaBancariaId` → `CuentasBancarias(Id)`; N:1, obligatoria, borrado: Restrict.
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `FacturaVentaId` → `Facturas(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- (`AsientoContableId`).
- (`CompraId`).
- (`CuentaBancariaId, Fecha`).
- (`EmpresaId, CuentaBancariaId, Fecha`).
- (`EmpresaId, EstadoConciliacion, Fecha`).
- (`FacturaVentaId`).

### TransaccionesPagosDigitales

Entidad: `TransaccionPagoDigitalEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| ClienteId | uniqueidentifier | no | FK |
| EmpresaId | uniqueidentifier | no | FK |
| EstadoPago | nvarchar(30) | no |  |
| FacturaId | uniqueidentifier | sí | FK |
| FechaAprobacion | datetimeoffset | sí |  |
| FechaCreacion | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| LinkPagoUrl | nvarchar(500) | sí |  |
| Monto | decimal(18,4) | no |  |
| Pasarela | nvarchar(50) | no |  |
| QrCodeBase64 | nvarchar(max) | sí |  |
| TransactionIdPasarela | nvarchar(100) | no |  |
| UpdatedAt | datetimeoffset | sí |  |

Relaciones salientes (FK → principal):
- `ClienteId` → `Clientes(PersonaId)`; N:1, obligatoria, borrado: Restrict.
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `FacturaId` → `Facturas(Id)`; N:1, opcional, borrado: SetNull.

Índices:
- (`ClienteId`).
- (`EmpresaId, EstadoPago, FechaCreacion`).
- (`EmpresaId, FacturaId`).
- UQ (`EmpresaId, TransactionIdPasarela`).
- (`FacturaId`).


## 10 · Precios

~~~mermaid
erDiagram
    T55["ListaPrecioReglas"]
    T56["ListasPrecio"]
    T71["PromocionPrecioDetalles"]
    T72["PromocionesPrecio"]
    T67["Productos"]
    T40["EmpresasEmisoras"]
    T56 ||--o{ T55 : "ListaPrecioId"
    T67 ||--o{ T55 : "ProductoId"
    T40 ||--o{ T56 : "EmpresaId"
    T67 ||--o{ T71 : "ProductoId"
    T72 ||--o{ T71 : "PromocionId"
    T40 ||--o{ T72 : "EmpresaId"
~~~

### ListaPrecioReglas

Entidad: `ListaPrecioReglaEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CantidadMinima | decimal(18,4) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| ListaPrecioId | uniqueidentifier | no | FK |
| PrecioUnitario | decimal(18,4) | no |  |
| ProductoId | uniqueidentifier | no | FK |

Relaciones salientes (FK → principal):
- `ListaPrecioId` → `ListasPrecio(Id)`; N:1, obligatoria, borrado: Cascade.
- `ProductoId` → `Productos(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- UQ (`EmpresaId, ListaPrecioId, ProductoId, CantidadMinima`).
- (`ListaPrecioId`).
- (`ProductoId`).

### ListasPrecio

Entidad: `ListaPrecioEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(100) | no |  |
| Prioridad | int | no |  |
| SegmentoCliente | nvarchar(60) | sí |  |
| VigenteDesde | date | no |  |
| VigenteHasta | date | sí |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, IsActive, SegmentoCliente, VigenteDesde, VigenteHasta, Prioridad`).

### PromocionPrecioDetalles

Entidad: `PromocionPrecioDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CantidadRequerida | decimal(18,4) | no |  |
| EmpresaId | uniqueidentifier | no |  |
| Id | uniqueidentifier | no | PK |
| ProductoId | uniqueidentifier | no | FK |
| PromocionId | uniqueidentifier | no | FK |

Relaciones salientes (FK → principal):
- `ProductoId` → `Productos(Id)`; N:1, obligatoria, borrado: Restrict.
- `PromocionId` → `PromocionesPrecio(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- UQ (`EmpresaId, PromocionId, ProductoId`).
- (`ProductoId`).
- (`PromocionId`).

### PromocionesPrecio

Entidad: `PromocionPrecioEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| EmpresaId | uniqueidentifier | no | FK |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(120) | no |  |
| SegmentoCliente | nvarchar(60) | sí |  |
| TipoBeneficio | nvarchar(20) | no |  |
| ValorBeneficio | decimal(18,4) | no |  |
| VigenteDesde | datetimeoffset | no |  |
| VigenteHasta | datetimeoffset | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, IsActive, VigenteDesde, VigenteHasta`).


## 11 · Retenciones

~~~mermaid
erDiagram
    T20["ComprobanteRetencionDetalles"]
    T21["ComprobantesRetencion"]
    T17["Compras"]
    T40["EmpresasEmisoras"]
    T73["Proveedores"]
    T21 ||--o{ T20 : "ComprobanteRetencionId"
    T17 |o--o{ T21 : "CompraId"
    T40 ||--o{ T21 : "EmpresaId"
    T73 ||--o{ T21 : "ProveedorId"
~~~

### ComprobanteRetencionDetalles

Entidad: `ComprobanteRetencionDetalleEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| BaseImponible | decimal(18,4) | no |  |
| CodDocSustento | nvarchar(2) | no |  |
| CodigoImpuesto | nvarchar(5) | no |  |
| CodigoRetencionSRI | nvarchar(10) | no |  |
| ComprobanteRetencionId | uniqueidentifier | no | FK |
| FechaEmisionDocSustento | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| NumDocSustento | nvarchar(15) | no |  |
| PorcentajeRetencion | decimal(5,2) | no |  |
| ValorRetenido | decimal(18,4) | no |  |

Relaciones salientes (FK → principal):
- `ComprobanteRetencionId` → `ComprobantesRetencion(Id)`; N:1, obligatoria, borrado: Cascade.

Índices:
- (`ComprobanteRetencionId, CodigoImpuesto, CodigoRetencionSRI`).

### ComprobantesRetencion

Entidad: `ComprobanteRetencionEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AmbienteSRI | tinyint | no |  |
| ClaveAcceso | nvarchar(49) | sí |  |
| CompraId | uniqueidentifier | sí | FK |
| CreatedAt | datetimeoffset | no |  |
| EmpresaId | uniqueidentifier | no | FK |
| Establecimiento | nvarchar(3) | no |  |
| EstadoSRI | nvarchar(30) | no |  |
| FechaAutorizacion | datetimeoffset | sí |  |
| FechaEmision | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| MensajeErrorSRI | nvarchar(max) | sí |  |
| NumeroAutorizacion | nvarchar(49) | sí |  |
| ParteRelacionada | bit | no |  |
| ProveedorId | uniqueidentifier | no | FK |
| PuntoEmision | nvarchar(3) | no |  |
| Secuencial | nvarchar(9) | no |  |
| TotalRetenido | decimal(18,4) | no |  |
| UpdatedAt | datetimeoffset | sí |  |

Relaciones salientes (FK → principal):
- `CompraId` → `Compras(Id)`; N:1, opcional, borrado: Restrict.
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.
- `ProveedorId` → `Proveedores(PersonaId)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`CompraId`).
- UQ (`EmpresaId, AmbienteSRI, Establecimiento, PuntoEmision, Secuencial`).
- UQ (`EmpresaId, ClaveAcceso`).
- (`EmpresaId, EstadoSRI`).
- (`EmpresaId, EstadoSRI, FechaEmision`).
- (`EmpresaId, ProveedorId, FechaEmision`).
- (`ProveedorId`).


## 12 · Catálogos

~~~mermaid
erDiagram
    T10["CatalogoItems"]
    T11["Catalogos"]
    T11 ||--o{ T10 : "CatalogoId"
    T10 |o--o{ T10 : "ParentItemId"
~~~

### CatalogoItems

Entidad: `CatalogoItemEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CatalogoId | uniqueidentifier | no | FK |
| Codigo | nvarchar(80) | no |  |
| Descripcion | nvarchar(250) | sí |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(120) | no |  |
| Orden | int | no |  |
| ParentItemId | uniqueidentifier | sí | FK |

Relaciones salientes (FK → principal):
- `CatalogoId` → `Catalogos(Id)`; N:1, obligatoria, borrado: Cascade.
- `ParentItemId` → `CatalogoItems(Id)`; N:1, opcional, borrado: Restrict.

Índices:
- UQ (`CatalogoId, Codigo`).
- (`ParentItemId`).

### Catalogos

Entidad: `CatalogoEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Codigo | nvarchar(80) | no |  |
| Descripcion | nvarchar(250) | sí |  |
| Id | uniqueidentifier | no | PK |
| IsActive | bit | no |  |
| Nombre | nvarchar(120) | no |  |

Índices:
- UQ (`Codigo`).


## 13 · Catálogos y estados SRI

~~~mermaid
erDiagram
    T89["SriCatalogoErrores"]
    T91["SriEstadosComprobante"]
    T92["SriHistorialEstadosComprobante"]
    T91 |o--o{ T92 : "EstadoAnteriorId"
    T91 ||--o{ T92 : "EstadoNuevoId"
~~~

### SriCatalogoErrores

Entidad: `SriCatalogoErrorEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CodigoSri | varchar(10) | no |  |
| Id | int | no | PK |
| MensajeSri | nvarchar(300) | no |  |
| SolucionSugerida | nvarchar(500) | no |  |
| TipoError | varchar(30) | no |  |

Índices:
- UQ (`CodigoSri`).

### SriEstadosComprobante

Entidad: `SriEstadoComprobanteEntity`. PK: `Id`. Filtro global EF: no.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| Codigo | varchar(20) | no |  |
| Descripcion | nvarchar(300) | no |  |
| EsEditable | bit | no |  |
| EsEstadoFinal | bit | no |  |
| Id | int | no | PK |
| Nombre | nvarchar(100) | no |  |
| RequiereConsultaAutorizacion | bit | no |  |
| RequiereReenvioRecepcion | bit | no |  |

Índices:
- UQ (`Codigo`).

### SriHistorialEstadosComprobante

Entidad: `SriHistorialEstadoComprobanteEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| CodigoErrorSri | varchar(10) | sí |  |
| ComprobanteId | uniqueidentifier | no |  |
| EmpresaId | uniqueidentifier | no |  |
| EstadoAnteriorId | int | sí | FK |
| EstadoNuevoId | int | no | FK |
| FechaTransaccion | datetimeoffset | no |  |
| Id | uniqueidentifier | no | PK |
| MensajeRespuesta | nvarchar(1000) | sí |  |
| TipoDocumentoId | varchar(10) | no |  |
| UsuarioId | uniqueidentifier | sí |  |
| WorkerNode | nvarchar(120) | sí |  |

Relaciones salientes (FK → principal):
- `EstadoAnteriorId` → `SriEstadosComprobante(Id)`; N:1, opcional, borrado: Restrict.
- `EstadoNuevoId` → `SriEstadosComprobante(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, ComprobanteId, FechaTransaccion`).
- (`EmpresaId, EstadoNuevoId, FechaTransaccion`).
- (`EstadoAnteriorId`).
- (`EstadoNuevoId`).


## 14 · Documentos

~~~mermaid
erDiagram
    T28["DocumentosAdjuntos"]
    T40["EmpresasEmisoras"]
    T40 ||--o{ T28 : "EmpresaId"
~~~

### DocumentosAdjuntos

Entidad: `DocumentoAdjuntoEntity`. PK: `Id`. Filtro global EF: sí.

| Columna | Tipo SQL | Nulo | Claves |
|---|---|---|---|
| AlgoritmoCifrado | varchar(30) | sí |  |
| ContentType | varchar(100) | no |  |
| CreadoPorUsuarioId | uniqueidentifier | sí |  |
| EmpresaId | uniqueidentifier | no | FK |
| EntidadId | uniqueidentifier | no |  |
| EntidadTipo | varchar(50) | no |  |
| EsActivo | bit | no |  |
| EsCifrado | bit | no |  |
| FechaCreacion | datetimeoffset | no |  |
| HashSHA256 | varchar(64) | no |  |
| Id | uniqueidentifier | no | PK |
| Modulo | varchar(30) | no |  |
| NombreArchivo | nvarchar(260) | no |  |
| Origen | varchar(30) | no |  |
| RutaStorage | nvarchar(500) | no |  |
| TamanoBytes | bigint | no |  |
| TipoAdjunto | varchar(40) | no |  |
| Version | int | no |  |

Relaciones salientes (FK → principal):
- `EmpresaId` → `EmpresasEmisoras(Id)`; N:1, obligatoria, borrado: Restrict.

Índices:
- (`EmpresaId, EntidadTipo, EntidadId`).
- (`EmpresaId, Modulo, TipoAdjunto, FechaCreacion`).

