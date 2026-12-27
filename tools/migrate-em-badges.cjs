// Convert simple status spans while preserving their existing dynamic class names.
const fs = require('node:fs');
const path = require('node:path');
function walk(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(e => {
    const p = path.join(dir, e.name);
    return e.isDirectory() ? (['bin','obj','DesignSystem'].includes(e.name) ? [] : walk(p)) : p.endsWith('.razor') ? [p] : [];
  });
}
function classExpression(s) {
  if (!s.includes('@')) return s;
  const parts = []; let i = 0;
  while (i < s.length) {
    const at = s.indexOf('@', i);
    if (at < 0) { parts.push(JSON.stringify(s.slice(i))); break; }
    if (at > i) parts.push(JSON.stringify(s.slice(i, at)));
    let end = at + 1, depth = 0;
    if (s[end] === '(') {
      do { const c = s[end++]; if (c === '(') depth++; if (c === ')') depth--; } while (end < s.length && depth);
    } else {
      while (end < s.length && /[\w.]/.test(s[end])) end++;
      if (s[end] === '(') do { const c = s[end++]; if (c === '(') depth++; if (c === ')') depth--; } while (end < s.length && depth);
    }
    parts.push(s.slice(at + 1, end)); i = end;
  }
  return '@(' + parts.join(' + ') + ')';
}
for (const file of walk('TestDeIa.Client')) {
  const old = fs.readFileSync(file, 'utf8');
  const s = old.replace(/<span class="((?:status-pill|status-badge|network-status-badge|health-badge|item-type-badge)[^\r\n]*?)">([^<]*)<\/span>/g,
    (_, cls, body) => `<EmBadge Class="${classExpression(cls)}">${body}</EmBadge>`);
  if (s !== old) fs.writeFileSync(file, s, 'utf8');
}
