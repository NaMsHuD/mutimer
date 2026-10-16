'use strict';
class PremiumSettings {
  static defaults(old={}) {
    return {
      appearance:{preset:'violet',primary:old.settings?.accent||'#ae78f0',secondary:'#538cff',font:'system',galaxy:true,galaxyRevision:2,particleDensity:.72,scale:1,glow:true,textGlow:false,fadeIn:true,fadeOut:false,ripple:true,splash:false,gradient:false,hover:true,blur:false,transparency:.7,blurPixels:12,rgb:false,speed:.8,intensity:.7,globalShortcuts:false},
      character:{enabled:false,dock:true,side:'right',topmost:false,x:null,y:null,width:370,height:690,lighting:.85,background:'#101017',glow:false,particles:false,idle:false,spin:false,modelId:'',modelName:'',assetId:'',assetName:''},
      notifications:{expanded:false,enabled:true,preset:'bottom-right',monitor:'primary',x:null,y:null,opacity:.94,scale:1,displaySeconds:7,glow:true,color:'#ae78f0',background:'#14121e',animation:'fade-slide',stack:true,quietEnabled:false,quietStart:'23:00',quietEnd:'07:00',bossWarnings:[old.settings?.leadSeconds??180],eventWarnings:[old.eventSettings?.leadSeconds??180],repeat:false,repeatSeconds:120,repeatLimit:2,bossMessage:'{boss} · {map} {server} · expected in {remaining}',eventMessage:'{event} · {phase} in {remaining} {map}',eventMessages:{},bossDisabled:[]},
      names:{resolve:false},
      deaths:{enabled:false,packetCapture:false,expanded:false,autoPopup:false,opacity:.94,scale:1,duration:12,animation:"fade-slide",sound:false,x:null,y:null,records:[]},
      dps:{scale:1,background:"#14121e",color:"#58bbff",textColor:"#e4e7f2",blur:false,shortcut:false,estimateGear:false,limit:5,sort:"distance",expanded:false,columns:["name","class","level","distance","dps","damage"]}
    };
  }
  static migrate(value,old={}) {
    const defaults=this.defaults(old);
    if(value!==undefined&&(!value||typeof value!=='object'||Array.isArray(value)))throw Error('Invalid companion preferences.');
    const result={...defaults,...value};
    for(const key of Object.keys(defaults)){
      if(value?.[key]!==undefined&&(!value[key]||typeof value[key]!=='object'||Array.isArray(value[key])))throw Error('Invalid companion preference group.');
      result[key]={...defaults[key],...value?.[key]};
    }
    if(value?.appearance&&value.appearance.galaxyRevision===undefined)Object.assign(result.appearance,{galaxyRevision:2,particleDensity:Math.max(.72,result.appearance.particleDensity),intensity:Math.max(.62,result.appearance.intensity),transparency:Math.min(.74,result.appearance.transparency)});
    return this.validate(result);
  }
  static validate(s) {
    const bool=(o,keys)=>{if(keys.some(k=>typeof o[k]!=='boolean'))throw Error('Invalid companion toggle.');};
    const num=(o,k,lo,hi)=>{if(!Number.isFinite(o[k])||o[k]<lo||o[k]>hi)throw Error('Invalid '+k+' value.');};
    const color=v=>typeof v==='string'&&/^#[a-fA-F0-9]{6}$/.test(v);
    const position=o=>{for(const k of ['x','y'])if(o[k]!==null&&(!Number.isFinite(o[k])||Math.abs(o[k])>100000))throw Error('Invalid window position.');};
    const a=s.appearance,c=s.character,n=s.notifications;
    if(!a||!c||!n||!s.names)throw Error('Incomplete companion preferences.');
    bool(a,['galaxy','glow','textGlow','fadeIn','fadeOut','ripple','splash','gradient','hover','blur','rgb','globalShortcuts']);
    if(a.galaxyRevision!==2||!color(a.primary)||!color(a.secondary)||!['violet','ice','minimal','custom'].includes(a.preset)||!['system','humanist','condensed','editorial','mono'].includes(a.font))throw Error('Invalid appearance colors or font.');
    num(a,'particleDensity',0,1);num(a,'scale',.8,1.3);num(a,'speed',.25,2);num(a,'intensity',0,1);num(a,'transparency',.5,1);num(a,'blurPixels',0,20);
    bool(c,['enabled','dock','topmost','glow','particles','idle','spin']);position(c);
    if(!['left','right'].includes(c.side)||!color(c.background)||typeof c.modelId!=='string'||(c.modelId!==''&&!/^[a-f0-9]{64}\.obj$/.test(c.modelId))||typeof c.modelName!=='string'||c.modelName.length>255)throw Error('Invalid character preferences.');
    if(typeof c.assetId!=='string'||(c.assetId!==''&&!/^[a-f0-9]{64}\.zip$/.test(c.assetId))||typeof c.assetName!=='string'||c.assetName.length>255)throw Error('Invalid character asset pack.');
    num(c,'width',300,900);num(c,'height',420,1200);num(c,'lighting',.2,1.5);
    bool(n,['expanded','enabled','glow','stack','quietEnabled','repeat']);position(n);
    if(!['top-left','top-right','bottom-left','bottom-right','center','custom'].includes(n.preset)||typeof n.monitor!=='string'||n.monitor.length>100||!color(n.color)||!color(n.background)||!['none','fade','fade-slide'].includes(n.animation))throw Error('Invalid notification appearance.');
    num(n,'opacity',.4,1);num(n,'scale',.75,1.5);num(n,'displaySeconds',2,30);num(n,'repeatSeconds',30,1800);num(n,'repeatLimit',1,5);
    for(const k of ['quietStart','quietEnd'])if(!/^(?:[01]\d|2[0-3]):[0-5]\d$/.test(n[k]))throw Error('Invalid quiet hours.');
    for(const k of ['bossWarnings','eventWarnings'])if(!Array.isArray(n[k])||n[k].length<1||n[k].length>6||n[k].some(v=>!Number.isInteger(v)||v<0||v>86400)||new Set(n[k]).size!==n[k].length)throw Error('Use one to six distinct warning times.');
    for(const k of ['bossMessage','eventMessage'])if(typeof n[k]!=='string'||n[k].length>300||n[k].includes('\0'))throw Error('Invalid reminder message.');
    if(!n.eventMessages||Array.isArray(n.eventMessages)||typeof n.eventMessages!=='object'||Object.keys(n.eventMessages).length>20||Object.entries(n.eventMessages).some(([k,v])=>!/^[a-z0-9-]{1,60}$/.test(k)||typeof v!=='string'||v.length>300||v.includes('\0')))throw Error('Invalid event messages.');
    if(!Array.isArray(n.bossDisabled)||n.bossDisabled.length>100||n.bossDisabled.some(v=>typeof v!=='string'||v.length>160)||new Set(n.bossDisabled).size!==n.bossDisabled.length)throw Error('Invalid disabled boss reminders.');
    bool(s.names,['resolve']);const d=s.dps;bool(d,['blur','shortcut','estimateGear','expanded']);if(![5,10,15,20,0].includes(d.limit)||!['distance','dps'].includes(d.sort))throw Error('Invalid nearby player preferences.');const death=s.deaths;bool(death,['enabled','packetCapture','expanded','autoPopup','sound']);position(death);num(death,'opacity',.4,1);num(death,'scale',.75,1.5);num(death,'duration',2,60);if(!['none','fade','fade-slide'].includes(death.animation)||!Array.isArray(death.records)||death.records.length>5||death.records.some(r=>!r||typeof r.id!=='string'||r.id.length>160||!Number.isSafeInteger(r.at)||typeof r.confirmed_pvp!=='boolean'||typeof r.source!=='string'||r.source.length>160||r.damage_samples!==undefined&&(!Array.isArray(r.damage_samples)||r.damage_samples.length>60)))throw Error('Invalid death history.');num(d,'scale',.75,2);for(const k of ['background','color','textColor'])if(!color(d[k]))throw Error('Invalid DPS overlay color.');if(!Array.isArray(d.columns)||d.columns.length<1||d.columns.length>6||new Set(d.columns).size!==d.columns.length||d.columns.some(k=>!['name','class','level','distance','dps','damage'].includes(k)))throw Error('Choose at least one valid player column.');return s;
  }
  static warnings(text){const values=text.split(',').map(v=>Number(v.trim())*60);if(!text.trim()||values.some(v=>!Number.isInteger(v)||v<0||v>86400)||values.length>6||new Set(values).size!==values.length)throw Error('Enter up to six different minutes, for example 15, 5, 1, 0.');return values.sort((a,b)=>b-a);}
  static quiet(n,minute){if(!n.quietEnabled)return false;const value=t=>Number(t.slice(0,2))*60+Number(t.slice(3));const a=value(n.quietStart),b=value(n.quietEnd);return a===b||(a<b?minute>=a&&minute<b:minute>=a||minute<b);}
}

class ReceivedNameResolver {
  constructor(){this.cache=new Map();this.context=null;this.rows=[];this.at=0;}
  clear(){this.cache.clear();this.context=null;this.rows=[];this.at=0;}
  observe(message,enabled,now=Date.now()) {
    if(!message?.world_active||typeof message.session!=='string'||!Number.isSafeInteger(message.at)||Math.abs(now-message.at)>5000){this.clear();return [];}
    const context=`${message.session}:${message.map}:${message.server?.key??''}`;
    if(context!==this.context){this.clear();this.context=context;}
    if(!enabled)this.cache.clear();
    const seen=new Set(),players=Array.isArray(message.players)?message.players.slice(0,400):[];
    this.rows=players.filter(p=>Number.isInteger(p.id)&&p.id>=0&&p.id<=32767&&!seen.has(p.id)&&seen.add(p.id)).map(p=>{
      const name=typeof p.received_name==='string'&&p.received_name.length<=32?p.received_name:null;
      const hidden=p.name_is_unknown===true||name?.trim().toLowerCase()==='unknown';
      if(hidden){this.cache.delete(p.id);return {...p,name:name||'Unknown',received_name:name||'Unknown',status:enabled?'Client concealed name':'Original received name'};}
      if(name?.trim()){if(enabled)this.cache.set(p.id,{name,at:now});return {...p,name,status:'Received from client'};}
      const prior=enabled?this.cache.get(p.id):null;
      return {...p,name:prior&&now-prior.at<=2000?prior.name:null,status:prior&&now-prior.at<=2000?'Last received · temporary missing sample':'Awaiting name data'};
    });
    for(const id of this.cache.keys())if(!seen.has(id))this.cache.delete(id);
    this.at=now;return this.rows;
  }
  current(now=Date.now()){if(now-this.at>3000){this.clear();return [];}return this.rows;}
}
window.PremiumSettings=PremiumSettings;window.ReceivedNameResolver=ReceivedNameResolver;
