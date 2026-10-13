'use strict';
(()=>{
 let connected=false,armed=false,world=null,worldAt=0,mapImage=null,mapSource=null,mapContext=null,mapEdges=null,lastForeground=null,foregroundHistory=[];
 const s=()=>state.helperSettings,num=v=>Number.isFinite(v)?new Intl.NumberFormat(state.settings.language==='ru'?'ru-RU':'en-GB',{maximumFractionDigits:1}).format(v):'—';
 function change(mutator){if(!ready||blocked||!storageReady)return;const next=clone(s());mutator(next);try{CompanionSettings.validate(next);state.helperSettings=next;save();load();}catch(error){toast(error.message);load();}}
 function load(){
  if(!s())return;
  $('pickup-arm').checked=armed;$('pickup-arm').disabled=!bridge||!connected||blocked||!storageReady;
  const groups=new Map();for(const item of ValuableFilters){if(!groups.has(item.group))groups.set(item.group,[]);groups.get(item.group).push(item);}
  if(!$('loot-filters').dataset.created){$('loot-filters').innerHTML=[...groups].map(([group,items])=>`<section class="loot-filter-group"><h3>${group}</h3>${items.map(item=>`<label><input type="checkbox" data-loot-filter="${item.id}"><span data-no-i18n>${escaped(item.name)}</span></label>`).join('')}</section>`).join('');$('loot-filters').dataset.created='true';}
  document.querySelectorAll('[data-loot-filter]').forEach(input=>input.checked=s().lootFilters.includes(input.dataset.lootFilter));
  for(const [id,key]of [['map-overlay-toggle','enabled'],['map-locked','locked'],['map-mobs','showMobs'],['map-loot','showLoot']])$(id).checked=s().minimap[key];
  $('map-size').value=s().minimap.size;$('map-zoom').value=s().minimap.zoom;$('map-opacity').value=s().minimap.opacity;
  render();
 }
 $('loot-filters').onchange=e=>{const id=e.target.dataset.lootFilter;if(!ValuableFilters.some(item=>item.id===id))return;change(next=>next.lootFilters=e.target.checked?[...new Set([...next.lootFilters,id])]:next.lootFilters.filter(value=>value!==id));};
 $('loot-all').onclick=()=>change(next=>next.lootFilters=ValuableFilters.map(item=>item.id));$('loot-none').onclick=()=>change(next=>next.lootFilters=[]);
 $('pickup-arm').onchange=e=>{if(bridge&&connected&&!blocked&&storageReady)send({type:'setPickup',enabled:e.target.checked});else e.target.checked=false;};
 for(const [id,key]of [['map-overlay-toggle','enabled'],['map-locked','locked'],['map-mobs','showMobs'],['map-loot','showLoot']])$(id).onchange=e=>change(next=>next.minimap[key]=e.target.checked);
 for(const [id,key]of [['map-size','size'],['map-zoom','zoom'],['map-opacity','opacity']])$(id).onchange=e=>change(next=>next.minimap[key]=Number(e.target.value));
 $('map-reset').onclick=()=>{change(next=>{next.minimap.x=null;next.minimap.y=null;});if(bridge)send({type:'resetOverlayPosition',kind:'map'});};
 $('copy-pickup-diagnostics').onclick=async()=>{
   const compact=w=>w?{...w,terrain:w.terrain?'available':null,drop_count:w.drops.length,monsters:w.monsters.slice(0,80),drops:w.drops.slice(0,80)}:null;
   const text=JSON.stringify({version:'0.13.0',connected,armed,observation_age_ms:worldAt?Date.now()-worldAt:null,pickup_settings:s().pickup,selected_filters:s().lootFilters,world:compact(world),last_foreground:lastForeground?{observed_at:lastForeground.at,age_ms:Date.now()-lastForeground.at,world:compact(lastForeground.world)}:null,foreground_history:foregroundHistory},null,2);
   try{if(bridge)send({type:'copyText',text});else await navigator.clipboard.writeText(text);toast('Pickup diagnostics copied');}catch{toast('Could not copy summary');}
 };
 const pickupText={'retry-exhausted':'Stopped after three attempts on this unchanged item; no endless retries.','awaiting-result':'Waiting to observe the requested item outcome.','hero-unreadable':'Paused: current character position is unavailable.','input-in-flight':'Normal Space input is in progress; observation continues.','retry-backoff':'Waiting for the configured retry interval.','outside-radius':'Native first drop is outside your configured radius.',off:'Pickup is off.',background:'Paused: game is not in the foreground.',moving:'Paused: stand still before pickup.', 'builtin-picker':'Legacy client report: update MuTimer to remove the built-in toggle gate.', 'user-input':'Paused while typing or holding Space / a modifier.', 'waiting-server':'Waiting for the previous pickup response.', 'no-drop':'No visible nearby drops.', 'outside-reach':'First Space target is outside the 3-tile Space pickup range.', 'blocked-item':'Blocked by an unselected first drop.',ready:'Selected valuable is in pickup range.',requested:'Client registered Space; inventory acquisition is not confirmed.', 'request-observed':'Client pickup request observed; awaiting the game result.', 'key-not-seen':'Windows accepted Space, but no client key transition was observed.', 'mouse-outside':'Paused: keep the pointer over the playable game world.',unreadable:'Ground items are not reliably readable.', 'world-change':'Paused: map or character changed.', 'input-failed':'Pickup input failed; automation stopped.'};
 function renderLoot(){
  const current=world&&Date.now()-worldAt<=3000?world:null,item=current?.pickup?.item;
  $('pickup-status').textContent=!connected?'Start watching the game to enable pickup.':!armed?'Pickup is off.':!current?'Waiting for a current ground-item observation.':`${pickupText[current.pickup?.status]||'Waiting for ground items.'}${item?` ${item.name||'Item #'+item.type}${item.level?' +'+item.level:''} · ${num(item.distance)} tiles`:''}`;
  const attempt=current?.pickup?.last_attempt;$('pickup-attempt').textContent=attempt?`${attempt.time} · ${attempt.request_observed?'Client pickup request observed; awaiting the game result.':attempt.key_observed?'Client registered Space; inventory acquisition is not confirmed.':'Windows accepted Space, but no client key transition was observed.'}`:'';
  $('pickup-foreground').textContent=lastForeground?`Last foreground game status: ${pickupText[lastForeground.world.pickup?.status]||''} · ${lastForeground.world.drops.length} visible drops · ${Math.floor((Date.now()-lastForeground.at)/1000)}s ago`:'Return to the game to capture a foreground pickup observation.';
  $('loot-nearby').innerHTML=current?.loot_readable&&current.drops.length?`<table class="compact-table"><thead><tr><th>Item</th><th>Distance</th><th>Filter</th></tr></thead><tbody>${current.drops.filter(item=>item.distance<3).slice(0,60).map(item=>`<tr><td data-no-i18n>${escaped(item.name||'Item #'+item.type)}${item.level?' +'+item.level:''}</td><td>${num(item.distance)} tiles</td><td>${item.filter&&s().lootFilters.includes(item.filter)?'Selected':'Not selected'}</td></tr>`).join('')}</tbody></table>`:'<p class="setting-description">No readable nearby drops.</p>';
 }
 function drawMap(){
  const canvas=$('map-preview'),c=canvas.getContext('2d'),size=Math.max(200,Math.round(canvas.getBoundingClientRect().width||400)),ratio=Math.min(3,window.devicePixelRatio||1),current=world&&world.active&&Date.now()-worldAt<=3000?world:null,m=s().minimap,hero=current?.hero;
  if(canvas.width!==Math.round(size*ratio)){canvas.width=canvas.height=Math.round(size*ratio);}c.setTransform(ratio,0,0,ratio,0,0);
  c.fillStyle='#101923';c.fillRect(0,0,size,size);const project=(x,y)=>CompanionSettings.mapPoint(x,y,hero,m.zoom,size),view=project(0,0);
  c.imageSmoothingEnabled=true;c.imageSmoothingQuality='high';
  if(current&&mapImage)c.drawImage(mapImage,-view.ox*size/view.span,(view.oy+view.span-256)*size/view.span,256*size/view.span,256*size/view.span);
  if(current&&mapEdges){c.save();c.translate(-view.ox*size/view.span,(view.oy+view.span-256)*size/view.span);c.scale(size/view.span,size/view.span);c.strokeStyle='#97b4bd66';c.lineWidth=.65*view.span/size;c.stroke(mapEdges);c.restore();}
  c.strokeStyle='#b9cbd51a';c.lineWidth=.6;for(let k=0;k<=256;k+=16){const a=project(k,view.oy),b=project(k,view.oy+view.span),d=project(view.ox,k),e=project(view.ox+view.span,k);c.beginPath();c.moveTo(a.x,a.y);c.lineTo(b.x,b.y);c.moveTo(d.x,d.y);c.lineTo(e.x,e.y);c.stroke();}
  const dot=(x,y,color,r)=>{const p=project(x,y);c.fillStyle=color;c.strokeStyle='#0b121a';c.lineWidth=1.5;c.beginPath();c.arc(p.x,p.y,r,0,2*Math.PI);c.fill();c.stroke();};
  if(current&&m.showMobs)for(const mob of current.monsters)dot(mob.x,mob.y,mob.visible?'#f2876d':'#89939b',2.5);
  if(current&&m.showLoot)for(const drop of current.drops)if(drop.filter&&s().lootFilters.includes(drop.filter))dot(drop.position.x,drop.position.y,'#edc870',3);
  if(hero){dot(hero.x,hero.y,'#b3e2cc',4);const p=project(hero.x,hero.y);c.strokeStyle='#b3e2cc';c.beginPath();c.arc(p.x,p.y,3*size/view.span,0,Math.PI*2);c.stroke();}
  c.fillStyle='#d6e5e8';c.font='600 11px system-ui';c.fillText('N ↑',size-30,18);
  $('map-status').textContent=!current?'Connect the game to show the map.':`${current.map_name||'Map '+current.map_id} · ${hero?'X '+Math.floor(hero.x)+', Y '+Math.floor(hero.y):'Position unavailable'} · ${mapImage?'Observed game terrain':'Terrain unavailable; showing coordinates only'}`;
 }
 function render(){if(!s())return;if(!$('loot-page').hidden)renderLoot();if(!$('map-page').hidden)drawMap();}
 window.MuHelpers={load,render,connected:value=>{connected=value;if(!value){armed=false;world=null;mapImage=null;mapSource=null;mapContext=null;mapEdges=null;lastForeground=null;foregroundHistory=[];}$('pickup-arm').disabled=!bridge||!connected||blocked||!storageReady;$('pickup-arm').checked=armed;render();},pickupState:value=>{armed=Boolean(value);load();},world:message=>{
   world=message;worldAt=Date.now();
   if(message.in_foreground===true){lastForeground={at:worldAt,world:message};const sample={at:worldAt,status:message.pickup?.status,drop_count:message.drops.length,item:message.pickup?.item||null,read_error:message.pickup?.read_error||null};if(!foregroundHistory.length||foregroundHistory.at(-1).status!==sample.status||foregroundHistory.at(-1).drop_count!==sample.drop_count||JSON.stringify(foregroundHistory.at(-1).item)!==JSON.stringify(sample.item)){foregroundHistory.push(sample);if(foregroundHistory.length>20)foregroundHistory.shift();}}

   const context=message.active?`${message.session||''}:${message.map_id}`:null;
   if(context!==mapContext){mapContext=context;mapImage=null;mapSource=null;mapEdges=null;}
   const changed=message.terrain_changed??true;
   if(changed&&message.terrain!==mapSource){mapSource=message.terrain;mapImage=null;mapEdges=null;if(message.terrain){try{
     const flags=atob(message.terrain);if(flags.length!==65536)throw Error('Invalid terrain');mapImage=document.createElement('canvas');mapImage.width=mapImage.height=256;
     const ctx=mapImage.getContext('2d'),image=ctx.createImageData(256,256);mapEdges=new Path2D();
     const wall=(x,y)=>x<0||x>255||y<0||y>255||(flags.charCodeAt(y*256+x)&12)!==0;
     for(let y=0;y<256;y++)for(let x=0;x<256;x++){
       const f=flags.charCodeAt(y*256+x),i=((255-y)*256+x)*4;
       image.data.set((f&12)?[19,29,40,255]:(f&1)?[53,94,84,255]:[49,74,82,255],i);
       if(!wall(x,y)){const top=255-y;for(const [dx,dy,x1,y1,x2,y2]of [[0,1,x,top,x+1,top],[0,-1,x,top+1,x+1,top+1],[-1,0,x,top,x,top+1],[1,0,x+1,top,x+1,top+1]])if(wall(x+dx,y+dy)){mapEdges.moveTo(x1,y1);mapEdges.lineTo(x2,y2);}}
     }ctx.putImageData(image,0,0);
   }catch{mapImage=null;mapEdges=null;}}}
   render();
 }};
 load();
})();
