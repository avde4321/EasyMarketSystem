const fs=require('node:fs');
for(const file of fs.readdirSync('TestDeIa.Client/Pages').filter(f=>f.endsWith('.razor'))) {
  const s=fs.readFileSync('TestDeIa.Client/Pages/'+file,'utf8');
  const lines=s.split(/\r?\n/);
  const hits=lines.flatMap((l,i)=>/class="[^"]*(?:table-toolbar|financial-filters|stock-branch-filters|predictive-filters|consumption-filters|admin-payment-filters|activo-filter-grid)/.test(l)?[i]:[]);
  if(!hits.length) continue;
  console.log(file, hits.map(i=>`${i+1}: ${lines.slice(i,i+9).join(' ').replace(/\s+/g,' ').slice(0,270)}`).join(' | '));
}
