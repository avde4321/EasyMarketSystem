// Wrap query-only groups. Operational search fields in POS and purchase editors are deliberately excluded.
const fs = require('node:fs');
const dir = 'TestDeIa.Client/Pages/';
const month = 'new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)';
const today = 'DateTime.Today';
const str = name => [name, 'string.Empty', 'text'];
const nullable = name => [name, 'null', 'value'];
const val = (name, initial) => [name, initial, 'value'];
const group = (cls, fields, reload = '', index = 0) => ({cls, fields, reload, index});
const toolbar = (fields, reload = '', index = 0) => group('table-toolbar', fields, reload, index);
const specs = {
  AuditoriaSeguridad: [toolbar([str('searchTerm')], 'SearchAsync')],
  Clientes: [toolbar([str('searchTerm')], 'SearchAsync')],
  Empleados: [toolbar([str('searchTerm')], 'SearchAsync')],
  Personas: [toolbar([str('searchTerm')], 'SearchAsync')],
  Proveedores: [toolbar([str('searchTerm')], 'SearchAsync')],
  Usuarios: [toolbar([str('searchTerm')], 'SearchAsync')],
  Empresa: [toolbar([str('searchTerm')], 'SearchAsync')],
  ProductoMantenimiento: [toolbar([str('searchTerm')], 'SearchAsync')],
  Cobranza: [toolbar([str('search')], 'LoadAsync')],
  CertificadosDigitales: [toolbar([str('searchTerm'), nullable('selectedEmpresaId'), val('soloAlertas','false')], 'SearchAsync')],
  ComprobantesMonitor: [toolbar([str('searchTerm'),str('tipoDocumentoFiltro'),str('estadoSriFiltro'),val('fechaDesde',month),val('fechaHasta','DateTime.Now')], 'SearchAsync')],
  CuentasPorPagar: [toolbar([str('searchTerm'),str('selectedProveedorIdString')], 'SearchAsync')],
  Inventario: [toolbar([str('searchTerm')], 'SearchProductsAsync'), toolbar([str('kardexSearchTerm'),str('selectedKardexBodegaIdString')], '', 1)],
  InventarioConsulta: [toolbar([str('searchTerm')], 'SearchAsync')],
  InventarioStockBodegas: [group('stock-branch-filters',[str('selectedBodegaIdString'),str('searchTerm')],'SearchAsync')],
  LibroDiario: [group('financial-filters',[val('desde',month),val('hasta',today)],'LoadAsync')],
  LibroMayor: [group('financial-filters',[val('desde',month),val('hasta',today)],'LoadMayorAsync')],
  ReporteVentas: [toolbar([val('fechaInicio','DateTime.Today.AddMonths(-3).AddDays(1)'),val('fechaFin',today)],'LoadAsync')],
  ReporteComprasVentas: [group('consolidated-filters',[val('fechaInicio',month),val('fechaFin',today)],'ConsultarAsync')],
  SaasConsumo: [group('consumption-filters',[str('term')],'SearchAsync')],
  SaasSolicitudesPago: [group('admin-payment-filters',[str('term'),val('state','"Pendiente"'),nullable('from'),nullable('until')],'SearchAsync')],
  SriCatalogoErrores: [toolbar([str('searchTerm')],'LoadAsync')],
  ProformasIndex: [group('filter-card',[str('searchTerm')],'LoadAsync')],
  XmlComprasIndex: [group('filter-card',[str('filter')],'LoadAsync')],
  ConciliacionBancaria: [group('filter-card',[val('fechaDesde','DateTime.Today.AddDays(-30)'),val('fechaHasta',today),str('tipoMovimiento'),str('searchTerm')],'LoadAsync')],
  ActivosFijos: [group('activo-filter-grid',[nullable('categoriaFilter'),str('custodioFilter'),nullable('estadoFilter')],'LoadAsync')],
  AuditoriaForense: [group('audit-filter-form',[str('actionFilter'),str('entityFilter'),str('documentFilter'),str('userFilter'),str('detailFilter'),nullable('fromDate'),nullable('toDate')],'ApplyFiltersAsync')],
  AnaliticaPredictiva: [group('predictive-filters',[val('mesesHistoricos','12')],'ConsultarAsync')],
  EstudioMercado: [group('market-filter-grid',[val('selectedMes','DateTime.Now.Month'),val('selectedAnio','DateTime.Now.Year')],'ConsultarAsync')],
  ReportesIva: [group('iva-filter-grid',[val('selectedMes','DateTime.Now.Month'),val('selectedAnio','DateTime.Now.Year'),str('puntoEmisionFiltro'),str('cajeroFiltro')],'ConsultarAsync')],
  ReporteComprasFisicoFinanciero: [group('report-filter-grid',[val('fechaInicio',month),val('fechaFin',today),str('naturalezaSeleccionada')],'ConsultarAsync')],
  PreliquidacionSri: [group('filter-card',[val('month','DateTime.Now.Month'),val('year','DateTime.Now.Year')],'LoadAsync')],
  LiquidacionComisiones: [group('commissions-filter-grid',[val('desde','new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1)'),val('hasta','DateOnly.FromDateTime(DateTime.Today)'),nullable('operadorId')],'ConsultarAsync')],
  RetencionesIndex: [group('filter-card',[str('searchTerm')],'LoadAsync')],
  RetencionesAplicar: [group('withholding-filter',[str('term')],'SearchAsync')],
  SriRecibidos: [group('filter-card',[nullable('selectedStatus')],'LoadAsync')],
  TransferenciasInventario: [group('filter-grid',[str('estadoFiltro'),str('origenFiltro'),str('destinoFiltro')],'LoadTransferenciasAsync')],
  Catalogos: [toolbar([str('catalogSearchTerm')]), toolbar([str('itemSearchTerm')], '', 1)],
  EmpresaWhatsAppConfiguracion: [group('whatsapp-query-tools',[str('searchTerm')],'CargarAsync')],
  SugerenciasReposicion: [group('replenishment-filters',[str('warehouseId'),str('supplierId'),val('days','30'),val('includeAll','false')],'LoadAsync')],
};
function matchingBlock(s, cls, index) {
  const tags=/<\/?(?:div|section|form)\b[^>]*>/g; let m, hits=[];
  while((m=tags.exec(s))) {
    if(!m[0].startsWith('</') && new RegExp(`class="[^"]*\\b${cls}\\b[^"]*"`).test(m[0])) hits.push(m);
  }
  if(!hits[index]) return null;
  const first=hits[index], name=first[0].match(/^<(\w+)/)[1];
  const re=new RegExp(`<\\/?${name}\\b[^>]*>`,'g'); re.lastIndex=first.index+first[0].length;
  let depth=1;
  while((m=re.exec(s))) { depth+=m[0].startsWith('</')?-1:1; if(!depth) return [first.index,re.lastIndex]; }
  throw Error('Unclosed '+cls);
}
for(const [name, groups] of Object.entries(specs)) {
  const file=dir+name+'.razor'; let s=fs.readFileSync(file,'utf8');
  if(s.includes('<EmFilterDrawer')) { console.log('Already migrated '+name); continue; }
  let methods='';
  // Reverse order prevents earlier changes shifting later offsets.
  const blocks=groups.map((g,i)=>({g,i,range:matchingBlock(s,g.cls,g.index)}));
  for(const {g,i,range} of blocks.sort((a,b)=>(b.range?.[0]??-1)-(a.range?.[0]??-1))) {
    if(!range) throw Error(name+' missing '+g.cls);
    const [start,end]=range;
    const count=g.fields.map(([n,v,t])=>t==='text'?`(!string.IsNullOrWhiteSpace(${n}) ? 1 : 0)`:`(!Equals(${n}, ${v}) ? 1 : 0)`).join(' + ');
    const body=s.slice(start,end);
    s=s.slice(0,start)+`<EmFilterDrawer ActiveCount="@(${count})" OnClear="ClearEmFilters${i}">`+body+`</EmFilterDrawer>`+s.slice(end);
    const assigns=g.fields.map(([n,v])=>`        ${n} = ${v};`).join('\n');
    methods+=`\n    private async Task ClearEmFilters${i}()\n    {\n${assigns}\n${g.reload?'        await '+g.reload+'();':'        await Task.CompletedTask;'}\n    }\n`;
  }
  s+=`\n@code {${methods}}\n`; fs.writeFileSync(file,s);
  console.log('Migrated '+name);
}
