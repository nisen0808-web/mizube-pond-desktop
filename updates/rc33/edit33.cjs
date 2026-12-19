'use strict';
const files=['Host.cs','LoadGuard.cs'];
function edit(file,src,reference=false){
    const crlf=src.includes('\r\n');
    let s=src.replace(/\r\n/g,'\n');
    function once(a,b){
        if(s.split(a).length!==2)throw Error('Unexpected '+file+' boundary '+a.slice(0,72));
        s=s.replace(a,()=>b);
    }
    if(file==='Host.cs'){
        if(s.includes('ParkedIdle33'))throw Error('RC33 already present');
        const guard=reference?'':' &&\n                   !renderer.WindowDecodePending && saverSleepUntil==0';
        once('        bool darkIdle27;',[
            '        // A parked surface can still own a swap chain. On return a',
            '        // saver may have appeared while the drawing lease was free.',
            '        bool parkedHandoff33;',
            '        bool ParkedIdle33(){',
            '            return renderer!=null && layer!=null && renderer.Parked &&',
            '                   !renderer.PoolLoading && releaseAt==0 && !waking && !replacement.Pending'+guard+';',
            '        }',
            '        bool darkIdle27;'
        ].join('\n'));
        once('renderer==null && layer==null && !waking && !replacement.Pending){',
             '((renderer==null && layer==null) || ParkedIdle33()) && !waking && !replacement.Pending){');
        once('                    darkIdle27=true;', '                    parkedHandoff33=layer!=null;\n                    darkIdle27=true;');
        once('darkIdle27=false;yielding=true;leasePoll=0;poll=0;',
             'darkIdle27=false;yielding=true;leasePoll=0;poll=0;windowPoll=0;');
        once('bool dormant26=yielding && !preview && layer==null && renderer==null &&',
             'bool dormant26=yielding && !preview &&\n                           ((layer==null && renderer==null) || (darkIdle27 && ParkedIdle33())) &&');
        once('if(desktopLease.SaverPresent()){\n                    if(!yielding){',
             'if(desktopLease.SaverPresent()){\n                    if(!yielding || (parkedHandoff33 && layer!=null)){');
        once('                        yielding=true;\n                    }\n                    if(!replacement.Busy){',
             '                        parkedHandoff33=false;\n                        yielding=true;\n                    }\n                    if(!replacement.Busy){');
        once('}else if(yielding && !replacement.Busy && desktopLease.TryDrawing()){\n                    yielding=false;',
             '}else if(yielding && !replacement.Busy && desktopLease.TryDrawing()){\n                    parkedHandoff33=false;\n                    yielding=false;');
        // Avoid the claim that the new branch has no attached device.
        once('// When the desktop has no device, the saver need not coordinate',
             '// A stopped renderer or empty desktop can release drawing');
        once('// with it. Keep drawing unowned until visibility actually returns.',
             '// while the display or session remains hidden.');
    }else if(file==='LoadGuard.cs'){
        once('    int frames,slow,limit;','    int frames,slow,limit;\n    int recoverySeconds33;');
        once('        if(target<=0 || target>=1.0/30 || previous==0 || now<=previous ||',
             '        if(now<=previous || now-previous>1)recoverySeconds33=0;\n        if(target<=0 || target>=1.0/30 || previous==0 || now<=previous ||');
        once('            limit=target<1.0/65?60:30;\n            until=now+20;',[
            '            // Only back off when an actual retry fails again in the',
            '            // same tier. The first miss and escalation still get 20s.',
            '            int nextLimit=target<1.0/65?60:30;',
            '            bool retry=recoverySeconds33>0 && limit==nextLimit && now>=until && now-until<=6;',
            '            recoverySeconds33=retry?Math.Min(80,recoverySeconds33*2):20;',
            '            limit=nextLimit;',
            '            until=now+recoverySeconds33;'
        ].join('\n'));
    }else throw Error(file);
    return crlf?s.replace(/\n/g,'\r\n'):s;
}
module.exports={files,edit};
