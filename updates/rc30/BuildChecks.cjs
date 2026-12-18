'use strict';
const fs=require('node:fs');
const assert=require('node:assert/strict');
const patch=require('./patch30.cjs');
const read=p=>fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'').replace(/\r\n/g,'\n');
const baseline=read('../rc29/Coverage29.cs');
const next=patch.coverage(baseline);
assert.throws(()=>patch.coverage(next));
assert.throws(()=>patch.coverage(baseline.replace('MaxFragments=256','MaxFragments=255')));
assert(patch.coverage('\uFEFF'+baseline.replace(/\n/g,'\r\n')).startsWith('\uFEFFusing System;\r\n'));
function once(s,from,to){
    const i=s.indexOf(from);
    assert(i>=0 && i===s.lastIndexOf(from),'Fixture drift at '+from);
    return s.slice(0,i)+to+s.slice(i+from.length);
}
// Run the RC29 fixture generator in this directory for the shared mock OS.
// Replace both scanner bodies from source. Only substitute the OS entry points.
require('../rc29/BuildChecks.cjs');
for(const [name,src] of [['Before',baseline],['After',next]]){
    const code=once(once(src,'public static partial class Host {',
        'sealed class '+name+' : RegionInputs30 {'),
        '    static bool ScanWindows(', '    internal static bool ScanWindows(')
        .replace(/^    \[DllImport[^\]]+\]\s*static extern [^;]+;/gm,'');
    assert(!code.includes('[DllImport'));
    fs.writeFileSync(name+'.cs',code);
}
let inputs=once(read('Inputs.cs'),'Compare29 : WindowInputs','Compare29 : RegionInputs30');
fs.writeFileSync('Inputs.cs',inputs);
// RC29 and RC30 both use the optimized counters. The tests for the
// original RC28 to RC29 reduction still run separately in their own folder.
let common=read('../rc29/WindowChecks29.cs');
for(const [a,b] of [
    ['static void Main()','static void Common30()'],
    ['28+pass','29+pass'],['localCalls==(pass==0?surfaces:0)','localCalls==0'],
    ['(pass==0&&clipped?7:1)','1'],['(clipped?(pass==0?13:7):1)','(clipped?7:1)'],
    ['Measure("ordinary",false);Measure("cross-display",true);',
     'int start=created;Measure("ordinary",false);Measure("cross-display",true);Check(start==created,"extra regions");']
])common=once(common,a,b);
fs.writeFileSync('Common.cs',common.replace(/PASS RC29/g,'PASS RC30'));
console.log('PASS RC30 coverage patch guards and scanner test generation');
