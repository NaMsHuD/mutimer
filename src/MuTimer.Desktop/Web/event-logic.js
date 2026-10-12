'use strict';
class EventLogic {
  constructor(catalogue) { this.catalogue=catalogue; this.events=catalogue.events; this.cache=new Map(); this.formatter=new Intl.DateTimeFormat('en-CA',{timeZone:'Europe/Riga',year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',second:'2-digit',hourCycle:'h23'}); }
  wall(at) {
    const parts = this.formatter.formatToParts(at);
    return Object.fromEntries(parts.filter(item=>item.type!=='literal').map(item=>[item.type,Number(item.value)]));
  }
  instant(day, clock) {
    const [hour,minute]=clock.split(':').map(Number), target=Date.UTC(day.year,day.month-1,day.day,hour,minute);
    let at=target;
    for(let i=0;i<4;i++) { const wall=this.wall(at); const seen=Date.UTC(wall.year,wall.month-1,wall.day,wall.hour,wall.minute,wall.second); const delta=target-seen; if(!delta) break; at+=delta; }
    const wall=this.wall(at);
    if(wall.year!==day.year||wall.month!==day.month||wall.day!==day.day||wall.hour!==hour||wall.minute!==minute) return null;
    // Match native standard-time choice when Riga repeats an hour in autumn.
    const later=this.wall(at+3600000); if(later.year===day.year&&later.month===day.month&&later.day===day.day&&later.hour===hour&&later.minute===minute) at+=3600000;
    return at;
  }
  slots(event,now,settings) {
    const wall=this.wall(now), base=Date.UTC(wall.year,wall.month-1,wall.day), times=settings.overrides?.[event.id]||event.times, result=[];
    const key=`${event.id}:${base}:${times.join(',')}`;if(this.cache.has(key))return this.cache.get(key);
    for(let offset=-1;offset<=1;offset++) { const date=new Date(base+offset*86400000), day={year:date.getUTCFullYear(),month:date.getUTCMonth()+1,day:date.getUTCDate()};
      for(const clock of times) { const at=this.instant(day,clock); if(at!==null)result.push({at,clock,key:`event:${event.id}:${String(day.year).padStart(4,'0')}${String(day.month).padStart(2,'0')}${String(day.day).padStart(2,'0')}-${clock.replace(':','')}`,map:event.maps?.[clock]||null}); }
    }
    result.sort((a,b)=>a.at-b.at);if(this.cache.size>100)this.cache.clear();this.cache.set(key,result);return result;
  }
  next(event,now,settings) { const slots=this.slots(event,now,settings); return slots.find(slot=>slot.at>=now)||this.slots(event,now+86400000,settings).find(slot=>slot.at>=now); }
  entry(id,player,map) {
    if(id==='chaos-castle') return map>=18&&map<=23 ? {label:`Observed floor ${map-17}`,note:'Confirmed by the current client map.'} : {label:'Server assigns your floor',note:'Strength, equipment, wins and random mode affect assignment.'};
    if(id==='blood-castle'&&map>=11&&map<=17) return {label:`Observed BC ${map-10}`,note:'Confirmed by the current client map.'};
    if(!['blood-castle','devil-square'].includes(id)) return null;
    if(!player) return {label:'Connect to read entry level',note:'Uses your observed class and character level.'};
    const event=this.events.find(item=>item.id===id), dark=[3,4].includes(player.class_id), ranges=dark?event.dark_ranges:event.normal_ranges;
    const index=ranges.findIndex(([min,max])=>player.level>=min&&player.level<=max), prefix=id==='blood-castle'?'BC':'DS';
    return index<0 ? {label:'Outside published entry levels',note:`Observed level ${player.level}. Admission is decided by the server.`} :
      {label:`Expected ${prefix} ${index+1}`,note:`Level ${player.level} · ${dark?'MG / DL ranges':'standard ranges'} · ${ranges[index][0]}–${ranges[index][1]}`};
  }
}
window.EventLogic=EventLogic;
