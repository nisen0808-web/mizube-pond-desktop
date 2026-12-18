'use strict';
const fs=require('node:fs');
const assert=require('node:assert/strict');
const patch=require('./patch29.cjs');
const rc26=require('../rc26/patch26.cjs');
const rc27=require('../rc27/patch27.cjs');
const read=path=>fs.readFileSync(path,'utf8').replace(/^\uFEFF/,'').replace(/\r\n/g,'\n');
const baseline=read('../rc28/Coverage28.cs');
const power=rc27.power(rc26.power(read('../reference/DesktopPower.cs')));
const next=patch.coverage(baseline);
const nextPower=patch.power(power);
assert.throws(()=>patch.coverage(next));
assert.throws(()=>patch.power(nextPower));
assert.throws(()=>patch.power(power.replace('Changed=false;','Changed=true;')));
assert.throws(()=>patch.coverage(baseline.replace('MaxFragments=256','MaxFragments=255')));
assert(patch.power('\uFEFF'+power.replace(/\n/g,'\r\n')).startsWith('\uFEFFusing System;\r\n'));
function once(s,a,b){
    const out=s.replace(a,b);
    if(out===s)throw Error('Fixture drift '+a);
    return out;
}
// Preserve all scan, clipping, guard and storage code from the production files.
for(const [name,src] of [['Before',baseline],['After',next]]){
    const code=src.replace('public static partial class Host {','sealed class '+name+' : WindowInputs {')
        .replace(/^    \[DllImport[^\]]+\]\s*static extern [^;]+;/gm,'')
        .replace('    static bool ScanWindows(', '    internal static bool ScanWindows(');
    assert(!code.includes('[DllImport') && code.includes('internal static bool ScanWindows('));
    fs.writeFileSync(name+'.cs',code);
}
// Reuse RC28's deterministic geometry, styles, reentrancy and storage tests.
// A targeted suite tests the already fixed fragment case against both builds.
const tests=read('../rc28/Compare28.cs');
let head=tests.substring(0,tests.indexOf('    // The earlier scanner stopped'));
const start=tests.indexOf('    static void Storage()');
const end=tests.indexOf('    [DllImport',start);
assert(start>0 && end>start && head.includes('static void Decisions()'));
head+=tests.slice(start,end)+'}\n';
head=once(head,'sealed class Compare28','sealed partial class Compare29');
head=once(head,'surfaces!=p || alphaReads!=t','surfaces>p || alphaReads>t');
head=once(head,'protected static uint GetCurrentProcessId(){return 1;}',
    'protected static int localCalls; protected static uint GetCurrentProcessId(){localCalls++;return 1;}');
fs.writeFileSync('Inputs.cs',head);

// Supply a deterministic fake OS to both versions. Preserve the real Limit,
// Survey, display/session handlers and WTS registration decision.
for(const [name,src] of [['Power28',power],['Power29',nextPower]]){
    let code=src.replace(/\bDesktopPower\b/g,name);
    code=once(code,/    \[DllImport\("kernel32.dll"\)\] static extern bool GetSystemPowerStatus\(out PowerStatus status\);/,
        '    internal int calls,registrations,locks; internal byte ac=1,eco; internal bool fail;\n'+
        '    internal void Lose(){registered=false;displayToken=IntPtr.Zero;}\n'+
        '    bool GetSystemPowerStatus(out PowerStatus status){calls++;status=new PowerStatus{ac=this.ac,saver=eco};return !fail;}\n'+
        '    internal void BatterySignal(){Changed=true;}');
    code=once(code,/        CreateHandle\(new CreateParams[^\n]+\n/,'');
    code=once(code,/    void Register\(\)\{[\s\S]*?\n    \}\n    void ReadInitialLock\(\)\{[\s\S]*?\n    \}/,
        '    void Register(){registrations++;registered=true;displayToken=new IntPtr(1);}\n'+
        '    void ReadInitialLock(){locks++;}');
    fs.writeFileSync(name+'.cs',code);
}
console.log('PASS RC29 source guards and production method generation');
