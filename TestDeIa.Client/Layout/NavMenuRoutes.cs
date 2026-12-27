namespace TestDeIa.Client.Layout;

// One source of truth for menu selection, including routes nested under a menu page.
public static class NavMenuRoutes
{
    private static readonly (string Path, string Group)[] Routes =
    [
        ("saas/dashboard", "saas"), ("saas/consumo", "saas"), ("saas/solicitudes-pago", "saas"),
        ("personas", "comercial"), ("clientes", "comercial"), ("proformas", "comercial"),
        ("empleados", "comercial"), ("proveedores", "comercial"),
        ("facturacion/pos", "operaciones"), ("caja/control", "operaciones"),
        ("inventario/productos", "inventario"), ("inventario/consulta", "inventario"),
        ("inventario/bodegas", "inventario"), ("inventario/transferencias", "inventario"),
        ("inventario/activos-fijos", "inventario"), ("inventario/reposicion", "inventario"),
        ("inventario/conteo-ciclico", "inventario"), ("inventario/stock", "inventario"), ("inventario", "inventario"),
        ("compras/registrar", "compras"), ("compras/sri-recibidos", "compras"),
        ("compras/liquidaciones", "compras"), ("retenciones", "compras"),
        ("retenciones/aplicar", "compras"), ("compras/cuentas-por-pagar", "compras"),
        ("cobranza", "compras"), ("compras/estudio-mercado", "compras"),
        ("compras/reporte-fisico-financiero", "compras"),
        ("contabilidad/plan-cuentas", "contabilidad"), ("contabilidad/registro-asiento", "contabilidad"),
        ("contabilidad/libro-diario", "contabilidad"), ("contabilidad/libro-mayor", "contabilidad"),
        ("contabilidad/balance-general", "contabilidad"), ("contabilidad/estado-resultados", "contabilidad"),
        ("contabilidad/cierre-periodo", "contabilidad"), ("tesoreria/cuentas-bancarias", "contabilidad"),
        ("financiero/reportes/iva", "contabilidad"), ("financiero/preliquidacion-sri", "contabilidad"),
        ("facturacion/comisiones", "contabilidad"), ("facturacion/monitor", "sri"),
        ("reporteria/ventas", "reporteria"), ("reporteria/compras-ventas", "reporteria"),
        ("reporteria/analitica-predictiva", "reporteria"),
        ("usuarios", "seguridad"), ("seguridad/roles", "seguridad"), ("seguridad/auditoria", "seguridad"),
        ("seguridad/auditoria-forense", "seguridad"),
        ("seguridad/pines-contextuales", "seguridad"),
        ("empresa", "configuracion"), ("empresa/certificados", "configuracion"),
        ("empresa/numeracion", "configuracion"), ("empresa/correo-smtp", "configuracion"),
        ("empresa/whatsapp", "configuracion"), ("configuracion/planes-suscripcion", "configuracion"),
        ("configuracion/integraciones-api", "configuracion"), ("catalogos", "configuracion"),
        ("configuracion/precios", "configuracion"), ("sri/catalogo-errores", "configuracion")
    ];

    public static string? MatchPath(string relativePath) => Routes
        .Where(route => IsPathMatch(relativePath, route.Path))
        .OrderByDescending(route => route.Path.Length)
        .Select(route => route.Path)
        .FirstOrDefault();

    public static string? GroupFor(string relativePath)
    {
        var path = MatchPath(relativePath);
        return path is null ? null : Routes.First(route => route.Path == path).Group;
    }

    private static bool IsPathMatch(string relativePath, string path)
    {
        var normalized = relativePath.Split('?', '#')[0].Trim('/');
        return normalized.Equals(path, StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase);
    }
}
