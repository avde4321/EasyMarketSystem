// Give standalone tables a local scroll viewport; preserve existing responsive containers.
const fs=require('node:fs'), path=require('node:path');
function walk(dir) { return fs.readdirSync(dir,{withFileTypes:true}).flatMap(e=>{
  const p=path.join(dir,e.name); return e.isDirectory()?(['bin','obj'].includes(e.name)?[]:walk(p)):[p];
}); }
let total=0;
for(const file of walk('TestDeIa.Client').filter(f=>f.endsWith('.razor')&&!f.includes('DesignSystem'))) {
  const s=fs.readFileSync(file,'utf8'), codeAt=s.search(/\n@(?:code|functions)\s*\{/);
  let markup=codeAt<0?s:s.slice(0,codeAt), code=codeAt<0?'':s.slice(codeAt);
  const stack=[], ranges=[], tags=/<\/?(?:div|section|article|table)\b[^>]*>/g; let m;
  while((m=tags.exec(markup))) {
    const tag=m[0], name=tag.match(/^<\/?(\w+)/)[1];
    if(!tag.startsWith('</')) {
      if(name==='table') {
        const covered=stack.some(x=>/table-scroll|table-responsive|table-wrap|table-container|table-viewport|whatsapp-table-scroll|withholding-table-scroll|em-table-scroll/.test(x.tag));
        stack.push({name,tag,start:m.index,wrap:!covered&&!stack.some(x=>x.name==='table')});
      } else stack.push({name,tag});
    } else {
      // Ignore unrelated unmatched closings rather than modifying uncertain markup.
      if(stack.at(-1)?.name!==name) continue;
      const entry=stack.pop();
      if(name==='table'&&entry.wrap) ranges.push([entry.start,tags.lastIndex]);
    }
  }
  if(!ranges.length) continue;
  for(const [start,end] of ranges.sort((a,b)=>b[0]-a[0])) {
    markup=markup.slice(0,start)+'<div class="em-table-scroll">'+markup.slice(start,end)+'</div>'+markup.slice(end); total++;
  }
  fs.writeFileSync(file,markup+code);
}
console.log(`${total} tablas con desplazamiento local`);
