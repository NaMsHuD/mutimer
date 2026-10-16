'use strict';
const fs=require('node:fs');
const path=require('node:path');

const folder=process.argv[2]||'artifacts/pvp-passive-5min-20261015';
const rows=fs.readFileSync(path.join(folder,'frames.jsonl'),'utf8').trim().split(/\r?\n/).map(JSON.parse);
const deaths=fs.readFileSync(path.join(folder,'deaths.jsonl'),'utf8').trim().split(/\r?\n/).map(JSON.parse);
const packets=rows.filter(row=>row.opcode==='12').map(row=>{
 const bytes=Buffer.from(row.hex,'hex'),count=bytes[4];
 return {at:row.at,length:bytes.length,count,payload:bytes.length-5,quotient:count?(bytes.length-5)/count:null,hex:row.hex};
});
const shapes=new Map();
for(const packet of packets){const key=`${packet.length}/${packet.count}/${packet.quotient}`;shapes.set(key,(shapes.get(key)||0)+1);}
const killerIds=[...new Set(deaths.filter(row=>row.event_kind==='death').map(row=>row.killer_id))];
const idHex=id=>Buffer.from([id>>8,id&255]).toString('hex').toUpperCase();
function characterEntries(bytes){
 if(bytes[0]!==0xc2||bytes[3]!==0x12||bytes.length<5)return null;
 const result=[];let offset=5;
 for(let index=0;index<bytes[4];index++){
  if(offset+36>bytes.length)return null;
  const effects=bytes[offset+35],next=offset+36+effects;
  if(next>bytes.length)return null;
  const raw=bytes.subarray(offset+22,offset+32),zero=raw.indexOf(0),nameBytes=raw.subarray(0,zero<0?10:zero),validName=nameBytes.length>0&&[...nameBytes].every(value=>value>=33&&value<=126);
  const classNumber=bytes[offset+4]>>3;
  result.push({id:bytes.readUInt16BE(offset)&0x7fff,name:validName?nameBytes.toString('ascii'):null,classNumber,classFamily:classNumber>>2,effects,offset});offset=next;
 }
 // This Bless build optionally appends one zero byte after the last entry.
 return offset===bytes.length||offset+1===bytes.length&&bytes[offset]===0?result:null;
}
function structureFailure(bytes){
 let offset=5;
 for(let index=0;index<bytes[4];index++){
  if(offset+36>bytes.length)return {index,offset,reason:'base-overrun',remaining:bytes.length-offset};
  const effects=bytes[offset+35],next=offset+36+effects;
  if(next>bytes.length)return {index,offset,reason:'effects-overrun',effects,remaining:bytes.length-offset};
  offset=next;
 }
 return offset===bytes.length?null:{offset,reason:'trailing-bytes',trailing:bytes.length-offset};
}
const parsed=packets.map(packet=>characterEntries(Buffer.from(packet.hex,'hex')));
const malformed=parsed.filter(value=>value===null).length;
const malformedReasons=packets.filter((_,index)=>parsed[index]===null).map(packet=>{const bytes=Buffer.from(packet.hex,'hex'),failure=structureFailure(bytes);return {...failure,trailingHex:failure?.reason==='trailing-bytes'?bytes.subarray(failure.offset).toString('hex').toUpperCase():null};});
const names=new Map(),resolved=[];let multiEntries=0;
for(const row of rows){
 const bytes=Buffer.from(row.hex,'hex'),op=bytes[bytes[0]===0xc1?2:3];
 if(op===0x1c||(op===0xf3&&bytes.length>3&&(bytes[3]===3||bytes[3]===4)))names.clear();
 if(op===0x14&&bytes[0]===0xc1&&bytes.length>=4&&bytes.length===4+2*bytes[3])for(let offset=4;offset<bytes.length;offset+=2)names.delete(bytes.readUInt16BE(offset)&0x7fff);
 if(op===0x12&&bytes[0]===0xc2){const entries=characterEntries(bytes);if(entries){multiEntries+=Math.max(0,entries.length-1);for(const entry of entries)if(entry.name)names.set(entry.id,{name:entry.name,classNumber:entry.classNumber,classFamily:entry.classFamily,at:row.at});}}
 if(op===0x17&&bytes[0]===0xc1&&bytes.length===9){
  const victim=bytes.readUInt16BE(3)&0x7fff,killer=bytes.readUInt16BE(7)&0x7fff,mapping=names.get(killer);
  if(killerIds.includes(killer)){const fresh=mapping&&row.at-mapping.at>=0&&row.at-mapping.at<=20000;resolved.push({at:row.at,victim,killer,name:fresh?mapping.name:null,classNumber:fresh?mapping.classNumber:null,classFamily:fresh?mapping.classFamily:null,nameAgeMs:mapping?row.at-mapping.at:null});}
 }
}
const selfDeathTimes=new Set(deaths.filter(row=>row.event_kind==='death').map(row=>row.at));
const selfDeaths=resolved.filter(row=>selfDeathTimes.has(row.at));
const decoded=rows.map((row,index)=>({row,index,bytes:Buffer.from(row.hex,'hex')}));
const targetedSkills=decoded.filter(item=>item.bytes[0]===0xc1&&item.bytes.length===9&&item.bytes[2]===0x19).map(item=>({at:item.row.at,index:item.index,skill:item.bytes.readUInt16BE(3),source:item.bytes.readUInt16BE(5)&0x7fff,target:item.bytes.readUInt16BE(7)&0x7fff}));
const damageFrames=decoded.filter(item=>item.bytes[0]===0xc1&&item.bytes.length===14&&item.bytes[2]===0xdc).map(item=>({at:item.row.at,index:item.index,victim:item.bytes.readUInt16BE(3)&0x7fff,hp:item.bytes.readUInt16BE(5)+(item.bytes.readUInt16BE(10)<<16),sd:item.bytes.readUInt16BE(8)+(item.bytes.readUInt16BE(12)<<16)}));
function correlation(windowMs){
 const rows=damageFrames.map(damage=>{
  const candidates=targetedSkills.filter(skill=>skill.target===damage.victim&&skill.index<damage.index&&damage.at-skill.at>=0&&damage.at-skill.at<=windowMs);
  const sources=[...new Set(candidates.map(item=>item.source))];
  return {...damage,candidates:candidates.length,sources};
 });
 return {windowMs,total:rows.length,unmatched:rows.filter(row=>row.sources.length===0).length,unique:rows.filter(row=>row.sources.length===1).length,ambiguous:rows.filter(row=>row.sources.length>1).length,uniqueMatchingFinalKiller:rows.filter(row=>row.sources.length===1&&deaths.some(death=>death.event_kind==='death'&&death.victim_id===row.victim&&death.killer_id===row.sources[0]&&death.at-row.at>=0&&death.at-row.at<=5000)).length};
}
console.log(JSON.stringify({packets:packets.length,multiPackets:packets.filter(row=>row.count>1).length,entries:parsed.reduce((sum,value)=>sum+(value?.length||0),0),additionalEntriesBeyondFirst:multiEntries,structurallyMalformed:malformed,malformedReasonCounts:Object.entries(malformedReasons.reduce((map,item)=>{const key=`${item.reason}/${item.trailing||item.remaining}/${item.trailingHex||''}`;map[key]=(map[key]||0)+1;return map;},{})),malformedExamples:packets.filter((_,index)=>parsed[index]===null).slice(0,4).map(packet=>({at:packet.at,length:packet.length,count:packet.count,...structureFailure(Buffer.from(packet.hex,'hex'))})),invalidNames:parsed.reduce((sum,value)=>sum+(value?.filter(entry=>!entry.name).length||0),0),selfDeaths,namedSelfDeaths:selfDeaths.filter(row=>row.name).length,unknownSelfDeaths:selfDeaths.filter(row=>!row.name).length,targetedSkillFrames:targetedSkills.length,damageFrames:damageFrames.length,targetedSkillCorrelation:[50,100,250,500,1000].map(correlation)},null,2));
