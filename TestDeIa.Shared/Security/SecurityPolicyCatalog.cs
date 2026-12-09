namespace TestDeIa.Shared.Security;

public static class SecurityPolicyCatalog
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> Policies =
        new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [SecurityPolicyNames.DashboardView] = [SecurityPermissions.DashboardView],
            [SecurityPolicyNames.ComercialAccess] =
            [
                SecurityPermissions.PersonasView,
                SecurityPermissions.ClientesView,
                SecurityPermissions.EmpleadosView,
                SecurityPermissions.ProveedoresView,
                SecurityPermissions.PosFacturar
            ],
            [SecurityPolicyNames.OperacionesAccess] =
            [
                SecurityPermissions.InventarioView,
                SecurityPermissions.InventarioStockConsultar,
                SecurityPermissions.InventarioProductos,
                SecurityPermissions.InventarioAjustar,
                SecurityPermissions.ComprasRegistrar,
                SecurityPermissions.ComprasLiquidaciones,
                SecurityPermissions.ComprasCuentasPorPagar,
                SecurityPermissions.ComprasEstudioMercado,
                SecurityPermissions.PosFacturar,
                SecurityPermissions.CajaOperar
            ],
            [SecurityPolicyNames.ConfiguracionAccess] =
            [
                SecurityPermissions.EmpresaConfigurar,
                SecurityPermissions.CatalogosAdministrar,
                SecurityPermissions.FacturacionMonitor,
                SecurityPermissions.FinancieroIva
            ],
            [SecurityPolicyNames.PersonasView] = [SecurityPermissions.PersonasView],
            [SecurityPolicyNames.ClientesView] = [SecurityPermissions.ClientesView],
            [SecurityPolicyNames.EmpleadosView] = [SecurityPermissions.EmpleadosView],
            [SecurityPolicyNames.ProveedoresView] = [SecurityPermissions.ProveedoresView],
            [SecurityPolicyNames.InventarioView] = [SecurityPermissions.InventarioView],
            [SecurityPolicyNames.InventarioStockConsultar] = [SecurityPermissions.InventarioStockConsultar],
            [SecurityPolicyNames.MenuInventarioAccess] =
            [
                SecurityPermissions.InventarioView,
                SecurityPermissions.InventarioStockConsultar,
                SecurityPermissions.InventarioProductos,
                SecurityPermissions.InventarioAjustar,
                SecurityPermissions.InventarioBodegas
            ],
            [SecurityPolicyNames.InventarioManage] =
            [
                SecurityPermissions.InventarioProductos,
                SecurityPermissions.InventarioAjustar,
                SecurityPermissions.InventarioBodegas
            ],
            [SecurityPolicyNames.ComprasRegistrar] = [SecurityPermissions.ComprasRegistrar],
            [SecurityPolicyNames.ComprasLiquidaciones] = [SecurityPermissions.ComprasLiquidaciones],
            [SecurityPolicyNames.ComprasCuentasPorPagar] = [SecurityPermissions.ComprasCuentasPorPagar],
            [SecurityPolicyNames.ComprasEstudioMercado] = [SecurityPermissions.ComprasEstudioMercado],
            [SecurityPolicyNames.PosFacturar] = [SecurityPermissions.PosFacturar],
            [SecurityPolicyNames.ProformasConsultar] = [SecurityPermissions.ProformasConsultar],
            [SecurityPolicyNames.ProformasCrear] = [SecurityPermissions.ProformasCrear],
            [SecurityPolicyNames.ProformasEditar] = [SecurityPermissions.ProformasEditar],
            [SecurityPolicyNames.ProformasAnular] = [SecurityPermissions.ProformasAnular],
            [SecurityPolicyNames.ProformasManage] =
            [
                SecurityPermissions.ProformasConsultar,
                SecurityPermissions.ProformasCrear,
                SecurityPermissions.ProformasEditar
            ],
            [SecurityPolicyNames.ProformasConvertir] = [SecurityPermissions.ProformasConvertir],
            [SecurityPolicyNames.FacturacionMonitor] = [SecurityPermissions.FacturacionMonitor],
            [SecurityPolicyNames.EmpresaConfigurar] = [SecurityPermissions.EmpresaConfigurar],
            [SecurityPolicyNames.CatalogosAdministrar] = [SecurityPermissions.CatalogosAdministrar],
            [SecurityPolicyNames.FinancieroIva] = [SecurityPermissions.FinancieroIva],
            [SecurityPolicyNames.UsuariosAdministrar] = [SecurityPermissions.SeguridadUsuarios],
            [SecurityPolicyNames.CajaOperar] = [SecurityPermissions.CajaOperar],
            [SecurityPolicyNames.ReporteriaVentas] = [SecurityPermissions.ReporteriaVentas],
            [SecurityPolicyNames.ContabilidadConsolidada] = [SecurityPermissions.ContabilidadConsolidada],
            [SecurityPolicyNames.SeguridadAprobarAcciones] = [SecurityPermissions.SeguridadAprobarAcciones],
            [SecurityPolicyNames.AuditoriaForenseConsultar] = [SecurityPermissions.AuditoriaForenseConsultar],
            [SecurityPolicyNames.MenuComercialAccess] =
            [
                SecurityPermissions.PersonasView,
                SecurityPermissions.ClientesView,
                SecurityPermissions.EmpleadosView,
                SecurityPermissions.ProveedoresView,
                SecurityPermissions.PosFacturar
            ],
            [SecurityPolicyNames.MenuVentasCajaAccess] =
            [
                SecurityPermissions.PosFacturar,
                SecurityPermissions.CajaOperar
            ],
            [SecurityPolicyNames.MenuComprasAccess] =
            [
                SecurityPermissions.ComprasRegistrar,
                SecurityPermissions.ComprasLiquidaciones,
                SecurityPermissions.ComprasCuentasPorPagar,
                SecurityPermissions.ComprasEstudioMercado
            ],
            [SecurityPolicyNames.MenuFinanzasAccess] =
            [
                SecurityPermissions.EmpresaConfigurar,
                SecurityPermissions.FinancieroIva
            ],
            [SecurityPolicyNames.MenuConfiguracionAccess] =
            [
                SecurityPermissions.EmpresaConfigurar,
                SecurityPermissions.CatalogosAdministrar
            ]
        };
}
