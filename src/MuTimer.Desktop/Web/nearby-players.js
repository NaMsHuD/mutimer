'use strict';
// Read-only roster of ordinary nearby players, from the game client's own memory (nothing is requested from
// the server). Level is not shown: no verified level field exists. "Targeting you" comes from a field whose
// meaning for other players is unverified, so it is a lead and not proof of who is attacking.
class NearbyPlayers {
 static classNames={0:'Dark Wizard',1:'Dark Knight',2:'Fairy Elf',3:'Magic Gladiator',4:'Dark Lord'};
 // Pure and DOM-free so it can be checked without a browser. Invalid rows are dropped, never repaired.
 static rows(message,limit=40){
  if(message?.type!=='nearbyPlayers'||message.world_active!==true||!Array.isArray(message.players))return [];
  const num=v=>Number.isFinite(v)?v:null,rows=[];
  for(const p of message.players.slice(0,limit)){
   if(!p||typeof p.name!=='string'||!p.name||p.name.length>11||!Number.isInteger(p.slot))continue;
   rows.push({slot:p.slot,name:p.name,
    cls:Number.isInteger(p.class_id)?(NearbyPlayers.classNames[p.class_id]||'Class '+p.class_id):'Unknown',
    distance:num(p.distance_tiles),targeting:p.targeting_you===true});
  }
  return rows;
 }
}
window.NearbyPlayers=NearbyPlayers;
(()=>{
 const parent=document.getElementById('combat-page');if(!parent)return;
 const details=document.createElement('details');details.id='nearby-players';details.className='premium-card';
 const summary=document.createElement('summary');summary.textContent='Nearby Players';
 const note=document.createElement('p');note.className='setting-description';note.setAttribute('data-no-i18n','');
 note.textContent='Read from your own game client. Level is not verified. Remote class family and "targeting you" need live validation; neither proves an attacker.';
 const status=document.createElement('p');status.id='nearby-players-status';status.setAttribute('role','status');status.setAttribute('data-no-i18n','');
 status.textContent='Connect the game to see nearby players.';
 const table=document.createElement('table');table.className='compact-table';table.setAttribute('data-no-i18n','');
 details.append(summary,note,status,table);parent.append(details);
 window.MuNearby={rows:NearbyPlayers.rows,message:m=>{
  if(m?.type!=='nearbyPlayers')return;
  const rows=NearbyPlayers.rows(m);table.replaceChildren();
  if(!rows.length){status.textContent=m.world_active===true?'No other players in view.':'Connect the game to see nearby players.';return;}
  status.textContent=rows.length+(rows.length===1?' player':' players')+' in view · updated '+new Date(m.at).toLocaleTimeString();
  const head=document.createElement('tr');for(const label of ['Name','Class family (unverified)','Tiles','Targeting you (unverified)']){const th=document.createElement('th');th.textContent=label;head.append(th);}table.append(head);
  for(const r of rows){const tr=document.createElement('tr');for(const value of [r.name,r.cls,r.distance===null?'?':String(r.distance),r.targeting?'Yes (unverified)':'']){const td=document.createElement('td');td.textContent=value;tr.append(td);}table.append(tr);}
 }};
})();
