using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using TestDeIa.Infrastructure.Persistence;

// Metadata only: constructing the SQL Server model does not open a connection.
using var db = new DesignTimeDbContextFactory().CreateDbContext([]);
var entities = db.Model.GetEntityTypes().Where(e => e.GetTableName() != null)
    .OrderBy(e => e.GetTableName(), StringComparer.Ordinal).ThenBy(e => e.Name).ToArray();
var groups = entities.GroupBy(e => Module(e.GetTableName()!)).OrderBy(g => g.Key).ToArray();
var names = entities.Select((e, i) => (e, id: "T" + i)).ToDictionary(x => x.e, x => x.id);
var sb = new StringBuilder();
void Line(string value = "") => sb.AppendLine(value);
string Table(IEntityType e) => (e.GetSchema() is { } schema ? schema + "." : "") + e.GetTableName();
string Props(IEnumerable<IProperty> p) => string.Join(", ", p.Select(x => x.Name));
string Escape(string s) => s.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
Line("# Modelo entidad–relación de EasyMarket Systems");
Line();
Line("Generado desde el modelo EF Core del proveedor SQL Server. No se conecta a la base ni lee datos. Describe el modelo de la aplicación, no certifica que el servidor tenga todas las migraciones aplicadas.");
Line();
Line($"**{entities.Length} entidades mapeadas**, **{entities.Select(e => (e.GetSchema(), e.GetTableName())).Distinct().Count()} tablas**, **{entities.Sum(e => e.GetForeignKeys().Count())} relaciones FK**, **{entities.Sum(e => e.GetIndexes().Count())} índices**.");
Line();
Line("## Guía de lectura");
Line();
Line("PK = clave primaria; FK = clave foránea; UQ = índice único. En los diagramas, la entidad izquierda es la principal y la derecha la dependiente. Una FK opcional permite cero o un principal; una FK única limita la dependiente a una. Las relaciones corresponden al modelo EF, no a referencias de negocio sin FK declarada.");
Line();
Line("El agrupamiento es orientativo por nombre de tabla. Una referencia a otra sección aparece también en el diagrama. Los filtros EF pueden depender de relaciones y del contexto; su presencia no reemplaza una auditoría de aislamiento.");
Line();
Line("### Por dónde empezar");
Line();
Line("- EmpresasEmisoras representa la empresa operativa. SecurityUserEmpresas vincula usuarios con empresas; SecurityUserRoles y SecurityRolPermisos enlazan usuarios, roles y permisos.");
Line("- Facturas y FacturaDetalles representan la venta y sus líneas; Compras y CompraDetalles hacen lo propio para compras. KardexMovimientos registra movimientos de inventario.");
Line("- AsientosContables y AsientosDetalle organizan los asientos; CuentasContables es el catálogo contable. SaasSuscripciones pertenece al ámbito de suscripciones.");
Line("- EmpresaId identifica el ámbito de empresa en muchas tablas, pero no toda columna terminada en Id es una FK. Consulte las relaciones declaradas de cada tabla.");
Line();
Line("| Módulo | Entidades |");
Line("|---|---:|");
foreach (var g in groups) Line($"| {g.Key} | {g.Count()} |");
foreach (var group in groups)
{
    Line(); Line($"## {group.Key}"); Line();
    var fks = group.SelectMany(e => e.GetForeignKeys()).Where(f => names.ContainsKey(f.PrincipalEntityType)).ToArray();
    if (fks.Length > 0)
    {
        Line("~~~mermaid"); Line("erDiagram");
        foreach (var e in group.Concat(fks.Select(f => f.PrincipalEntityType)).Distinct())
            Line($"    {names[e]}[\"{Table(e)}\"]");
        foreach (var fk in fks)
        {
            var parent = fk.IsRequired ? "||" : "|o";
            var child = fk.IsUnique ? "o|" : "o{";
            Line($"    {names[fk.PrincipalEntityType]} {parent}--{child} {names[fk.DeclaringEntityType]} : \"{Props(fk.Properties)}\"");
        }
        Line("~~~"); Line();
    }
    foreach (var e in group)
    {
        var table = StoreObjectIdentifier.Table(e.GetTableName()!, e.GetSchema());
        Line($"### {Table(e)}"); Line();
        Line($"Entidad: `{e.ClrType.Name}`. PK: `{(e.FindPrimaryKey() is { } pk ? Props(pk.Properties) : "sin PK")}`. Filtro global EF: {(e.GetDeclaredQueryFilters().Any() ? "sí" : "no")}.");
        Line();
        Line("| Columna | Tipo SQL | Nulo | Claves |");
        Line("|---|---|---|---|");
        foreach (var p in e.GetProperties().OrderBy(p => p.GetColumnName(table), StringComparer.Ordinal))
        {
            var tags = new List<string>();
            if (e.FindPrimaryKey()?.Properties.Contains(p) == true) tags.Add("PK");
            if (e.GetForeignKeys().Any(f => f.Properties.Contains(p))) tags.Add("FK");
            Line($"| {Escape(p.GetColumnName(table) ?? p.Name)} | {Escape(p.GetColumnType() ?? p.ClrType.Name)} | {(p.IsNullable ? "sí" : "no")} | {string.Join(", ", tags)} |");
        }
        var relations = e.GetForeignKeys().ToArray();
        if (relations.Length > 0)
        {
            Line(); Line("Relaciones salientes (FK → principal):");
            foreach (var fk in relations.OrderBy(f => Props(f.Properties), StringComparer.Ordinal))
                Line($"- `{Props(fk.Properties)}` → `{Table(fk.PrincipalEntityType)}({Props(fk.PrincipalKey.Properties)})`; {(fk.IsUnique ? "1:1" : "N:1")}, {(fk.IsRequired ? "obligatoria" : "opcional")}, borrado: {fk.DeleteBehavior}.");
        }
        var indexes = e.GetIndexes().ToArray();
        if (indexes.Length > 0)
        {
            Line(); Line("Índices:");
            foreach (var index in indexes.OrderBy(i => Props(i.Properties), StringComparer.Ordinal))
                Line($"- {(index.IsUnique ? "UQ " : "")}(`{Props(index.Properties)}`).");
        }
        Line();
    }
}
var output = args.Length > 0 ? args[0] : "docs/modelo-entidad-relacion.md";
File.WriteAllText(output, sb.ToString(), new UTF8Encoding(false));
Console.WriteLine($"Reporte generado: {output} ({entities.Length} entidades, {groups.Length} módulos).");

static string Module(string t)
{
    bool Starts(params string[] prefixes) => prefixes.Any(p => t.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    if (Starts("Security", "EmpresaSupervisor", "ContextualPin", "Auditoria", "ApiKey", "Webhook")) return "01 · Seguridad e integraciones";
    if (Starts("Saas")) return "02 · SaaS y suscripciones";
    if (Starts("Geo", "Persona", "EmpresaCliente", "Cliente", "Proveedor", "Empleado")) return "03 · Contactos y geografía";
    if (Starts("Empresa", "Certificado", "PortalCliente", "WhatsApp", "TransaccionPago")) return "04 · Empresa y configuración";
    if (Starts("Producto", "Bodega", "Kardex", "Conteo", "Transferencia", "MovimientoInventario")) return "05 · Inventario";
    if (Starts("FacturaCompraXml")) return "07 · Compras y XML recibidos";
    if (Starts("Factura", "Proforma", "Caja", "Numeracion", "NotaCredito", "SaldoFavor", "ColaProcesamiento", "ComprobanteCabecera", "ComprobanteDetalle")) return "06 · Ventas, caja y emisión";
    if (Starts("Compra", "OrdenCompra", "OrdenesCompra", "SriRecibido", "SriComprobanteRecibido", "SriComprobantesRecibidos", "EstudioMercado", "EstudiosMercado")) return "07 · Compras y XML recibidos";
    if (Starts("CuentaPorPagar", "CuentasPorPagar", "PagoCxP", "PagosCxP", "CuentaContable", "CuentasContables", "PeriodoContable", "PeriodosContables", "Asiento", "ActivoFijo", "ActivosFijos", "MemoriaAnalisisFiscal", "MemoriasAnalisisFiscal")) return "08 · Contabilidad y activos";
    if (Starts("CuentaBancaria", "CuentasBancarias", "ExtractoBancario", "MovimientoTesoreria", "MovimientosTesoreria", "Cobranza", "TransaccionPago", "TransaccionesPagos")) return "09 · Tesorería y cobranza";
    if (Starts("ListaPrecio", "ListasPrecio", "PromocionPrecio", "PromocionesPrecio")) return "10 · Precios";
    if (Starts("ComprobanteRetencion", "ComprobantesRetencion", "Retencion")) return "11 · Retenciones";
    if (Starts("Catalogo")) return "12 · Catálogos";
    if (Starts("SriCatalogo", "SriEstados", "SriHistorial")) return "13 · Catálogos y estados SRI";
    if (Starts("DocumentosAdjuntos")) return "14 · Documentos";
    return "15 · Otros";
}
