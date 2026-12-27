// Mechanical markup-only conversions; leaves business logic and form semantics intact.
const fs = require('node:fs');
const path = require('node:path');
function walk(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(e => {
    const p = path.join(dir, e.name);
    return e.isDirectory() ? (['bin','obj','DesignSystem'].includes(e.name) ? [] : walk(p)) : /\.(razor|cs)$/.test(p) ? [p] : [];
  });
}
for (const file of walk('TestDeIa.Client')) {
  const old = fs.readFileSync(file, 'utf8');
  let s = old.replace(/\b([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\.ToString\("[cC][02]"\)/g, 'EmMoney.Format($1)')
    .replace(/\{([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*):[cC][02]\}/g, '{EmMoney.Format($1)}');
  if (file.endsWith('.razor')) {
    s = s.replace(/<p><em>Cargando[^<]*<\/em><\/p>/gi, '<EmSkeleton Kind="form" />')
      .replace(/<div([^>]*)>Cargando[^<]*<\/div>/gi, '<EmSkeleton Kind="card" />')
      .replace(/<p>Cargando[^<]*<\/p>/gi, '<EmSkeleton Kind="form" />')
      .replace(/<td([^>]*)>Cargando[^<]*<\/td>/gi, '<td$1><EmSkeleton Kind="table" /></td>')
      .replace(/<option value="">Cargando empresas\.\.\.<\/option>/g, '<option value="">Selecciona una empresa</option>')
      .replace(/<span class="inline-spinner" aria-hidden="true"><\/span><span>(?:Guardando|Analizando)\.\.\.<\/span>/g, '<EmSkeleton Kind="inline" />')
      .replace(/<span class="status-pill">([^<]*)<\/span>/g, '<EmBadge Class="status-pill">$1</EmBadge>')
      .replace(/<button\b([^>]*)>(?:Cerrar|×|✕)<\/button>/g, (_, attrs) =>
        `<button${attrs}${/aria-label=/.test(attrs) ? '' : ' aria-label="Cerrar"'}><EmIcon Name="close" /></button>`);
  }
  if (s !== old) fs.writeFileSync(file, s, 'utf8');
}
