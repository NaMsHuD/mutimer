'use strict';
(()=>{
 const tracker=new QuestTracker();let identity='',realm='',heartbeat=0,observerStatus='waiting',profileKey='manual',pending=null,lastMessage='',sourceError='';
 const s=()=>state.quests,p=()=>s()?.profiles.find(p=>p.key===profileKey),rows=()=>s()?.catalogue||[],current=()=>rows().find(r=>r.id===p()?.selected),active=()=>identity&&Date.now()-heartbeat<=5000;
 const number=n=>new Intl.NumberFormat('en-GB',{maximumFractionDigits:1}).format(n),eta=v=>v===0?'Ready to turn in':Number.isFinite(v)?duration(v):'Waiting for a measured kill rate';
 function editable(){return ready&&!blocked&&storageReady;}
 function profile(key,name){let found=s().profiles.find(p=>p.key===key);if(!found){if(s().profiles.length>=30)throw Error('Quest character limit reached (30). Export a backup before removing old profiles.');s().profiles.push(found={key,name,selected:0,progress:[]});}return found;}
 function select(id){if(!editable())return;if(id===0){p().selected=0;pending=null;tracker.reset();save();load();return;}const row=rows().find(r=>r.id===id);if(!row)return;p().selected=row.id;tracker.reset();save();load();if(pending)accept(pending);}
 function load(){
  if(!s())return;if(!p()){profileKey='manual';if(editable())profile('manual','Manual tracker');}if(!p())return;
  $('quest-current').innerHTML='<option value="0">Choose quest / wait for a progress message</option>'+rows().map(r=>`<option value="${r.id}">#${r.id} · ${escaped(r.target)} · ${number(r.required)}</option>`).join('');$('quest-current').value=String(p().selected);
  $('quest-auto').checked=s().automatic;$('quest-overlay').checked=s().overlay.enabled;$('quest-lock').checked=s().overlay.locked;$('quest-opacity').value=String(s().overlay.opacity);
  $('quest-profile').textContent=`${p().name}${realm?' · '+realm:''}`;
  render();table();
 }
 function reward(row){return ['cash','zen','exp','stats','drops'].map((key,i)=>`<div><span>${['Cash Points','Zen','EXP / levels','Stat points','Items / drops'][i]}</span><strong data-no-i18n>${escaped(row?.rewards[key]??'Not listed')}</strong></div>`).join('');}
 function location(row){return row?.locations.length?row.locations.join(' · '):'Location not listed';}
 function render(){
  if(!s()||!p())return;const row=current(),progress=tracker.progress(p(),row),metrics=tracker.metrics(p(),row,Date.now(),active()),next=rows().find(r=>row&&r.id===row.id+1),rate=metrics.rate===null?'—':number(metrics.rate),count=progress?`${number(progress.completed)} / ${number(row.required)}`:row?`— / ${number(row.required)}`:'Choose a quest',percent=progress?progress.completed/row.required*100:0;
  $('quest-heading-number').textContent=row?'CURRENT QUEST':'Current quest';$('quest-target-name').textContent=row?`#${row.id} · ${row.target}`:'Waiting for a quest';$('quest-progress-count').textContent=count;$('quest-progress-bar').value=percent;$('quest-rate').textContent=rate;$('quest-eta').textContent=eta(metrics.eta);$('quest-location').textContent=location(row);$('quest-rewards').innerHTML=reward(row);
  $('quest-progress-source').textContent=progress?`${progress.source==='message'?'Game progress message':'Manual correction'} · ${clock(progress.at)}${!active()?' · saved reading':''}`:'No confirmed counter yet';
  $('quest-next-title').textContent=next?`Next · #${next.id} · ${next.target}`:row?'Next quest not listed':'Choose the current quest to see what is next';$('quest-next-details').textContent=next?`${number(next.required)} kills · ${location(next)}`:'';$('quest-next-rewards').innerHTML=next?reward(next):'';$('quest-next-select').disabled=!next||!editable();
  const status=!s().automatic?'Automatic tracking is off.':!active()?'Connect the game in Settings to read quest messages.':observerStatus==='unsupported'?'This client build has no verified quest-message reader.':observerStatus==='unavailable'?'System messages are temporarily unreadable. The saved counter is preserved.':pending?`Progress seen: ${pending.target} ${pending.completed}/${pending.required}. Choose the matching quest number.`:lastMessage||'Waiting for the next [Quest] Killed message. Existing messages at connection are skipped.';
  $('quest-status').textContent=status;$('quest-source-status').textContent=sourceError||`${rows().length} quests · ${s().catalogueAt?'refreshed '+timeWithDate(s().catalogueAt):'official catalogue collected 15 October 2026'} · locations are the website’s hints`;
  $('quest-observed').textContent=`${number(tracker.observed)} nearby matching deaths observed this session (not added to quest credit).`;
  const input=$('quest-correct-count');if(document.activeElement!==input)input.value=progress?.completed??'';input.max=String(row?.required??1000000);$('quest-correct').disabled=!row||!editable();
  if(bridge&&s().overlay.enabled)send({type:'questOverlayMetrics',payload:{title:row?`Quest #${row.id}`:'MuTimer · Quests',character:p().name,target:row?.target||'Choose a quest',progress:count,percent,location:location(row),rate:`${rate} kills / minute`,eta:eta(metrics.eta),next:next?`Next #${next.id}: ${next.target} × ${next.required} · ${location(next)}`:'Next quest not listed',status:!active()?'Disconnected · saved progress':status}});
 }
 function table(){
  if(!s()||!p())return;const filter=$('quest-search').value.trim().toLowerCase();const list=rows().filter(r=>`${r.id} ${r.target} ${r.locations.join(' ')} ${Object.values(r.rewards).join(' ')}`.toLowerCase().includes(filter));
  $('quest-table-count').textContent=`${list.length} quests`;
  $('quest-table-body').innerHTML=list.map(row=>{const progress=tracker.progress(p(),row);return `<tr${row.id===p().selected?' class="quest-selected"':''}><td><button class="button ghost small" data-select-quest="${row.id}" aria-label="Track quest ${row.id}">#${row.id}</button></td><td data-no-i18n>${escaped(row.target)}<small>${escaped(location(row))}</small></td><td data-quest-counter="${row.id}">${progress?number(progress.completed):'—'} / ${number(row.required)}</td><td>${escaped(row.rewards.cash)}</td><td>${escaped(row.rewards.zen)}</td><td>${escaped(row.rewards.exp)}</td><td>${escaped(row.rewards.stats)}</td><td data-no-i18n>${escaped(row.rewards.drops)}</td></tr>`;}).join('');
 }
 function accept(m){
  if(!editable()||!s().automatic||!active()||m.kind!=='main'||!QuestTracker.same(m.character_name,identity)||m.realm&&String(m.realm).toLowerCase()!==realm.toLowerCase()||!Number.isSafeInteger(m.at)||Math.abs(Date.now()-m.at)>5000)return;
  const before=p().selected,matches=rows().filter(r=>QuestTracker.target(m.target,r.target)&&r.required===m.required);let row=current();
  if(!row||!matches.some(r=>r.id===row.id)){if(matches.length!==1){pending=m;render();return;}row=matches[0];p().selected=row.id;tracker.reset();}
  const had=tracker.progress(p(),row);if(had&&m.completed<had.completed){lastMessage='A lower counter was ignored. Use manual correction if you restarted this quest.';render();return;}
  pending=null;if(tracker.accept(p(),row,m,m.at)){lastMessage=`Live · quest #${row.id} · ${m.target} ${m.completed}/${m.required}`;save();if(before!==p().selected)load();else{render();const cell=document.querySelector(`[data-quest-counter="${row.id}"]`);if(cell)cell.textContent=`${number(m.completed)} / ${number(row.required)}`;}}
 }
 function message(m){
  if(!s())return;
  if(m.type==='playerObservation'){
   const name=m.character_name??m.player?.nickname;if(m.world_active!==false&&typeof name==='string'&&name.trim()){
    const nextRealm=String(m.server?.realm||'Asgard'),key=nextRealm.toLowerCase()+':'+name.toLowerCase();heartbeat=Date.now();
    if(identity!==name||realm!==nextRealm||profileKey!==key){identity=name;realm=nextRealm;profileKey=key;pending=null;lastMessage='';tracker.reset();try{profile(key,name);save();load();}catch(e){identity='';profileKey='manual';toast(e.message);load();}}
   }else disconnect();return;
  }
  if(m.type==='clientStatus'&&m.status!=='connected'){disconnect();return;}
  if(m.type==='questObserverStatus'){observerStatus=m.status;if(m.status!=='ready')tracker.reset();render();return;}
  if(m.type==='questProgress'){accept(m);return;}
  if(m.type==='questCatalogue'){
   if(m.status==='error'){sourceError=m.message;render();return;}try{const next=QuestTracker.fromOfficial(m.rows);s().catalogue=next;s().catalogueAt=Date.now();sourceError='';tracker.reset();save();load();toast(`Loaded ${next.length} official quests`);}catch(e){sourceError=e.message;render();}return;
  }
  if(m.type==='questOverlayHidden'){s().overlay.enabled=false;save();load();return;}
  if(m.type==='questOverlayMoved'&&Number.isFinite(m.x)&&Number.isFinite(m.y)&&Math.abs(m.x)<=100000&&Math.abs(m.y)<=100000){s().overlay.x=m.x;s().overlay.y=m.y;save();return;}
  if(m.type==='clientEvents'&&active()&&current())for(const event of m.payload.events){if(event.event==='map'||event.event==='scene')tracker.deaths.clear();if(QuestTracker.target(event.victim?.name,current().target))tracker.observe(event);}
 }
 function disconnect(){identity='';heartbeat=0;pending=null;lastMessage='';tracker.reset();render();}
 $('quest-current').onchange=e=>select(Number(e.target.value));$('quest-search').oninput=table;$('quest-table-body').onclick=e=>{const b=e.target.closest('[data-select-quest]');if(b)select(Number(b.dataset.selectQuest));};
 $('quest-next-select').onclick=()=>{const row=current();if(row)select(row.id+1);};
 $('quest-correction').onsubmit=e=>{e.preventDefault();if(!editable()||!current())return;try{if($('quest-correct-count').value==='')throw Error('Enter the confirmed counter shown in game.');tracker.set(p(),current(),Number($('quest-correct-count').value),Date.now());lastMessage='';pending=null;save();load();}catch(error){toast(error.message);}};
 for(const [id,key]of [['quest-overlay','enabled'],['quest-lock','locked']])$(id).onchange=e=>{if(!editable())return;s().overlay[key]=e.target.checked;save();render();};
 $('quest-opacity').oninput=e=>{if(!editable())return;s().overlay.opacity=Number(e.target.value);save();};
 $('quest-auto').onchange=e=>{if(!editable())return;s().automatic=e.target.checked;tracker.reset();save();render();};
 $('quest-reset-position').onclick=()=>{s().overlay.x=null;s().overlay.y=null;save();send({type:'resetQuestOverlay'});};
 $('quest-open-source').onclick=()=>{if(bridge)send({type:'showQuestSource'});else window.open('https://bless.gs/en/index.php?page=quests','_blank','noopener');};
 window.MuQuests={load,message,tick:()=>{if(heartbeat&&Date.now()-heartbeat>5000){heartbeat=0;tracker.reset();}render();}};load();
})();
