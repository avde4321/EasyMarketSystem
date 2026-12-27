// One-time, repeatable mechanical migration of Blazor form controls.
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve('TestDeIa.Client');
const map = { InputText: 'EmText', InputTextArea: 'EmTextArea', InputNumber: 'EmNumber', InputDate: 'EmDate', InputSelect: 'EmFormSelect', InputCheckbox: 'EmCheckbox', InputFile: 'EmFile' };
function walk(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(e => {
    const p = path.join(dir, e.name);
    return e.isDirectory() ? (['bin','obj','DesignSystem'].includes(e.name) ? [] : walk(p)) : p.endsWith('.razor') ? [p] : [];
  });
}
for (const file of walk(root)) {
  const old = fs.readFileSync(file, 'utf8');
  let s = old.replace(/<(\/?)(InputTextArea|InputText|InputNumber|InputDate|InputSelect|InputCheckbox|InputFile)(?=[\s/>])/g,
    (_, slash, name) => `<${slash}${map[name]}`);
  s = s.replace(/<(input|select)\b(?:[^>"']|"[^"]*"|'[^']*')*\/?>/gi, (tag, type) => {
    const bound = /@bind\s*=/.test(tag);
    const inputEvent = /@bind:event="oninput"/.test(tag);
    let result = tag.replace(/^<(input|select)/i, type.toLowerCase() === 'input' ? '<EmInput' : '<EmSelect')
      .replace(/@bind:event="oninput"/g, 'UpdateOnInput="true"')
      .replace(/@bind(?=\s*=)/g, '@bind-Value')
      .replace(/@bind:after/g, '@bind-Value:after')
      .replace(/@ref="(\w+)"/g, 'ElementCapture="@(element => $1 = element)"');
    if (!bound) result = result.replace(/^<(EmInput|EmSelect)/, '<$1 TValue="string"');
    if (inputEvent && type.toLowerCase() === 'select') throw Error(`Unexpected select input event: ${file}`);
    return result;
  }).replace(/<\/select>/gi, '</EmSelect>');
  if (s !== old) fs.writeFileSync(file, s, 'utf8');
}
