// Normalize display-only monetary expressions; quantities, percentages and inputs are untouched.
const fs = require('node:fs');
const path = require('node:path');
function walk(dir) { return fs.readdirSync(dir,{withFileTypes:true}).flatMap(e => {
  const p=path.join(dir,e.name); return e.isDirectory() ? (['bin','obj'].includes(e.name)?[]:walk(p)) : [p];
}); }
const monetary = /(?:^|\.)(?:CostoInicial|TotalActivo|TotalPasivo|TotalPatrimonio|DiferenciaEcuacion|TotalPasivoPatrimonio|ValorKardex|SaldoCuentaInventario|Diferencia|Saldo|TotalPorVencer|TotalVencido|MontoOriginal|SaldoActual|MontoPagado|TotalIngresos|TotalCostos|TotalGastos|UtilidadOPerdida|PrecioVenta|CostoReferencial|Debe|Haber|SaldoInicial|TotalDebe|TotalHaber|SaldoFinal|SaldoAcumulado|TotalServicios|TotalComisiones|Subtotal|MontoComision|PrecioUnitario|ImporteTotal|Total|Iva|SubtotalSinImpuesto|TotalLinea|SubtotalIva0|SubtotalIva5|SubtotalIva8|SubtotalIva15|TotalDescuento|TotalImpuestos|TotalEfectivoContado|MontoCalculadoTotal|MontoDeclarado|DiferenciaMonto|Denominacion|Monto|PaymentPending|saldoFavorDisponible|VueltoCalculado|MontoPendienteEfectivo|GetCart\w+)$/i;
let total=0;
for (const file of walk('TestDeIa.Client').filter(f=>f.endsWith('.razor'))) {
  let s=fs.readFileSync(file,'utf8');
  const codeAt=s.search(/\n@(?:code|functions)\s*\{/);
  const markup=codeAt<0?s:s.slice(0,codeAt), code=codeAt<0?'':s.slice(codeAt);
  const next=markup.replace(/(?:\$\s*)?@((?:[A-Za-z_]\w*\.)*[A-Za-z_]\w*(?:\([\w., ]*\))?)\.ToString\("(?:N2|0\.00)"\)/g,(all,expr)=>{
    if (!all.startsWith('$') && !monetary.test(expr)) return all;
    total++; return `@EmMoney.Format(${expr})`;
  });
  if(next!==markup) fs.writeFileSync(file,next+code);
}
console.log(`${total} importes de presentación normalizados`);
