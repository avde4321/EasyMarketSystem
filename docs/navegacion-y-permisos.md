# Navegación y permisos

La navegación se organiza por tarea. No se cambiaron rutas ni se eliminaron o debilitaron los
`AuthorizeView` existentes en `NavMenu.razor`; los dos controles de Usuarios/Auditoría se movieron
juntos a Seguridad, manteniendo sus políticas. Se añadieron políticas de visibilidad para que un
grupo aparezca solo cuando el usuario tenga al menos un permiso de alguno de sus enlaces. Las
políticas de grupos usan la regla OR y los enlaces conservan su política/rol específico.

| Grupo visible | Enlaces principales | Permiso que habilita cada enlace |
| --- | --- | --- |
| Administración SaaS | Dashboard, consumo, solicitudes de pago | Rol `SuperAdministrador` |
| Inicio | Dashboard | `DashboardView` |
| Relaciones comerciales | Personas, clientes, proformas, empleados, proveedores | `PersonasView`, `ClientesView`, `PosFacturar`, `EmpleadosView`, `ProveedoresView`, respectivamente |
| Ventas y caja | POS, control de caja | `PosFacturar`, `CajaOperar` |
| Inventario y bodegas | Productos, inventario, bodegas, transferencias, activos fijos | `InventarioView` |
| Compras | Compras, liquidaciones, retenciones, cuentas por pagar, estudio y reporte | Permiso específico de cada enlace: `ComprasRegistrar`, `ComprasLiquidaciones`, `ComprasCuentasPorPagar` o `ComprasEstudioMercado` |
| Contabilidad y finanzas | Contabilidad, tesorería, IVA, comisiones | `EmpresaConfigurar`, `FinancieroIva` o rol `AdministradoresEmpresa`, según el enlace |
| Facturación electrónica | Monitor de comprobantes | `FacturacionMonitor` |
| Reportería | Reportes de ventas y consolidado | `ReporteriaVentas` |
| Seguridad | Usuarios y auditoría | `UsuariosAdministrar` |
| Configuración | Empresa, planes, secuenciales, certificados, SMTP/WhatsApp y catálogos | `EmpresaConfigurar` o `CatalogosAdministrar`, según el enlace |

## Proveedores y compras

Proveedores permanece en **Relaciones comerciales**. Su acceso usa `ProveedoresView`, independiente
de `ComprasRegistrar`: un usuario autorizado para consultar proveedores, pero no para registrar
compras, debe seguir viendo el enlace. La sección Compras usa una política OR formada solo por los
permisos de sus enlaces, por lo que un usuario de POS o inventario no ve una sección Compras vacía.

La página de proveedores y `ProveedoresController` ahora exigen la misma política `ProveedoresView`.
Así la navegación, la pantalla y los endpoints coinciden en el permiso definido, sin cambiar las
rutas `proveedores` ni `api/Proveedores`.

La sección Seguridad es independiente de Configuración. Así, un usuario que solo tenga
`UsuariosAdministrar` ve sus enlaces autorizados, sin ampliar con ese permiso el acceso a pantallas
financieras protegidas por `ConfiguracionAccess`.

## Comprobaciones

- Los enlaces de POS, inventario, compras, contabilidad, SRI y configuración conservan sus
  `AuthorizeView` internos; las nuevas comprobaciones solo controlan si se muestra el encabezado
  del grupo.
- Se añadieron pruebas de matriz para usuarios con permisos aislados de proveedores, compras,
  inventario, POS y SRI.
- Los estilos e iconos existentes no se modificaron; solo cambió el texto de “Comercial” a
  “Relaciones comerciales” y se añadió el grupo Seguridad con iconos basados en `currentColor`.
