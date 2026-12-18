'use strict';
// This runner-only copy is an RC18 integration test. Preserve its identity
// and its cold Release path. Never promote its binaries to a newer release.
const fs=require('node:fs');
const {nextStep,nextLease,power}=require('./patch26.cjs');
const root='../../desktop/src/';
const load=name=>fs.readFileSync(root+name,'utf8').replace(/\r\n/g,'\n');
function edit(src,start,end,insert){
    const i=src.indexOf(start),j=src.indexOf(end,i+start.length);
    if(i<0 || j<0 || i!==src.lastIndexOf(start))throw Error('Bad integration anchor: '+start);
    return src.slice(0,i)+insert+src.slice(j);
}
if(!load('Program.cs').includes('3.1.0-rc.18'))throw Error('Expected the RC18 reference project');
let h=load('Host.cs');
const lease=edit(edit(nextLease,'                        // Re-entry','                        yielding=true;',
                   '                        Release();\n'),
                 '            // A saver can leave','            return yielding;','');
const step=nextStep.replace(' || (renderer!=null && renderer.WindowDecodePending)','');
h=edit(h,'bool YieldToSaver(double now){','\n        }',lease.slice(0,lease.lastIndexOf('\n        }')));
h=edit(h,'if(YieldToSaver(now))','            if(!preview && layer==null)',step+'\n');
if(h.includes('DetachedSleep25.') || !h.includes('SaverRest26.Wait(stop)'))throw Error('unexpected integration');
fs.writeFileSync(root+'DesktopPower.cs',power(load('DesktopPower.cs')));
fs.writeFileSync(root+'Host.cs',h);
fs.copyFileSync('SaverRest26.cs',root+'SaverRest26.cs');
console.log('Prepared public RC18 cold handoff reference with RC26 wait gate, identity unchanged');
