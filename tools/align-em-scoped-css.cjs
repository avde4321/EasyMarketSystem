// Keep isolated styles reaching the DOM emitted by the new form/badge components.
const fs = require('node:fs');
const path = require('node:path');
function walk(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(e => {
    const p = path.join(dir, e.name);
    return e.isDirectory() ? (['bin','obj','wwwroot','DesignSystem'].includes(e.name) ? [] : walk(p)) : p.endsWith('.razor.css') ? [p] : [];
  });
}
for (const css of walk('TestDeIa.Client')) {
  const razor = css.slice(0, -4);
  if (!fs.existsSync(razor)) continue;
  const markup = fs.readFileSync(razor, 'utf8');
  const classes = new Set();
  for (const name of ['status-pill','status-badge','network-status-badge','health-badge','item-type-badge'])
    if (markup.includes('<EmBadge') && markup.includes(name)) classes.add(name);
  for (const m of markup.matchAll(/<Em(?:Input|Select|Badge)\b(?:[^>"']|"[^"]*"|'[^']*')*>/g)) {
    const cls = m[0].match(/\bClass="([^"@]*)"/i);
    if (cls) for (const c of cls[1].split(/\s+/)) if (/^[\w-]+$/.test(c)) classes.add(c);
  }
  const old = fs.readFileSync(css, 'utf8');
  const s = old.replace(/([^{}]+)\{([^{}]*)\}/g, (whole, selectors, body) => {
    if (selectors.trimStart().startsWith('@') || selectors.includes('::deep')) return whole;
    const updated = selectors.split(',').map(sel => {
      const match = sel.match(/(\.[\w-]+|\binput\b|\bselect\b)(?=[\s.:#\[]|$)(?![\s\S]*(?:\.[\w-]+|\binput\b|\bselect\b))/);
      if (!match || !(classes.has(match[0].slice(1)) || ['input','select'].includes(match[0]))) return sel;
      return sel.slice(0, match.index) + '::deep ' + sel.slice(match.index);
    }).join(',');
    return updated + '{' + body + '}';
  });
  if (s !== old) fs.writeFileSync(css, s, 'utf8');
}
