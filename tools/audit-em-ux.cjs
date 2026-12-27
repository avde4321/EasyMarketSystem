// Reproducible source checklist, not a substitute for authenticated viewport testing.
const fs=require('node:fs'), path=require('node:path');
function walk(dir) { return fs.readdirSync(dir,{withFileTypes:true}).flatMap(e=>{
  const p=path.join(dir,e.name); return e.isDirectory()?(['bin','obj','wwwroot'].includes(e.name)?[]:walk(p)):[p];
}); }
const files=walk('TestDeIa.Client').filter(f=>f.endsWith('.razor')).sort();
const rows=files.map(file=>{
  const s=fs.readFileSync(file,'utf8');
  const routes=[...s.matchAll(/^@page\s+"([^"]+)"/gm)].map(m=>m[1]);
  const filters=[...s.matchAll(/<EmFilterDrawer\b/g)].length;
  const sections=[...s.matchAll(/<EmSectionCollapse\b/g)].length;
  const tables=[...s.matchAll(/<table\b/g)].length;
  const scroll=[...s.matchAll(/(?:em-table-scroll|table-scroll|table-responsive|table-wrap|whatsapp-table-scroll|withholding-table-scroll)/g)].length;
  return {file:file.replaceAll('\\','/'),routes,filters,sections,tables,scroll};
});
const head='# Checklist UX responsive de Blazor\n\nInventario estático de páginas y subcomponentes. `0` en filtros o secciones significa que no hay componente aplicado en ese archivo; puede ser una vista sin filtros o requerir revisión manual. Los controles de contexto/edición no se tratan automáticamente como filtros. La presencia de CSS no certifica ausencia de overflow. Se verificó visualmente el login a 360, 768 y 1280 px; las vistas autenticadas quedan pendientes de prueba visual con sesión válida.\n\n';
const table='| Archivo | Ruta | EmFilterDrawer | EmSectionCollapse | Tablas / referencias scroll | 360px | 768px | 1280px |\n|---|---|---:|---:|---:|---|---|---|\n';
const body=rows.map(r=>{
  const status=r.file.endsWith('/Pages/Login.razor')?'Login visual verificado':'CSS; visual pendiente';
  return `| \`${r.file}\` | ${r.routes.map(x=>'`'+x+'`').join('<br>')||'Subcomponente/layout'} | ${r.filters} | ${r.sections} | ${r.tables} / ${r.scroll} | ${status} | ${status} | ${status} |`;
}).join('\n');
fs.mkdirSync('docs',{recursive:true}); fs.writeFileSync('docs/ux-responsive-coverage.md',head+table+body+'\n');
console.log(`${rows.length} archivos Razor; ${rows.filter(x=>x.routes.length).length} archivos con rutas; ${rows.reduce((n,r)=>n+r.filters,0)} filtros; ${rows.reduce((n,r)=>n+r.sections,0)} secciones`);
