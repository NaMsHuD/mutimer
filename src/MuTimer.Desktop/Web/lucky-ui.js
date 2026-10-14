'use strict';
(()=>{
 const model=new LuckyRankingModel();let lastError='',loading=false,lastIdentityAt=0;
 const number=n=>new Intl.NumberFormat('en-GB',{maximumFractionDigits:3}).format(n);
 const signed=n=>`${n>0?'+':''}${number(n)}`;
 function connect(name){model.connect(name);render();}
 function load(){const data=state.lucky;if(!data)return;$('lucky-notifications').value=data.settings.notifications;$('lucky-closing').value=String(data.settings.closingPercent);$('lucky-audio').checked=data.settings.audio;model.connect(playerState?.nickname??'');render();}
 function render(){
  if(!state.lucky)return;const cached=model.current||state.lucky.cache,rows=cached?.rows||[],mine=rows.find(r=>r.name.toLowerCase()===model.character.toLowerCase()),prefs=state.lucky.settings;
  $('lucky-leaders').innerHTML=rows.length?rows.map(row=>{const old=model.previous?.rows.find(p=>p.name.toLowerCase()===row.name.toLowerCase()),delta=old?row.rating-old.rating:null;return `<section class="lucky-leader${mine?.name===row.name?' is-you':''}" data-lucky-rank="${row.rank}"><span class="lucky-place">#${row.rank}</span><div><strong class="lucky-name" data-no-i18n>${escaped(row.name)}</strong>${mine?.name===row.name?'<span class="lucky-you">Connected character</span>':''}<span class="lucky-rating">${number(row.rating)} <small>rating</small></span></div><div class="lucky-delta"><strong>${delta===null?'—':signed(delta)}</strong><span>since last check</span></div></section>`;}).join(''):'<div class="empty-list">No verified leaderboard reading yet. Open the ranking source to check website access.</div>';
  const stale=cached&&Date.now()-cached.at>300000;
  $('lucky-status').textContent=lastError?`${lastError}${cached?' Showing the last successful reading.':''}`:loading?'Checking the official ranking…':cached?`${stale?'Last reading is stale':'Official website reading'} · server1 · checked ${clock(cached.at)}`:bridge?'Waiting for the official ranking.':'Automatic ranking checks require the Windows app.';
  $('lucky-status').classList.toggle('lucky-warning',!!lastError||!!stale);
  const active=model.enabled(prefs);
  $('lucky-notification-status').textContent=prefs.notifications==='off'?'Notifications off · manual override':prefs.notifications==='on'?'Notifications on · manual override':active?`Automatic notifications armed for ${model.character}${mine?` · #${mine.rank}`:' · currently outside the Top 3'}`:model.character?`${model.character} is not in the verified Top 3 · automatic notifications waiting`:'Connect a game client · automatic notifications will activate if its name enters the Top 3';
  $('lucky-character').textContent=!model.character?'Connect a game client':`${model.character} · ${mine?'#'+mine.rank:rows.length?'outside Top 3':'rank unavailable'}`;
  const focused=mine?.rank<3?mine:!mine?rows[0]:null,next=focused?rows[focused.rank]:null;
  $('lucky-gap-label').textContent=mine?mine.rank<3?`Your lead over #${mine.rank+1}`:'Lead over #4 unavailable':'Leader’s lead over #2';
  const gap=focused&&next?focused.rating-next.rating:null;$('lucky-gap').textContent=gap===null?'—':number(gap);
  let change=null;if(focused&&next&&model.previous){const a=model.previous.rows.find(r=>r.name.toLowerCase()===focused.name.toLowerCase()),b=model.previous.rows.find(r=>r.name.toLowerCase()===next.name.toLowerCase());if(a&&b)change=gap-(a.rating-b.rating);}
  $('lucky-gap-change').textContent=change===null?'—':`${signed(change)}${change<0?' · closing':change>0?' · widening':' · unchanged'}`;
  $('lucky-checked').textContent=cached?clock(cached.at):'—';
  $('lucky-notices').innerHTML=state.lucky.notices.length?[...state.lucky.notices].reverse().map(n=>`<div class="history-row"><div><div>${escaped(n.message)}</div><small>${clock(n.at)}</small></div></div>`).join(''):'<div class="empty-list">No leaderboard notifications yet.</div>';
 }
 function message(m){
  if(m.type==='playerObservation'){const name=m.character_name??m.player?.nickname;if(typeof name==='string'&&m.world_active!==false){lastIdentityAt=Date.now();connect(name);}else if(!m.world_active){lastIdentityAt=0;connect('');}return;}
  if(m.type==='clientStatus'&&m.status!=='connected'){lastIdentityAt=0;connect('');return;}
  if(m.type!=='luckyRanking')return;
  if(m.status==='loading'){loading=true;render();return;}
  loading=false;
  if(m.status==='error'){lastError=typeof m.error==='string'?m.error:'Website ranking unavailable.';render();return;}
  try{const alerts=model.update(m.rows,m.at,state.lucky.settings);state.lucky.cache=model.current;lastError='';
   for(const alert of alerts){state.lucky.notices.push({...alert,at:m.at});state.lucky.notices=state.lucky.notices.slice(-50);if(!state.settings.alertsMuted){toast(alert.message);send({type:'notification',kind:'event',title:'Lucky of the Day',message:alert.message,audio:state.lucky.settings.audio});if(!bridge&&state.lucky.settings.audio)chime('event');}}
   save();render();
  }catch(error){lastError=error.message;render();}
 }
 $('lucky-notifications').onchange=e=>{state.lucky.settings.notifications=e.target.value;save();render();};
 $('lucky-closing').onchange=e=>{state.lucky.settings.closingPercent=Number(e.target.value);save();};
 $('lucky-audio').onchange=e=>{state.lucky.settings.audio=e.target.checked;save();};
 $('lucky-refresh').onclick=()=>{if(!bridge){toast('Automatic ranking checks require the Windows app.');return;}send({type:'refreshLucky'});};
 $('lucky-source').onclick=()=>{if(bridge)send({type:'showLuckySource'});else window.open('https://bless.gs/en/index.php?page=ratings&type=&show=resilienceday&serv=server1','_blank','noopener');};
 window.MuLucky={load,connect,message,render,tick:()=>{if(lastIdentityAt&&Date.now()-lastIdentityAt>5000){lastIdentityAt=0;connect('');}else render();}};load();
})();
