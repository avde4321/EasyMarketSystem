// Generates a reproducible source inventory. This is not a visual/browser certification.
const fs = require('node:fs');
const path = require('node:path');
function walk(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(e => {
    const p = path.join(dir, e.name);
    return e.isDirectory() ? (['bin','obj'].includes(e.name) ? [] : walk(p)) : /\.(razor|css)$/.test(p) ? [p] : [];
  });
}
const files = walk('TestDeIa.Client').sort();
const rows = files.map(file => {
  const text = fs.readFileSync(file, 'utf8');
  const vendor = file.includes(`${path.sep}lib${path.sep}`);
  const base = file.includes(`${path.sep}DesignSystem${path.sep}`);
  const count = re => [...text.matchAll(re)].length;
  const native = count(/<(?:input|select|InputTextArea|InputText|InputNumber|InputDate|InputSelect|InputCheckbox|InputFile)\b/g);
  const loading = count(/>\s*(?:Cargando|Loading)[^<]*</gi);
  const spinners = count(/class="[^"]*\b(?:inline-spinner|spinner|processing-spinner)\b/g);
  const money = count(/\.ToString\("[cC][0-9]?"\)|:[cC][0-9]?\}/g);
  const em = count(/<Em(?:Input|Select|Text|Number|Date|FormSelect|Checkbox|File|Badge|Card|Skeleton|SecurityAlert|Icon|ThemeSwitch)\b/g);
  const hex = file.endsWith('.css') && !vendor ? count(/#[\da-f]{3,8}\b/gi) : 0;
  const review = vendor ? 'Proveedor externo' : base ? 'Base: controles HTML internos' : native || loading || spinners || money ? 'Revisar residuos' : 'Escaneo estático';
  return { file: file.replaceAll('\\', '/'), native, loading, spinners, money, em, hex, review };
});
const header = '# Cobertura del sistema visual\n\nInventario estático de todos los `.razor` y `.css` de Client, incluidos los CSS de terceros. Las columnas son ocurrencias, no una certificación visual. Los controles HTML dentro de DesignSystem son intencionales. Los hexadecimales residuales requieren revisión de contraste y significado; Bootstrap se conserva como proveedor.\n\n';
const table = '| Archivo | Estado | Controles heredados | Carga plana | Spinners | Formato moneda | Em* | Hex CSS |\n|---|---|---:|---:|---:|---:|---:|---:|\n';
const body = rows.map(r => `| \`${r.file}\` | ${r.review} | ${r.native} | ${r.loading} | ${r.spinners} | ${r.money} | ${r.em} | ${r.hex} |`).join('\n');
fs.mkdirSync('docs', { recursive: true });
fs.writeFileSync('docs/design-system-coverage.md', header + table + body + '\n');
console.log(`${files.length} archivos inventariados; residuos fuera de DesignSystem: ` + JSON.stringify(rows.filter(r => r.review === 'Revisar residuos').map(r => r.file)));
