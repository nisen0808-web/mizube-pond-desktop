'use strict';
// Only used in the temporary CI checkout. Apply precisely the production edits.
const fs=require('node:fs'),path=require('node:path'),p=require('./edit41.cjs');
const outputs=p.files.map(file=>{
    const name=path.join(__dirname,'../../desktop/src/',file);
    const src=fs.readFileSync(name,'utf8');
    const result=p.edit(file,src);
    let refused=false;
    try{p.edit(file,result);}catch{refused=true;}
    if(!refused)throw Error('Duplicate accepted: '+file);
    return [name,result];
});
for(const [name,result] of outputs)fs.writeFileSync(name,result);
console.log('PASS RC41 edits and duplicate rejection', outputs.length);
