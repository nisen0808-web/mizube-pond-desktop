'use strict';
const fs=require('node:fs'),assert=require('node:assert/strict');
const read=f=>fs.readFileSync(f,'utf8').replace(/\r\n/g,'\n');
const prev=require('../rc26/patch26.cjs');
const h27=require('../rc27/patch27.cjs').host(prev.updateHost(require('../rc25/patch.cjs').fixHost(read('../rc25/Host24.fixture'))));
const patch=require('./edit33.cjs');
const host=patch.edit('Host.cs',h27);
assert.throws(()=>patch.edit('Host.cs',host));
assert.throws(()=>patch.edit('Host.cs',h27+h27));
assert(host.includes('!renderer.WindowDecodePending && saverSleepUntil==0'));
function instrument(s){
    return s.replace('releaseAt=0;','releaseAt=0;releases++;renderer=null;layer=null;')
            .replace('Hold(now,.25);return;\n            }','Hold(now,.25);return;\n            }\n            restores++;');
}
const compare=prev.nextLease.replace('bool YieldToSaver','bool PreviousYield').replaceAll('saverMayRest26','previousMayRest')+
    '\nvoid PreviousStep(){double now=clock.Now;\n'+prev.nextStep.replace('YieldToSaver(now)','PreviousYield(now)').replaceAll('saverMayRest26','previousMayRest')+'\n}\n';
const template=read('../rc27/HandoffTrace.cs.in')
    .replace('double saverSleepUntil','double windowPoll,saverSleepUntil')
    .replace('// INSERT_PREVIOUS',()=>compare)
    .replace('// INSERT_IDLE',()=>read('../rc27/IdleChecks.cs.inc')+'\n'+read('Idle33.cs.inc'))
    .replace('        IdleChecks();','        IdleChecks();\n        Run33();');
const baseline=read('../rc27/HandoffTrace.cs.in').split('// INSERT_HOST')[0].replace('sealed class HandoffTrace','sealed class Before33').replaceAll('HandoffTrace()','Before33()')+instrument(h27)+
    '\n    internal static int Count(){var r=new Before33();r.renderer.Parked=true; int n=0; for(double t=0;t<86400;t+=r.clock.delay){r.Tick(t,false,true);if(r.clock.delay<=0 || ++n>350000)throw new Exception("stalled baseline");}return n;}\n}\n';
fs.writeFileSync('Replay33.cs',template.replace('// INSERT_HOST',()=>instrument(host))+'\n'+baseline.replace('using System;',''));
const guard=read('../reference/LoadGuard.cs');
fs.writeFileSync('OldGuard.cs',guard.replaceAll('LoadGuard','OldGuard'));
fs.writeFileSync('NewGuard.cs',patch.edit('LoadGuard.cs',guard));
