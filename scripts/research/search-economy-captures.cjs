// Searches saved decoded MU frames only. No live capture or server requests.
const fs=require('node:fs'),path=require('node:path');
const files=process.argv.slice(2);if(!files.length)throw Error('Pass saved decoded JSONL files.');
const reports=files.map(file=>{let frames=0;const rateOverrides=[],lotteryMessages=[];
 for(const line of fs.readFileSync(file,'utf8').replace(/^\uFEFF/,'').split(/\r?\n/).filter(Boolean)){
  const r=JSON.parse(line),hex=String(r.Hex||r.hex||'').toUpperCase();if(!/^(?:[A-F0-9]{2})+$/.test(hex))continue;frames++;
  const b=Buffer.from(hex,'hex'),head=b[0]===0xc1?2:b[0]===0xc2?3:null;if(head===null)continue;
  if(b.length>head+2&&b[head]===0xfb&&b[head+1]===0x0c)rateOverrides.push({hex,rateByte:b[head+2],at:r.Utc||r.utc});
  if(b[0]===0xc1&&b[2]===0x0d&&b.length>=14){const text=b.subarray(13).toString('utf8').replace(/\0.*$/s,'');if(/lottery|jackpot/i.test(text))lotteryMessages.push({hex,text,at:r.Utc||r.utc,local:r.local??null});}
 }
 return {file,frames,rateOverrides,lotteryMessages};
});
const folder=path.resolve('artifacts/economy-research');fs.mkdirSync(folder,{recursive:true});fs.writeFileSync(path.join(folder,'saved-capture-search.json'),JSON.stringify(reports,null,2)+'\n');console.log(JSON.stringify(reports,null,2));
