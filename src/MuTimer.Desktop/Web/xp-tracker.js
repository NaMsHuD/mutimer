'use strict';
class XpTracker {
  constructor(){this.reset();}
  reset(){this.last=null;this.identity=null;this.samples=[];this.seconds=0;this.gained=0;this.lost=0;this.message='Connect the client to measure XP.';}
  observe(player,at){
    if(!player){this.last=null;this.message='Observation paused; offline gaps are excluded.';return;}
    if(!Number.isSafeInteger(player.xp)||player.xp<0||!Number.isSafeInteger(at))return;
    const identity=`${player.session}:${player.class_id}`;
    if(this.identity!==identity||(this.last&&player.level<this.last.player.level)){this.reset();this.identity=identity;this.message='New character or level reset; measuring a new session.';}
    if(this.last){const ms=at-this.last.at;
      if(ms>0&&ms<=5000){const delta=player.xp-this.last.player.xp;this.seconds+=ms/1000;this.gained+=Math.max(0,delta);this.lost+=Math.max(0,-delta);this.samples.push({at,seconds:ms/1000,delta});this.message='Observed normal XP · gaps excluded.';}
      else this.message='Sampling gap excluded; resumed from a fresh baseline.';
    }
    this.last={player:{...player},at};this.samples=this.samples.filter(sample=>sample.at>=at-300000);
  }
  metrics(){const active=this.last!==null, recentSeconds=this.samples.reduce((sum,item)=>sum+item.seconds,0), net=this.gained-this.lost;
    const rate=recentSeconds>=30?this.samples.reduce((sum,item)=>sum+item.delta,0)/recentSeconds*3600:null;
    const remaining=this.last?Math.max(0,this.last.player.next_xp-this.last.player.xp):0;
    return {active,gained:this.gained,lost:this.lost,net,seconds:this.seconds,rate:active?rate:null,sessionRate:this.seconds>=30?net/this.seconds*3600:null,projection:active?rate:null,
      nextSeconds:active&&rate>0&&remaining>0?remaining/rate*3600:null,message:this.message};}
}
window.XpTracker=XpTracker;
