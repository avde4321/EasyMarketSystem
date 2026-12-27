// Opt in only read-only presentation blocks. Never hide forms, actions, alerts or modal content.
const fs = require('node:fs');
const dir = 'TestDeIa.Client/Pages/';
const publicPages = new Set(['Login','Portada','RegisterTenant','Logout','EstadoCuentaCliente','SubscriptionExpired','Counter','Weather']);
const write = process.argv.includes('--write');
for (const file of fs.readdirSync(dir).filter(x=>x.endsWith('.razor'))) {
  const name=file.slice(0,-6);
  if(publicPages.has(name)) continue;
  let s=fs.readFileSync(dir+file,'utf8');
  if((!s.includes('@page') && !name.startsWith('Dashboard')) || s.includes('<EmSectionCollapse')) continue;
  const stack=[], blocks=[], tags=/<\/?(?:section|article)\b[^>]*>/g;
  let m;
  while((m=tags.exec(s))) {
    const tag=m[0];
    if(tag.startsWith('</')) {
      const b=stack.pop(); if(!b) continue;
      b.end=tags.lastIndex; blocks.push(b);
    } else {
      stack.push({start:m.index, opening:tag, inModal:stack.some(x=>/modal|dialog|backdrop/i.test(x.opening))});
    }
  }
  const candidates=blocks.filter(b=>{
    const body=s.slice(b.start,b.end);
    if(b.inModal || /modal|dialog|backdrop|@on\w+|<(?:button|a|form|input|select|textarea|EditForm|AuthorizeView|Em(?:Input|Text|Select|FormSelect|Number|Date|Checkbox|File))\b/i.test(body)) return false;
    const heading=body.match(/<h[23](?:\s[^>]*)?>([^<@\r\n]+)<\/h[23]>/i)?.[1]?.trim();
    const known=/\b(?:summary-grid|kpi-grid|saas-kpi-grid|inventory-kpis)\b/.test(b.opening);
    b.title=heading || (known?'Indicadores y resumen':null);
    return !!b.title && /\b(?:dashboard-section|chart-card|table-card|summary-grid|kpi-grid|saas-kpi-grid|inventory-kpis|report-grid|summary-card)\b/.test(b.opening);
  });
  // Prefer inner blocks to avoid nested hide controls.
  const chosen=candidates.filter(b=>!candidates.some(c=>c!==b && c.start>b.start && c.end<b.end));
  if(!chosen.length) continue;
  console.log(name+': '+chosen.map(b=>b.title).join(' | '));
  if(!write) continue;
  for(const b of chosen.sort((a,b)=>b.start-a.start)) {
    const id=name+'-'+b.start;
    const title=b.title.replaceAll('&','&amp;').replaceAll('"','&quot;');
    s=s.slice(0,b.start)+`<EmSectionCollapse Id="${id}" Title="${title}">`+s.slice(b.start,b.end)+`</EmSectionCollapse>`+s.slice(b.end);
  }
  fs.writeFileSync(dir+file,s);
}
