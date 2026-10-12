'use strict';
const ValuableFilters = [
 ...['Chaos','Bless','Soul','Life','Creation','Harmony','Guardian','Goldsmith','Ancient Harmony','Luck'].map(name=>({id:'jewel-'+name.toLowerCase().replaceAll(' ','-'),name:'Jewel of '+name,group:'Jewels'})),
 {id:'gemstone',name:'Gemstone',group:'Jewels'},{id:'satan',name:'Satan / Imp',group:'Valuables'},
 ...[5,6].flatMap(level=>[{id:'devil-eye-'+level,name:"Devil’s Eye +"+level,group:'Event ingredients'},{id:'devil-key-'+level,name:"Devil’s Key +"+level,group:'Event ingredients'},{id:'archangel-scroll-'+level,name:'Scroll of Archangel +'+level,group:'Event ingredients'}]),
 ...[6,7].map(level=>({id:'blood-bone-'+level,name:'Blood Bone +'+level,group:'Event ingredients'})),
 {id:'splinter-armor',name:'Splinter of Armor',group:'Valuables'},{id:'blessing-guardian',name:'Blessing of Guardian',group:'Valuables'},{id:'claw-beast',name:'Claw of Beast',group:'Valuables'}
];
class QuestHelper {
 static profile(){return {target:'',objective:'kills',dropChance:null,questNumber:null,required:null,completed:0,enemyHp:null,enemyDefense:null,enemyMin:null,enemyMax:null,enemyHits:null,enemyReduction:null,dps:null,incomingDps:null,healing:0,betweenKills:0,travel:0,useTargetDps:false,solo:false,flatDefense:false,mainCompleted:null,dailyCompleted:0,dailyDate:'',benchmarkKey:null};}
 static defaults(){return {lootFilters:ValuableFilters.map(item=>item.id),minimap:{enabled:false,locked:false,opacity:.9,x:null,y:null,size:280,zoom:1,showMobs:true,showLoot:true},quests:{kind:'master',profiles:{master:this.profile(),random:this.profile()},trials:[]}};}
 static validate(s){
  const ids=ValuableFilters.map(item=>item.id),n=(v,max=1e12)=>v===null||Number.isFinite(v)&&v>=0&&v<=max;
  if(!s||!Array.isArray(s.lootFilters)||s.lootFilters.some(id=>!ids.includes(id))||new Set(s.lootFilters).size!==s.lootFilters.length)throw Error('Invalid valuable filters.');
  const m=s.minimap,q=s.quests;
  if(!m||['enabled','locked','showMobs','showLoot'].some(k=>typeof m[k]!=='boolean')||!Number.isFinite(m.opacity)||m.opacity<.5||m.opacity>1||![200,240,280,320,360,400].includes(m.size)||![1,2,4,8].includes(m.zoom)||['x','y'].some(k=>m[k]!==null&&(!Number.isFinite(m[k])||Math.abs(m[k])>100000)))throw Error('Invalid minimap preferences.');
  if(!q||!['master','random'].includes(q.kind)||!q.profiles||!Array.isArray(q.trials)||q.trials.length>50)throw Error('Invalid quest helper.');
  for(const kind of ['master','random']){const p=q.profiles[kind];if(!p||typeof p.target!=='string'||p.target.length>100||!['kills','drops'].includes(p.objective)||!n(p.dropChance,100)||typeof p.dailyDate!=='string'||p.dailyDate.length>10||p.benchmarkKey!==null&&(typeof p.benchmarkKey!=='string'||p.benchmarkKey.length>10000)||['useTargetDps','solo','flatDefense'].some(k=>typeof p[k]!=='boolean')||['enemyHp','enemyDefense','enemyMin','enemyMax','enemyHits','dps','incomingDps'].some(k=>!n(p[k]))||!n(p.enemyReduction,100)||['healing','betweenKills','travel'].some(k=>p[k]===null||!n(p[k]))||['questNumber','required','completed','mainCompleted','dailyCompleted'].some(k=>p[k]!==null&&(!Number.isSafeInteger(p[k])||p[k]<0||p[k]>1000000))||p.completed===null||p.dailyCompleted===null||p.required!==null&&p.required<1||p.required!==null&&p.completed>p.required)throw Error('Invalid quest scenario.');}
  if(q.trials.some(t=>!t||typeof t.key!=='string'||t.key.length>10000||!Number.isSafeInteger(t.wins)||!Number.isSafeInteger(t.losses)||t.wins<0||t.losses<0||t.wins+t.losses>1000000))throw Error('Invalid quest attempts.');
  return s;
 }
 static parseProgress(text){const m=text.trim().match(/^\[(R?Quest)\]\s+Killed\s+(.+?)\s*\[(\d{1,7})\/(\d{1,7})\]$/i);if(!m)return null;const completed=Number(m[3]),required=Number(m[4]);return required>0&&required<=1000000&&completed<=required&&m[2].length<=100?{kind:m[1].toLowerCase()==='rquest'?'random':'master',target:m[2],completed,required}:null;}
 static sameTarget(a,b){const name=v=>String(v??'').trim().toLowerCase().replace(/\s+/g,' '),alias=v=>v==='iron wheels'?'iron wheel':v;return alias(name(a))===alias(name(b));}
 static measurementKey(p,build){return JSON.stringify({target:p.target.trim().toLowerCase(),enemyHp:p.enemyHp,enemyDefense:p.enemyDefense,enemyReduction:p.enemyReduction,build:build?.fingerprint??null});}
 static estimate(p,build,benchmark){
  const sameTarget=benchmark?.active&&this.sameTarget(benchmark.name,p.target);
  const confirmed=p.benchmarkKey===this.measurementKey(p,build);
  const dps=p.useTargetDps?(p.solo&&sameTarget&&benchmark.dps>0?benchmark.dps:null):(confirmed&&p.dps>0?p.dps:null);
  const missing=[];if(!p.target)missing.push('Target monster');if(!(p.enemyHp>0))missing.push('Enemy HP');if(!(dps>0))missing.push(p.useTargetDps?'Matching solo target DPS':'Your measured DPS');if(p.required===null)missing.push('Required objectives');
  let incoming=confirmed?p.incomingDps:null,source='entered post-defense DPS';
  if(incoming===null&&p.flatDefense&&p.enemyMin!==null&&p.enemyMax!==null&&p.enemyMax>=p.enemyMin&&p.enemyHits>0&&build?.defense!==null&&build?.defense!==undefined&&build.reduction!==null&&build.reduction!==undefined){incoming=Math.max(1,(p.enemyMin+p.enemyMax)/2-build.defense)*(1-build.reduction/100)*p.enemyHits;source='assumed ordinary hits';}
  const remaining=p.required===null?null:Math.max(0,p.required-p.completed),kills=remaining===0?0:p.objective==='drops'?(p.dropChance>0&&remaining!==null?Math.ceil(remaining*100/p.dropChance):null):remaining,perKill=p.enemyHp>0&&dps>0?p.enemyHp/dps:null;
  if(p.objective==='drops'&&!(p.dropChance>0)&&remaining!==0)missing.push('Quest drop chance');
  const fight=kills===0?0:kills===null||perKill===null?null:kills*perKill,time=kills===0?0:fight===null?null:fight+Math.max(0,kills-1)*p.betweenKills+p.travel;
  const net=incoming===null?null:Math.max(0,incoming-p.healing),survival=build?.hp>0&&net!==null?(net>0?build.hp/net:Infinity):null;
  const readiness=remaining===0?'complete':perKill===null||survival===null?'insufficient':survival<=perKill?'risk':'one-kill-margin';
  const key=JSON.stringify({kind:p.kind,target:p.target,objective:p.objective,dropChance:p.dropChance,required:p.required,questNumber:p.questNumber,enemyHp:p.enemyHp,enemyDefense:p.enemyDefense,enemyReduction:p.enemyReduction,enemyMin:p.enemyMin,enemyMax:p.enemyMax,enemyHits:p.enemyHits,dps:p.useTargetDps?'solo-target':p.dps,incoming:p.incomingDps,healing:p.healing,betweenKills:p.betweenKills,flatDefense:p.flatDefense,build:build?.fingerprint??null});
  return {dps,missing,remaining,kills,perKill,time,fight,incoming,source,survival,readiness,key};
 }
 static success(trial){const n=(trial?.wins||0)+(trial?.losses||0);if(!n)return null;const p=trial.wins/n,z=1.96,d=1+z*z/n,c=(p+z*z/(2*n))/d,r=z*Math.sqrt(p*(1-p)/n+z*z/(4*n*n))/d;return {rate:p*100,low:(c-r)*100,high:(c+r)*100,attempts:n};}
 static mapPoint(x,y,hero,zoom,size){const span=256/zoom,cx=hero?.x??128,cy=hero?.y??128,ox=zoom===1?0:Math.max(0,Math.min(256-span,cx-span/2)),oy=zoom===1?0:Math.max(0,Math.min(256-span,cy-span/2));return {x:(x-ox)*size/span,y:size-(y-oy)*size/span,ox,oy,span};}
}
window.ValuableFilters=ValuableFilters;window.QuestHelper=QuestHelper;
