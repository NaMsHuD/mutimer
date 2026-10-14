'use strict';
class DpsTracker {
  constructor(){this.reset();}
  reset(){this.context=null;this.target=null;this.lastAt=null;this.seconds=0;this.total=0;this.count=0;this.compact=0;this.double=0;this.doubleDamage=0;this.eligible=0;this.doubleEligible=0;this.kinds={};this.monsters={};this.recent=[];this.hits=[];this.intervals=[];this.active=false;}
  snapshot(message){const context=message.target?`${message.session}:${message.target.id}:${message.target.type}`:null;
    if(context&&context!==this.context){this.reset();this.context=context;}
    this.active=Boolean(context);this.target=message.target;
    if(this.active&&this.lastAt!==null){const interval=(message.at-this.lastAt)/1000;if(interval>0&&interval<=5){this.seconds+=interval;this.intervals.push({at:message.at,seconds:interval});}}
    this.intervals=this.intervals.filter(item=>item.at>=message.at-30000);
    this.lastAt=this.active?message.at:null;
  }
  observe(message){if(!this.active||`${message.session}:${message.target_id}:${message.target_type}`!==this.context)return;
    for(const sample of message.samples){if(!Number.isSafeInteger(sample.damage)||sample.damage<=0||sample.damage>=0x80000000||!['normal','perfect','excellent','critical','reflect','poison','dot'].includes(sample.kind))continue;
      this.total+=sample.damage;this.count++;this.compact+=sample.compact?1:0;this.double+=sample.double_visual?1:0;this.doubleDamage+=sample.double_visual?sample.damage:0;const eligible=!sample.compact&&['normal','perfect','excellent','critical'].includes(sample.kind);this.eligible+=eligible?1:0;this.doubleEligible+=eligible&&sample.double_visual?1:0;
      const at=Number.isSafeInteger(sample.observed_at)&&Math.abs(sample.observed_at-message.at)<=1000?sample.observed_at:message.at;
      const row=this.kinds[sample.kind]??={count:0,damage:0};row.count++;row.damage+=sample.damage;this.recent.push({at,damage:sample.damage});
      this.hits.push({at,damage:sample.damage,kind:sample.kind,target:typeof sample.mob_name==='string'?sample.mob_name.slice(0,100):'Unknown'});
      const key=Number.isInteger(sample.mob_type)?String(sample.mob_type):String(message.target_type),mob=this.monsters[key]??={name:typeof sample.mob_name==='string'?sample.mob_name.slice(0,100):this.target?.name||'Monster',count:0,damage:0};mob.count++;mob.damage+=sample.damage;
    }
    this.recent=this.recent.filter(item=>item.at>=message.at-30000);
    if(this.hits.length>200)this.hits.splice(0,this.hits.length-200);
  }
  pause(){this.active=false;this.lastAt=null;}
  metrics(now){const seconds=this.intervals.filter(item=>item.at>=now-30000).reduce((sum,item)=>sum+item.seconds,0),recent=this.recent.filter(item=>item.at>=now-30000).reduce((sum,item)=>sum+item.damage,0);
    return {active:this.active,total:this.total,count:this.count,seconds:this.seconds,average:this.seconds>=3?this.total/this.seconds:null,recent:this.active&&seconds>=3?recent/seconds:null,kinds:this.kinds,double:this.double,doubleDamage:this.doubleDamage,eligible:this.eligible,doubleEligible:this.doubleEligible,compact:this.compact,monsters:this.monsters,projection:this.active&&seconds>=3?recent/seconds*3600:null};
  }
}
window.DpsTracker=DpsTracker;
