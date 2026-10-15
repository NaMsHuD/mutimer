'use strict';
class QuestTracker {
 static fromOfficial(raw){
  if(!Array.isArray(raw)||!raw.length||raw.length>2000)throw Error('The official quest table is unavailable.');
  const classes=['Dark Wizard','Dark Knight','Elf','Magic Gladiator','Dark Lord'];
  const rows=raw.map(r=>{
   if(!r||typeof r.MobName!=='string'||typeof r.hint!=='string'||!/^\d+$/.test(String(r.id))||!/^\d+$/.test(String(r.MobCount))||!/^\d+$/.test(String(r.CashPoints))||!/^\d+$/.test(String(r.Stats))||![0,1].includes(Number(r.LvlUp)))throw Error('The official quest format changed.');
   if(r.CustomPrize!==null&&(!Array.isArray(r.CustomPrize)||r.CustomPrize.length!==5||r.CustomPrize.some(p=>typeof p!=='string'||p.length>250)))throw Error('Invalid class rewards.');
   const prize=r.CustomPrize?r.CustomPrize.map((p,i)=>`${classes[i]}: ${p}`).join('; '):String(r.prize).trim();
   if(!r.CustomPrize&&typeof r.prize!=='string')throw Error('Invalid quest reward.');
   const zen=!r.CustomPrize&&/\bZen$/i.test(prize);
   return this.row({id:Number(r.id),target:r.MobName.trim(),required:Number(r.MobCount),locations:r.hint.split(/,\s*/).filter(Boolean),rewards:{cash:String(r.CashPoints),stats:String(r.Stats),zen:zen?prize:'Not listed',exp:Number(r.LvlUp)?'Level-up reward (amount not published)':'Not listed',drops:zen?'Not listed':prize||'Not listed'},source:'official'});
  }).sort((a,b)=>a.id-b.id);
  if(new Set(rows.map(r=>r.id)).size!==rows.length)throw Error('Duplicate official quest number.');return rows;
 }
 static defaults(){return {catalogue:[],catalogueAt:null,profiles:[],overlay:{enabled:false,locked:false,opacity:.9,x:null,y:null},automatic:true};}
 static row(r){
  const text=(v,max)=>typeof v==='string'&&v.length<=max&&!/[\u0000-\u001f]/.test(v);
  if(!r||!Number.isSafeInteger(r.id)||r.id<1||r.id>1000000||!text(r.target,100)||!r.target.trim()||!Number.isSafeInteger(r.required)||r.required<1||r.required>1000000||!Array.isArray(r.locations)||r.locations.length>30||r.locations.some(v=>!text(v,150))||!r.rewards||['cash','zen','exp','stats','drops'].some(k=>!text(r.rewards[k],2000))||!['official','manual'].includes(r.source))throw Error('Invalid quest definition.');
  return r;
 }
 static validate(s){
  if(!s||!Array.isArray(s.catalogue)||s.catalogue.length>2000||!Array.isArray(s.profiles)||s.profiles.length>30||typeof s.automatic!=='boolean'||s.catalogueAt!==null&&(!Number.isSafeInteger(s.catalogueAt)||s.catalogueAt<=0))throw Error('Invalid quest tracker.');
  const ids=new Set();for(const r of s.catalogue){this.row(r);if(ids.has(r.id))throw Error('Duplicate quest number.');ids.add(r.id);}
  const keys=new Set();for(const p of s.profiles){if(!p||typeof p.key!=='string'||p.key.length>150||keys.has(p.key)||typeof p.name!=='string'||p.name.length>40||!Number.isSafeInteger(p.selected)||p.selected<0||p.selected>1000000||!Array.isArray(p.progress)||p.progress.length>2000)throw Error('Invalid quest profile.');keys.add(p.key);const seen=new Set();for(const r of p.progress){if(!r||!Number.isSafeInteger(r.id)||r.id<1||r.id>1000000||seen.has(r.id)||typeof r.target!=='string'||r.target.length>100||!Number.isSafeInteger(r.required)||r.required<1||r.required>1000000||!Number.isSafeInteger(r.completed)||r.completed<0||r.completed>r.required||!Number.isSafeInteger(r.at)||r.at<0||!['message','manual'].includes(r.source))throw Error('Invalid quest progress.');seen.add(r.id);}}
  const o=s.overlay;if(!o||['enabled','locked'].some(k=>typeof o[k]!=='boolean')||!Number.isFinite(o.opacity)||o.opacity<.5||o.opacity>1||['x','y'].some(k=>o[k]!==null&&(!Number.isFinite(o[k])||Math.abs(o[k])>100000)))throw Error('Invalid quest overlay.');return s;
 }
 static same(a,b){const name=v=>String(v).trim().replace(/\s+/g,' ').toLowerCase();return name(a)===name(b);}
 // Observed system messages append a literal s: Satyros -> Satyross,
 // Lord Centurion -> Lord Centurions, Iron Rider -> Iron Riders, Fortune Pouch -> Fortune Pouchs.
 // Compare against the catalogue spelling; do not stem arbitrary monster or character names.
 static target(incoming,catalogue){return this.same(incoming,catalogue)||this.same(incoming,String(catalogue)+'s');}
 static parse(text){if(/[\r\n]/.test(String(text)))return null;const m=String(text).match(/^\[(R?Quest)\] Killed ([^\[\]\r\n]{1,100}) \[(\d{1,7})\/(\d{1,7})\]$/);if(!m)return null;const completed=Number(m[3]),required=Number(m[4]);return required>0&&required<=1000000&&completed<=required?{kind:m[1]==='RQuest'?'random':'main',target:m[2].trim(),completed,required}:null;}
 constructor(){this.reset();}
 reset(){this.samples=[];this.baseline=null;this.lastAt=0;this.startedAt=null;this.observed=0;this.deaths=new Set();}
 progress(profile,row){const p=profile?.progress.find(p=>p.id===row?.id);return p&&QuestTracker.same(p.target,row.target)&&p.required===row.required?p:null;}
 set(profile,row,completed,at,source='manual'){
  if(!profile||!row||!Number.isSafeInteger(completed)||completed<0||completed>row.required||!Number.isSafeInteger(at)||at<0)throw Error('Enter a counter between zero and the required kills.');
  let p=profile.progress.find(p=>p.id===row.id);if(!p){if(profile.progress.length>=2000)throw Error('Quest history is full.');profile.progress.push(p={id:row.id});}
  Object.assign(p,{target:row.target,required:row.required,completed,at,source});if(source==='manual')this.reset();return p;
 }
 accept(profile,row,fact,at){
  if(!fact||fact.kind!=='main'||!row||!QuestTracker.target(fact.target,row.target)||fact.required!==row.required||!Number.isSafeInteger(fact.completed)||fact.completed<0||fact.completed>row.required||!Number.isSafeInteger(at)||at<0)return false;
  const old=this.progress(profile,row);if(old&&fact.completed<old.completed)return false;
  if(this.baseline&&at<this.lastAt)return false;
  const changed=!old||fact.completed!==old.completed;
  if(!this.baseline){this.baseline={at,completed:fact.completed};this.startedAt=at;}
  else if(fact.completed>this.baseline.completed){this.samples.push({at,delta:fact.completed-this.baseline.completed});this.baseline={at,completed:fact.completed};}
  this.lastAt=at;this.samples=this.samples.filter(s=>at-s.at<=300000).slice(-2000);
  this.set(profile,row,fact.completed,at,'message');return changed;
 }
 metrics(profile,row,now,active){
  const p=this.progress(profile,row),remaining=p?row.required-p.completed:null;
  if(remaining===0)return {remaining,rate:null,eta:0};
  if(!active||!this.baseline||now-this.lastAt>300000)return {remaining,rate:null,eta:null};
  const samples=this.samples.filter(s=>now-s.at<=300000),start=Math.max(this.startedAt??this.baseline.at,now-300000),elapsed=now-start;
  const kills=samples.reduce((n,s)=>n+s.delta,0),rate=elapsed>=10000&&kills>=2?kills*60000/elapsed:null;
  return {remaining,rate,eta:rate>0&&remaining!==null?remaining/rate*60000:null};
 }
 observe(fact){if(!fact||fact.capture_method!=='native-state'||fact.event!=='killed'||fact.victim?.kind!=='monster')return false;const key=String(fact.seq);if(this.deaths.has(key))return false;this.deaths.add(key);if(this.deaths.size>2000)this.deaths.delete(this.deaths.values().next().value);this.observed++;return true;}
}
if(typeof module!=='undefined')module.exports=QuestTracker;
if(typeof window!=='undefined')window.QuestTracker=QuestTracker;
