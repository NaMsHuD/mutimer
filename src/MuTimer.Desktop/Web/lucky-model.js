'use strict';
(function(root){
 class LuckyRankingModel {
  static defaults(){return {notifications:'auto',closingPercent:10,audio:false};}
  static validate(settings){if(!settings||!['auto','on','off'].includes(settings.notifications)||![5,10,25].includes(settings.closingPercent)||typeof settings.audio!=='boolean')throw Error('Invalid Lucky of the Day settings.');}
  static rows(rows){if(!Array.isArray(rows)||rows.length!==3)throw Error('The website must provide all three leaders.');const names=new Set();return rows.map((r,i)=>{if(!r||r.rank!==i+1||typeof r.name!=='string'||!r.name.trim()||r.name.length>32||/[\u0000-\u001f<>]/.test(r.name)||!Number.isFinite(r.rating)||r.rating<0||r.rating>Number.MAX_SAFE_INTEGER||names.has(r.name.trim().toLowerCase())||(i&&rows[i-1].rating<r.rating))throw Error('Invalid leaderboard rows.');names.add(r.name.trim().toLowerCase());return {rank:r.rank,name:r.name.trim(),rating:r.rating};});}
  constructor(){this.current=null;this.previous=null;this.character='';this.armedName='';this.lastClosingAt=0;this.history=[];this.baselinePending=false;}
  connect(name){name=typeof name==='string'?name.trim():'';if(name.toLowerCase()!==this.character.toLowerCase()){this.armedName='';this.lastClosingAt=0;this.previous=null;this.baselinePending=true;}this.character=name;if(this.character&&this.current&&Date.now()-this.current.at<300000&&this.mine())this.armedName=this.character.toLowerCase();}
  mine(rows=this.current?.rows){return rows?.find(r=>r.name.toLowerCase()===this.character.toLowerCase())||null;}
  enabled(settings){return settings.notifications==='on'||settings.notifications==='auto'&&!!this.character&&this.armedName===this.character.toLowerCase();}
  update(rows,at,settings){
   LuckyRankingModel.validate(settings);rows=LuckyRankingModel.rows(rows);if(!Number.isFinite(at)||at<=0)throw Error('Invalid leaderboard observation time.');
   if(this.current&&at<=this.current.at)return [];
   const old=this.baselinePending?null:this.current,me=this.mine(rows),oldMe=this.mine(old?.rows),alerts=[];this.baselinePending=false;
   if(me&&this.character)this.armedName=this.character.toLowerCase();
   this.previous=old;this.current={rows,at};this.history.push(this.current);this.history=this.history.slice(-180);
   if(!old||!this.enabled(settings))return alerts;
   // Broad rating decreases can be a daily reset or correction. Start a new baseline.
   const common=rows.filter(r=>old.rows.some(p=>p.name.toLowerCase()===r.name.toLowerCase()));
   const reset=common.length>=2&&common.every(r=>r.rating<old.rows.find(p=>p.name.toLowerCase()===r.name.toLowerCase()).rating);
   if(reset){this.lastClosingAt=0;return [];}
   if(oldMe?.rank!==me?.rank&&(oldMe||me))alerts.push({kind:'rank',message:!me?`${this.character} left the Top 3 (was #${oldMe.rank}).`:!oldMe?`${this.character} entered the Top 3 at #${me.rank}.`:`${this.character} moved from #${oldMe.rank} to #${me.rank}.`});
   if(!alerts.length&&old.rows[0].name!==rows[0].name)alerts.push({kind:'leader',message:`${rows[0].name} is now #1 with ${rows[0].rating.toLocaleString('en-GB')} rating.`});
   if(!alerts.length&&me&&me.rank<3){
    const rival=rows[me.rank],priorRival=old.rows.find(r=>r.name.toLowerCase()===rival.name.toLowerCase());
    if(oldMe&&priorRival){const before=oldMe.rating-priorRival.rating,gap=me.rating-rival.rating;
     if(before>0&&gap<before&&gap<=before*(1-settings.closingPercent/100)&&(!this.lastClosingAt||at-this.lastClosingAt>=300000)){
      alerts.push({kind:'closing',message:`${rival.name} is catching up: your lead is ${gap.toLocaleString('en-GB')} (was ${before.toLocaleString('en-GB')}).`});this.lastClosingAt=at;
     }
    }
   }
   if(!alerts.length&&settings.notifications==='on'&&rows.some((r,i)=>r.name!==old.rows[i].name))alerts.push({kind:'top3',message:`Top 3 changed: ${rows.map(r=>`#${r.rank} ${r.name}`).join(' · ')}.`});
   return alerts;
  }
 }
 root.LuckyRankingModel=LuckyRankingModel;if(typeof module!=='undefined')module.exports=LuckyRankingModel;
})(typeof window!=='undefined'?window:globalThis);
