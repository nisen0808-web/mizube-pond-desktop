'use strict';
// Prepare the same temporary RC18 project as the RC26 job, then add the
// production RC27 transitions. Do not change the version of the reference.
require('../rc26/reference.cjs');
const fs=require('node:fs');
const patch=require('./patch27.cjs');
const root='../../desktop/src/';
for(const [file,edit] of [['Host.cs',patch.host],['DesktopPower.cs',patch.power]]){
    const path=root+file;
    const result=edit(fs.readFileSync(path,'utf8'));
    if(file==='Host.cs' && !result.includes('darkIdle27?"sleep"'))throw Error('state label');
    fs.writeFileSync(path,result);
}
fs.copyFileSync('SaverRest26.cs',root+'SaverRest26.cs');
console.log('Applied RC27 dark idle logic to the isolated RC18 reference');
