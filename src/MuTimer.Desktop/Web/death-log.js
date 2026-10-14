'use strict';
class PvPDeathLog {
 static record(event,records,now=Date.now()){
  if((event?.victim_is_self!==true&&!(event?.type==='playerKill'&&event?.packet_verified===true&&event?.killer_is_self===true))||typeof event.id!=='string'||event.id.length>160||!Number.isSafeInteger(event.at)||Math.abs(now-event.at)>5000||typeof event.source!=='string'||!event.source.trim()||event.source.length>160||records.some(r=>r.id===event.id))return null;
  const text=v=>typeof v==='string'&&v.length<=100?v:null,number=v=>Number.isFinite(v)&&v>=0?v:null;
  // An absent killer remains Unknown even when another player is nearby.
  const samples=Array.isArray(event.damage_samples)?event.damage_samples.slice(-60).filter(s=>s&&Number.isSafeInteger(s.at)&&Math.abs(s.at-event.at)<=10000&&['taken','given'].includes(s.direction)&&text(s.kind)&&number(s.amount)!==null).map(s=>({at:s.at,direction:s.direction,kind:text(s.kind),amount:number(s.amount),evidence:text(s.evidence)})):[];
  const record={id:event.id,at:event.at,confirmed_pvp:event.confirmed_pvp===true,source:event.source,killer:text(event.killer),class_id:Number.isInteger(event.class_id)&&event.class_id>=0&&event.class_id<=6?event.class_id:null,level:Number.isInteger(event.level)&&event.level>0?event.level:null,damage_type:text(event.damage_type),final_damage:number(event.final_damage),incoming_damage:number(event.incoming_damage),attack_speed:event.attack_speed_verified===true?number(event.attack_speed):null,estimated_attack_speed:event.attack_speed_verified!==true&&event.attack_samples>=3&&event.attack_span_ms>0?(event.attack_samples-1)*1000/event.attack_span_ms:null,distance:number(event.distance),skill:text(event.skill),map:text(event.map),x:number(event.x),y:number(event.y),hp:number(event.hp),max_hp:number(event.max_hp),sd:number(event.sd),max_sd:number(event.max_sd),defense:number(event.defense),damage_samples:samples,timestamp_precision:text(event.timestamp_precision)||'Local observation time'};
  record.packet_verified=event.packet_verified===true;record.event_kind=event.type==='playerKill'?'kill':'death';
  record.victim=text(event.victim);record.victim_id=Number.isInteger(event.victim_id)?event.victim_id:null;record.killer_id=Number.isInteger(event.killer_id)?event.killer_id:null;
  record.skill_id=Number.isInteger(event.skill_id)?event.skill_id:null;
  record.class_evidence=text(event.class_evidence);
  record.server_damage_samples=record.packet_verified&&Array.isArray(event.server_damage_samples)?event.server_damage_samples.filter(s=>s&&Number.isSafeInteger(s.at)&&event.at-s.at>=0&&event.at-s.at<=5000&&Number.isInteger(s.victim_id)&&s.victim_id===record.victim_id&&Number.isInteger(s.hp_damage)&&s.hp_damage>=0&&s.hp_damage<=0xffffffff&&Number.isInteger(s.sd_damage)&&s.sd_damage>=0&&s.sd_damage<=0xffffffff&&Number.isInteger(s.flags)&&s.flags>=0&&s.flags<=255&&text(s.kind)).sort((a,b)=>a.at-b.at).slice(-200).map(s=>({at:s.at,victim_id:s.victim_id,hp_damage:s.hp_damage,sd_damage:s.sd_damage,flags:s.flags,kind:s.kind})):[];
  record.server_hp_damage=record.server_damage_samples.length?record.server_damage_samples.reduce((sum,s)=>sum+s.hp_damage,0):null;
  record.server_sd_damage=record.server_damage_samples.length?record.server_damage_samples.reduce((sum,s)=>sum+s.sd_damage,0):null;
  record.server_damage_truncated=record.packet_verified&&(event.server_damage_truncated===true||Array.isArray(event.server_damage_samples)&&event.server_damage_samples.length>200);
  record.server_window_observed=record.packet_verified&&event.server_window_observed===true&&!record.server_damage_truncated;
  const cadence=record.packet_verified&&Number.isSafeInteger(event.attacker_skill_messages)&&event.attacker_skill_messages>=3&&Number.isSafeInteger(event.attacker_skill_span_ms)&&event.attacker_skill_span_ms>=1000&&event.attacker_skill_span_ms<=5000;
  record.attacker_skill_messages=cadence?event.attacker_skill_messages:null;record.attacker_skill_span_ms=cadence?event.attacker_skill_span_ms:null;
  const previous=records.find(r=>record.event_kind==='death'&&(r.event_kind||'death')==='death'&&Boolean(r.packet_verified)!==record.packet_verified&&Math.abs(r.at-record.at)<=1500);
  if(previous){
   const preferred=record.packet_verified?record:previous,other=record.packet_verified?previous:record;
   const merged={...preferred,id:previous.id};
   for(const key of ['hp','max_hp','sd','max_sd','x','y','map'])if(merged[key]===null&&other[key]!==null)merged[key]=other[key];
   if(!merged.damage_samples.length)merged.damage_samples=other.damage_samples;
   return records.map(r=>r===previous?merged:r).sort((a,b)=>b.at-a.at).slice(0,5);
  }
  return [record,...records].sort((a,b)=>b.at-a.at).slice(0,5);
 }
}
window.PvPDeathLog=PvPDeathLog;
(()=>{
 const parent=$('combat-page');if(!parent)return;
 const prefs=()=>state.companion.deaths,details=document.createElement('details');details.id='pvp-death-log';details.className='premium-card';details.innerHTML=`<summary>Kills and deaths</summary><label class="premium-control"><span>Save kill and death history</span><input class="switch" id="pvp-death-enabled" type="checkbox"></label><p id="pvp-death-status" role="status">Observed deaths are saved here. Packet tracking identifies a killer when the death packet and a recent player name agree. Unknown names stay Unknown.</p><div id="pvp-death-history"></div><button class="button ghost small" id="clear-death-history">Clear History</button><label class="premium-control"><span>Show Death Popup Automatically</span><input class="switch" id="pvp-death-auto" type="checkbox"></label><label class="premium-control"><span>Popup opacity</span><input id="pvp-death-opacity" type="range" min=".4" max="1" step=".05"></label><label class="premium-control"><span>Popup scale</span><input id="pvp-death-scale" type="range" min=".75" max="1.5" step=".05"></label><label class="premium-control"><span>Display duration (seconds)</span><input id="pvp-death-duration" type="range" min="2" max="60" step="1"></label><label class="premium-control"><span>Animation</span><select id="pvp-death-animation"><option value="none">None</option><option value="fade">Fade</option><option value="fade-slide">Fade and slide</option></select></label><label class="premium-control"><span>Notification sound</span><input class="switch" id="pvp-death-sound" type="checkbox"></label><p class="setting-description">Server hit amounts and client observations are shown separately. Unavailable attacker stats are not guessed.</p>`;parent.append(details);
 const packetControl=document.createElement('div');packetControl.innerHTML='<label class="premium-control"><span>Read game packets in MuTimer</span><input class="switch" id="pvp-packet-enabled" type="checkbox"></label><p class="setting-description">Uses the installed Npcap driver. No Wireshark window or separate recorder is needed. Start watching your game in Settings first.</p><p id="pvp-packet-status" class="setting-description" role="status">Packet tracking is off.</p>';details.insertBefore(packetControl,$('pvp-death-status'));
 function persist(){if(!ready||blocked||!storageReady)return;PremiumSettings.validate(state.companion);save();}
 function render(){const records=prefs().records;$('pvp-death-history').replaceChildren();if(!records.length){const p=document.createElement('p');p.className='setting-description';p.textContent='No observed deaths recorded.';$('pvp-death-history').append(p);}for(const r of records){const row=document.createElement('div');row.className='death-history-row';const button=document.createElement('button');button.className='button death-history-card';button.dataset.deathId=r.id;button.setAttribute('data-no-i18n','');button.textContent=`${r.event_kind==='kill'?'Kill · ':r.confirmed_pvp?'PvP · ':'Unverified · '}${r.event_kind==='kill'?'Killed '+(r.victim||'Unknown victim'):r.killer||'Unknown attacker'} · ${new Date(r.at).toLocaleString()} · HP ${r.hp??'Unknown'}/${r.max_hp??'Unknown'} · SD ${r.sd??'Unknown'}/${r.max_sd??'Unknown'} · ${r.server_damage_samples?.length||0} server hit${r.server_damage_samples?.length===1?'':'s'} · ${r.damage_samples?.length||0} client observations`;button.onclick=()=>{if(bridge)send({type:'showDeathPopup',id:r.id,automatic:false});else toast('The separate death window is available in the Windows app.');};row.append(button);if(!r.confirmed_pvp&&r.event_kind!=='kill'){const mark=document.createElement('button');mark.className='button ghost small';mark.textContent='Confirm PvP';mark.title='Mark as PvP based on what you saw in game; attacker remains unknown';mark.onclick=()=>{r.confirmed_pvp=true;r.source='User confirmed PvP after observed self death';persist();render();};row.append(mark);}$('pvp-death-history').append(row);}}
 const inputs=[['packetCapture','pvp-packet-enabled'],['enabled','pvp-death-enabled'],['autoPopup','pvp-death-auto'],['opacity','pvp-death-opacity'],['scale','pvp-death-scale'],['duration','pvp-death-duration'],['animation','pvp-death-animation'],['sound','pvp-death-sound']];for(const [key,id]of inputs)$(id).onchange=e=>{prefs()[key]=e.target.type==='checkbox'?e.target.checked:e.target.type==='range'?Number(e.target.value):e.target.value;if(key==='packetCapture'&&prefs().packetCapture){prefs().enabled=true;$('pvp-death-enabled').checked=true;}persist();};
 details.ontoggle=()=>{if(details.open===prefs().expanded)return;prefs().expanded=details.open;persist();};$('clear-death-history').onclick=()=>{prefs().records=[];persist();render();if(bridge)send({type:'closeDeathPopup'});};
 function load(){if(!state.companion?.deaths)return;details.open=prefs().expanded;for(const [key,id]of inputs)$(id)[$(id).type==='checkbox'?'checked':'value']=prefs()[key];render();}
 let popupTimer=null,pendingPopupId=null;
 window.MuDeaths={load,message:m=>{
  if(m.type==='packetFeedStatus'){$('pvp-packet-status').textContent=m.message+(Number.isFinite(m.frames)?` Frames ${m.frames}; decrypted ${m.encrypted}; capture drops ${m.driver_drops}; interface drops ${m.interface_drops}; counter gaps ${m.counter_gaps}; duplicate bytes ${m.duplicate_bytes??0}; initial bytes skipped ${m.sync_skipped_bytes??0}.`:'');return;}
  if(m.type==='deathPopupMoved'){prefs().x=m.x;prefs().y=m.y;persist();}
  if((m.type!=='playerDeathUnclassified'&&m.type!=='pvpDeath'&&m.type!=='playerKill')||!prefs().enabled)return;
  if(m.packet_verified===true&&!prefs().packetCapture)return;
  const previous=prefs().records,records=PvPDeathLog.record(m,previous);if(!records)return;
  const saved=records.find(r=>r.id===m.id)||records.find(r=>(r.event_kind||'death')==='death'&&r.packet_verified&&Math.abs(r.at-m.at)<=1500)||records[0];
  const existed=previous.some(r=>r.id===saved.id);
  prefs().records=records;persist();render();
  $('pvp-death-status').textContent=saved.event_kind==='kill'?`Killed ${saved.victim||'Unknown victim'} · ${new Date(saved.at).toLocaleString()}`:saved.packet_verified?(saved.killer?`Killed by ${saved.killer} · ${new Date(saved.at).toLocaleString()}`:'Packet death saved. Killer name is Unknown.'):'Death saved at '+new Date(saved.at).toLocaleString()+'. PvP cause and attacker remain unverified.';
  if(!prefs().autoPopup||!bridge)return;
  // Give the passive capture a moment to enrich a memory observation, then show once.
  if(existed&&pendingPopupId!==saved.id)return;
  clearTimeout(popupTimer);pendingPopupId=saved.id;
  const show=()=>{const id=pendingPopupId;pendingPopupId=null;if(prefs().enabled&&prefs().autoPopup&&prefs().records.some(r=>r.id===id))send({type:'showDeathPopup',id,automatic:true});};
  if(saved.packet_verified)show();else popupTimer=setTimeout(show,1000);
 }};load();
})();
