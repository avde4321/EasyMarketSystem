// Mechanical markup migration; preserves file encoding/newlines.
const fs = require('node:fs');
const path = require('node:path');
function walk(dir) {
  return fs.readdirSync(dir, {withFileTypes:true}).flatMap(e => {
    const p = path.join(dir,e.name);
    return e.isDirectory() ? (['bin','obj'].includes(e.name) ? [] : walk(p)) : [p];
  });
}
let count = 0;
for (const file of walk('TestDeIa.Client').filter(f => f.endsWith('.razor'))) {
  let s = fs.readFileSync(file,'utf8');
  const next = s.replace(/@\(([\w.]+) \? "(Guardando|Actualizando|Consultando|Validando|Buscando|Procesando|Generando|Enviando)\.\.\." : "([^"<>]+)"\)/g,
    (match, flag, label, idle) => {
      count++;
      return `@if (${flag}) { <EmSkeleton Kind="inline" Label="${label}" /> } else { <span>${idle}</span> }`;
    });
  if (next !== s) fs.writeFileSync(file,next);
}
console.log(`${count} etiquetas de operación migradas`);

const dashboard = 'TestDeIa.Client/Pages/DashboardGerencial.razor';
let markup = fs.readFileSync(dashboard,'utf8');
markup = markup.replace(/<article class="(kpi-card [^"]+)">([\s\S]*?)<\/article>/g,
  (_, cls, content) => `<EmCard AsArticle="true" Class="${cls}">${content}</EmCard>`);
fs.writeFileSync(dashboard,markup);
const styles = dashboard + '.css';
let css = fs.readFileSync(styles,'utf8');
css = css.replace(/(?<![\w-])\.kpi-card\b/g, '::deep .kpi-card');
fs.writeFileSync(styles,css);
