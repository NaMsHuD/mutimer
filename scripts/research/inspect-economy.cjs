// Offline inspection of the user's installed client. Never launches or attaches to the game.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const game=process.argv[2]||'C:/Games/Bless Reforged',output=path.resolve(process.argv[3]||'artifacts/economy-research');fs.mkdirSync(output,{recursive:true});
const hash=b=>crypto.createHash('sha256').update(b).digest('hex'),main=fs.readFileSync(path.join(game,'Main.exe'));
if(hash(main)!=='9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6')throw Error('Unsupported executable; this analysis is exact-build only.');
const pe=main.readUInt32LE(60),table=pe+24+main.readUInt16LE(pe+20),sections=Array.from({length:main.readUInt16LE(pe+6)},(_,i)=>{const o=table+i*40;return {name:main.subarray(o,o+8).toString().replace(/\0/g,''),rva:main.readUInt32LE(o+12),size:main.readUInt32LE(o+16),offset:main.readUInt32LE(o+20)}});
function va(offset){const s=sections.find(s=>offset>=s.offset&&offset<s.offset+s.size);return s?0x400000+s.rva+offset-s.offset:null;}
function refs(address){if(address===null)return[];const needle=Buffer.alloc(4);needle.writeUInt32LE(address);let i=0,r=[];while((i=main.indexOf(needle,i))>=0){const address=va(i);if(address!==null)r.push(address.toString(16).padStart(8,'0'));i++;}return r;}
const strings=[],pattern=/[\x20-\x7e]{5,}/g,raw=main.toString('latin1');let match;
while((match=pattern.exec(raw)))if(/lottery|jackpot|feeding|itembag|chaos|mix\.bmd|success.*rate|drop.*rate|rate.*drop|\brand\b|\bsrand\b|GenRandom/i.test(match[0]))strings.push({offset:match.index,va:va(match.index)?.toString(16),text:match[0],refs:refs(va(match.index))});
fs.writeFileSync(path.join(output,'exe-strings.json'),JSON.stringify(strings,null,2));
const textBytes=fs.readFileSync(path.join(game,'Data/Local/Text.bmd')),texts=[];let position=6;
while(position<textBytes.length){if(position+8>textBytes.length)throw Error('Truncated text header');const id=textBytes.readUInt32LE(position),length=textBytes.readUInt32LE(position+4);position+=8;if(id>50000||length>10000||position+length>textBytes.length)throw Error('Invalid text record at '+position);const bytes=Buffer.from(textBytes.subarray(position,position+length));position+=length;for(let i=0;i<bytes.length;i++)bytes[i]^=[0xfc,0xcf,0xab][i%3];texts.push({id,text:bytes.toString('utf8').replace(/\0+$/,'')});}
const relevant=texts.filter(r=>/lotter|chaos|success|probab|random|drop rate|chance|jackpot|mixing|combination/i.test(r.text));
fs.writeFileSync(path.join(output,'text-records.json'),JSON.stringify(relevant,null,2));
const textMap=new Map(texts.map(t=>[t.id,t.text])),mix=fs.readFileSync(path.join(game,'Data/Local/mix.bmd'));
const xor=bytes=>Buffer.from(bytes.map((value,i)=>value^[0xfc,0xcf,0xab][i%3]));
if(mix.length<56)throw Error('Truncated mix header');
const header=xor(mix.subarray(0,56)),counts=Array.from({length:14},(_,i)=>header.readInt32LE(i*4));
if(counts.some(n=>n<0||n>1000)||56+counts.reduce((a,b)=>a+b,0)*656!==mix.length)throw Error('Unsupported mix file layout');
const operations={0:'NUMBER',1:'+',2:'-',3:'*',4:'/',5:'(',6:')',7:'INT',32:'MAX_RATE',33:'ITEM_VALUE',34:'WING_VALUE',35:'EXCELLENT_VALUE',36:'EQUIPMENT_VALUE',37:'SET_VALUE',38:'FIRST_ITEM_LEVEL',39:'NON_JEWEL_VALUE',64:'LUCK_BONUS'};
const recipes=[];let cursor=56;
for(let group=0;group<counts.length;group++)for(let index=0;index<counts[group];index++){
 const fileOffset=cursor,record=xor(mix.subarray(cursor,cursor+656));cursor+=656;const i=offset=>record.readInt32LE(offset),byte=offset=>record[offset],ids=offset=>[0,4,8].map(n=>i(offset+n)),numTokens=i(64),numSources=i(652);
 if(numTokens<0||numTokens>32||numSources<0||numSources>8)throw Error('Invalid recipe bounds');
 const tokens=Array.from({length:numTokens},(_,n)=>({op:i(68+n*8),name:operations[i(68+n*8)]||'UNKNOWN',value:record.readFloatLE(72+n*8)}));
 if(tokens.some(t=>!Number.isFinite(t.value)))throw Error('Invalid rate token');
 const sources=Array.from({length:numSources},(_,n)=>{const p=332+n*40;return{typeMin:record.readInt16LE(p),typeMax:record.readInt16LE(p+2),levelMin:i(p+4),levelMax:i(p+8),optionMin:i(p+12),optionMax:i(p+16),durabilityMin:i(p+20),durabilityMax:i(p+24),countMin:i(p+28),countMax:i(p+32),specialFlags:record.readUInt32LE(p+36)}});
 recipes.push({group,index,fileOffset,mixIndex:i(0),mixId:i(4),nameTextIds:ids(8),name:ids(8).filter(id=>id!==0).map(id=>textMap.get(id)||`[text ${id}]`).join(' / '),descriptionTextIds:ids(20),adviceTextIds:ids(32),width:i(44),height:i(48),requiredLevel:i(52),zenType:String.fromCharCode(byte(56)),zenParameter:record.readUInt32LE(60),tokens,formula:tokens.map(t=>t.op===0?String(t.value):t.name).join(' '),baseRateCap:i(324),mixOption:String.fromCharCode(byte(328)),charmOption:String.fromCharCode(byte(329)),chaosCharmOption:String.fromCharCode(byte(330)),sources});
}
fs.writeFileSync(path.join(output,'mix-recipes.json'),JSON.stringify({source:'Installed Data/Local/mix.bmd; client preview data, not authoritative server outcome odds',headerBytes:56,recordBytes:656,counts,records:recipes},null,2));
const selected=recipes.filter(r=>/\+1[0-5]|horn|fenrir|wing|condor/i.test(r.name));
fs.writeFileSync(path.join(output,'mix-rate-summary.json'),JSON.stringify(selected.map(({group,index,mixId,name,formula,baseRateCap,zenType,zenParameter,charmOption})=>({group,index,mixId,name,formula,baseRateCap,zenType,zenParameter,charmOption})),null,2));
fs.writeFileSync(path.join(output,'rate-override-xrefs.json'),JSON.stringify({global:'009e3c0c',refs:refs(0x009e3c0c),packetFamily:'FB',subcode:'0C',valueOffset:4,status:'Statically traced; not a captured lottery roll or seed'},null,2));
const files=['Main.exe','Data/Local/Text.bmd','Data/Local/mix.bmd','Data/Local/Item.bmd','Data/Local/Item2.bmd','Data/Local/MonsterSkill.bmd'].map(file=>{const b=fs.readFileSync(path.join(game,file));return{file,bytes:b.length,sha256:hash(b)}});
fs.writeFileSync(path.join(output,'manifest.json'),JSON.stringify({files,text_record_count:texts.length,text_parse_end:position,text_file_bytes:textBytes.length,sections},null,2));
console.log(JSON.stringify({files,text_records:texts.length,matching_text_records:relevant.length,mixRecipes:recipes.length,mixGroups:counts,mixEnd:cursor,exe_strings:strings},null,2));
console.log(JSON.stringify(relevant.filter(r=>/lotter|jackpot|success.*rate|rate.*success|probab|chance of success/i.test(r.text)),null,2));
