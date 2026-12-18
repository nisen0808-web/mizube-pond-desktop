'use strict';
const fs=require('node:fs');
const assert=require('node:assert/strict');
const patch=require('./patch26.cjs');
const previous=require('../rc25/patch.cjs');
const read=name=>fs.readFileSync(name,'utf8').replace(/\r\n/g,'\n');
const base=read('../rc25/Host24.fixture');
const old=previous.fixHost(base);
const host=patch.updateHost(old);
assert.throws(()=>patch.updateHost(host));
assert.throws(()=>patch.updateHost(old+old));
assert.throws(()=>patch.updateHost(old.replace('power.Changed','other.Changed')));
const power=read('../reference/DesktopPower.cs');
assert.throws(()=>patch.power(patch.power(power)));
assert.throws(()=>patch.power(power.replace('IntPtr displayToken;', 'IntPtr token;')));
const traced=host.replace('releaseAt=0;', 'releaseAt=0;releases++;renderer=null;')
    .replace('Hold(now,.25);return;\n            }','Hold(now,.25);return;\n            }\n            restores++;');
assert(traced.includes('restores++;'));
const compare=read('../rc25/YieldToSaver.cs.inc').replace('bool YieldToSaver','bool PreviousYield')+
    '\nvoid PreviousStep(){double now=clock.Now;\n'+
    read('../rc25/PowerStep.cs.inc').replace('YieldToSaver(now)','PreviousYield(now)')+'\n}\n';
const template=read('HandoffTrace.cs.in');
const test=template.replace('// INSERT_HOST',()=>traced).replace('// INSERT_PREVIOUS',()=>compare)
    .replace('// INSERT_IDLE',()=>read('IdleChecks.cs.inc'));
fs.writeFileSync('Trace26.cs',test);
console.log('PASS guarded source transformation and replay generation');
