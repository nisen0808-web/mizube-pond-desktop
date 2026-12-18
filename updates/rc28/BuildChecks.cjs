'use strict';
const fs=require('node:fs');
const assert=require('node:assert/strict');
const old=fs.readFileSync('../reference/Coverage.cs','utf8');
const {upgrade}=require('./patch28.cjs');
const next=upgrade(old);
assert.throws(()=>upgrade(next));
assert.throws(()=>upgrade(old.replace('const int MaxFragments=256','const int MaxFragments=400')));
assert(upgrade('\uFEFF'+old.replace(/^\uFEFF/,'').replace(/\r?\n/g,'\r\n')).startsWith('\uFEFFusing System;\r\n'));
for(const [name,input] of [['Before',old],['After',next]]){
    // Only native inputs are substituted. Compile the production scan,
    // thresholds, style checks, class matching and region operations verbatim.
    let text=input.replace(/\r\n/g,'\n').replace('public static partial class Host {',
        'sealed class '+name+' : WindowInputs {')
        .replace(/^    \[DllImport[^\]]+\]\s*static extern [^;]+;/gm,'')
        .replace('    static bool ScanWindows(', '    internal static bool ScanWindows(');
    assert(!text.includes('[DllImport'));
    assert(text.includes('internal static bool ScanWindows('));
    fs.writeFileSync(name+'.cs',text);
}
console.log('PASS migration guard and paired scanner generation');
