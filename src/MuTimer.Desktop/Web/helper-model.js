'use strict';
const ValuableFilters = [
 ...['Chaos','Bless','Soul','Life','Creation','Harmony','Guardian','Goldsmith','Ancient Harmony','Luck'].map(name=>({id:'jewel-'+name.toLowerCase().replaceAll(' ','-'),name:'Jewel of '+name,group:'Jewels'})),
 {id:'gemstone',name:'Gemstone',group:'Jewels'},{id:'satan',name:'Satan / Imp',group:'Valuables'},
 ...[5,6].flatMap(level=>[{id:'devil-eye-'+level,name:"Devil’s Eye +"+level,group:'Event ingredients'},{id:'devil-key-'+level,name:"Devil’s Key +"+level,group:'Event ingredients'},{id:'archangel-scroll-'+level,name:'Scroll of Archangel +'+level,group:'Event ingredients'}]),
 ...[6,7].map(level=>({id:'blood-bone-'+level,name:'Blood Bone +'+level,group:'Event ingredients'})),
 {id:'splinter-armor',name:'Splinter of Armor',group:'Valuables'},{id:'blessing-guardian',name:'Blessing of Guardian',group:'Valuables'},{id:'claw-beast',name:'Claw of Beast',group:'Valuables'}
];
class CompanionSettings {
 static defaults(){return {lootFilters:ValuableFilters.map(item=>item.id),pickup:{intervalMs:800,retryMs:2000,radius:3,useFilters:true},minimap:{enabled:false,locked:false,opacity:.9,x:null,y:null,size:280,zoom:1,showMobs:true,showLoot:true}};}
 static validate(s){
  const ids=ValuableFilters.map(item=>item.id);
  if(!s||!Array.isArray(s.lootFilters)||s.lootFilters.some(id=>!ids.includes(id))||new Set(s.lootFilters).size!==s.lootFilters.length)throw Error('Invalid valuable filters.');
  s.pickup??=this.defaults().pickup;
  const p=s.pickup;if(!p||typeof p.useFilters!=='boolean'||!Number.isInteger(p.intervalMs)||p.intervalMs<250||p.intervalMs>5000||!Number.isInteger(p.retryMs)||p.retryMs<500||p.retryMs>15000||!Number.isFinite(p.radius)||p.radius<.5||p.radius>3)throw Error('Invalid pickup timing or radius.');
  const m=s.minimap;
  if(!m||['enabled','locked','showMobs','showLoot'].some(k=>typeof m[k]!=='boolean')||!Number.isFinite(m.opacity)||m.opacity<.5||m.opacity>1||![200,240,280,320,360,400].includes(m.size)||![1,2,4,8].includes(m.zoom)||['x','y'].some(k=>m[k]!==null&&(!Number.isFinite(m[k])||Math.abs(m[k])>100000)))throw Error('Invalid minimap preferences.');
  return s;
 }
 static mapPoint(x,y,hero,zoom,size){const span=256/zoom,cx=hero?.x??128,cy=hero?.y??128,ox=zoom===1?0:Math.max(0,Math.min(256-span,cx-span/2)),oy=zoom===1?0:Math.max(0,Math.min(256-span,cy-span/2));return {x:(x-ox)*size/span,y:size-(y-oy)*size/span,ox,oy,span};}
}
window.ValuableFilters=ValuableFilters;window.CompanionSettings=CompanionSettings;
