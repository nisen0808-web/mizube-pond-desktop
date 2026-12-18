'use strict';
const fs=require('node:fs');
const assert=require('node:assert/strict');
const patch=require('./patch27.cjs');
const prev=require('../rc26/patch26.cjs');
const read=name=>fs.readFileSync(name,'utf8').replace(/\r\n/g,'\n');
const base=read('../rc25/Host24.fixture');
const old=prev.updateHost(require('../rc25/patch.cjs').fixHost(base));
const host=patch.host(old);
assert.throws(()=>patch.host(host));
assert.throws(()=>patch.host(old+old));
assert.throws(()=>patch.host(old.replace('if(YieldToSaver(now))','if(other(now))')));
const power=prev.power(read('../reference/DesktopPower.cs'));
assert.throws(()=>patch.power(patch.power(power)));
assert.throws(()=>patch.power(power.replace('void ReadInitialLock','void Unsupported')));
const traced=host.replace('releaseAt=0;', 'releaseAt=0;releases++;renderer=null;')
    .replace('Hold(now,.25);return;\n            }','Hold(now,.25);return;\n            }\n            restores++;');
assert(traced.includes('restores++;'));
const compare=prev.nextLease.replace('bool YieldToSaver','bool PreviousYield').replaceAll('saverMayRest26','previousMayRest')+
    '\nvoid PreviousStep(){double now=clock.Now;\n'+
    prev.nextStep.replace('YieldToSaver(now)','PreviousYield(now)').replaceAll('saverMayRest26','previousMayRest')+'\n}\n';
const template=read('HandoffTrace.cs.in');
const test=template.replace('// INSERT_HOST',()=>traced).replace('// INSERT_PREVIOUS',()=>compare)
    .replace('// INSERT_IDLE',()=>read('IdleChecks.cs.inc'));
fs.writeFileSync('Trace27.cs',test);
console.log('PASS guarded source transformation and replay generation');
// Substitute the snapshot source, not the decision to query it.
const production=patch.power(power);
const start=production.indexOf('void ReadInitialLock(){');
const end=production.indexOf('\n    }',start);
assert(start>0 && end>start);
const wts=production.slice(0,start)+
    'internal int TestSnapshot,TestReads;\n'+
    '    internal bool TestSuspended {set{sleeping=value;}}\n'+
    '    void ReadInitialLock(){\n'+
    '        TestReads++;if(TestSnapshot<0)return;\n'+
    '        locked=TestSnapshot==2;disconnected=TestSnapshot==1;'+
    production.slice(end);
fs.writeFileSync('PowerFixture27.cs',wts);
