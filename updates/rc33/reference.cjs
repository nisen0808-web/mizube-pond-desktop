'use strict';
// RC18 has cold handoff only, no retained RC24 decoder or sleep timer.
// Test the full RC24 conditions separately in the cumulative replay.
const fs=require('node:fs'),path=require('node:path'),p=require('./edit33.cjs');
const outputs=p.files.map(file=>{
    const name=path.join(__dirname,'../../desktop/src/',file);
    const src=fs.readFileSync(name,'utf8');
    const result=p.edit(file,src,true);
    let refused=false;
    try{p.edit(file,result,true);}catch{refused=true;}
    if(!refused)throw Error('Duplicate accepted: '+file);
    return [name,result];
});
for(const [name,result] of outputs)fs.writeFileSync(name,result);
console.log('PASS RC33 edits and duplicate rejection', outputs.length);
