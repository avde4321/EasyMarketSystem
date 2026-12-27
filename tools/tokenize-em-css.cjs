// Replace exact palette literals in property values; gradients and semantic colors stay intact.
const fs = require('node:fs');
const path = require('node:path');
function walk(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(e => {
    const p = path.join(dir, e.name);
    return e.isDirectory() ? (['bin','obj','lib'].includes(e.name) ? [] : walk(p)) : p.endsWith('.css') ? [p] : [];
  });
}
for (const file of walk('TestDeIa.Client')) {
  if (file.endsWith('em-design-system.css')) continue;
  const old = fs.readFileSync(file, 'utf8');
  let s = old.replace(/(?<![-\w])(color\s*:\s*)#(14324c|49657f|124a75|1f9691)(?![\da-f])/gi,
    (_, prefix, hex) => prefix + 'var(' + ({'14324c':'--em-text','49657f':'--em-text-body','124a75':'--em-blue','1f9691':'--em-brand'})[hex.toLowerCase()] + ')')
    .replace(/(?<![-\w])(background(?:-color)?\s*:\s*)#(?:ffffff|fff)(?![\da-f])/gi, '$1var(--em-surface-1)')
    .replace(/(?<![-\w])(background(?:-color)?\s*:\s*)rgba\(255,\s*255,\s*255,\s*\.[89]\d*\)/gi, '$1var(--em-surface-1)');
  if (file.endsWith('.razor.css')) {
    // Badge content now lives inside a child component.
    s = s.replace(/(^|\n)(\s*)\.status-pill(?=[.:\s,{])/g, '$1$2::deep .status-pill');
  }
  if (s !== old) fs.writeFileSync(file, s, 'utf8');
}
