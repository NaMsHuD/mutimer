'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {chromium}=require('../artifacts/ui-tools/node_modules/playwright');
(async()=>{
 const browser=await chromium.launch({executablePath:'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',headless:true});
 try{
 const context=await browser.newContext({viewport:{width:1440,height:1100}}),web=path.resolve('src/MuTimer.Desktop/Web');
 await context.route('https://mutimer.test/**',route=>{
  const file=path.resolve(web,new URL(route.request().url()).pathname.slice(1)||'index.html');
  if(!file.startsWith(web+path.sep)||!fs.existsSync(file))return route.fulfill({status:404});
  return route.fulfill({body:fs.readFileSync(file),contentType:file.endsWith('.js')?'text/javascript':file.endsWith('.css')?'text/css':file.endsWith('.png')?'image/png':'text/html'});
 });
 await context.addInitScript(()=>{
  const listeners=[];window.sent=[];window.emit=m=>listeners.forEach(fn=>fn({data:m}));window.chrome??={};
  window.chrome.webview={addEventListener:(type,fn)=>{if(type==='message')listeners.push(fn);},postMessage:m=>{
   sent.push(m);if(m.type==='ready')queueMicrotask(()=>emit({type:'stateLoaded',payload:JSON.parse(localStorage.getItem('fixture')||'null')}));
   if(m.type==='stateAccepted'||m.type==='saveState'){localStorage.setItem('fixture',JSON.stringify(m.payload));if(m.type==='stateAccepted')queueMicrotask(()=>emit({type:'storageReady'}));}
  }};
 });
 const page=await context.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto('https://mutimer.test');await page.waitForSelector('body[data-ready="true"]');
 await page.locator('[data-page="combat"]').click();await page.locator('#pvp-death-log>summary').click();
 assert.equal(await page.locator('#pvp-packet-enabled').isChecked(),false);
 await page.locator('#pvp-packet-enabled').check();assert.equal(await page.locator('#pvp-death-enabled').isChecked(),true);
 await page.locator('#pvp-death-auto').check();
 await page.evaluate(()=>{
  const at=Date.now();emit({type:'packetFeedStatus',status:'active',message:'Reading game packets.',frames:2382,encrypted:102,driver_drops:0,interface_drops:0,counter_gaps:0});
  emit({type:'playerDeathUnclassified',id:'memory',at,victim_is_self:true,source:'Observed self death',hp:0,max_hp:5000});
  emit({type:'pvpDeath',id:'packet',at:at+100,victim_is_self:true,packet_verified:true,confirmed_pvp:true,killer:'Raigor',victim:'ChuinonVN',victim_id:19426,killer_id:19989,source:'Decoded C1/17',skill_id:14,server_window_observed:true,server_damage_samples:[{at:at-100,victim_id:19426,hp_damage:2283,sd_damage:2790,flags:0,kind:'normal'}],attacker_skill_messages:4,attacker_skill_span_ms:1500});
  emit({type:'playerDeathUnclassified',id:'memory-later',at:at+200,victim_is_self:true,source:'Observed self death',hp:0});
 });
 assert.equal(await page.evaluate(()=>state.companion.deaths.records.length),1);
 assert.equal(await page.evaluate(()=>state.companion.deaths.records[0].killer),'Raigor');
 assert.equal(await page.evaluate(()=>state.companion.deaths.records[0].hp),0);
 assert.equal(await page.evaluate(()=>state.companion.deaths.records[0].server_hp_damage),2283);
 assert.equal(await page.evaluate(()=>state.companion.deaths.records[0].server_sd_damage),2790);
 assert.equal(await page.evaluate(()=>state.companion.deaths.records[0].attacker_skill_messages),4);
 assert.match(await page.locator('#pvp-death-history').textContent(),/1 server hit/);
 assert.equal(await page.evaluate(()=>sent.filter(m=>m.type==='showDeathPopup'&&m.automatic).length),1);
 assert.match(await page.locator('#pvp-death-status').textContent(),/Raigor/);
 assert.match(await page.locator('#pvp-packet-status').textContent(),/2382/);
 await page.evaluate(()=>emit({type:'playerKill',id:'own-kill',at:Date.now(),victim_is_self:false,killer_is_self:true,packet_verified:true,confirmed_pvp:true,victim:'Opponent',killer:'ChuinonVN',source:'Decoded C1/17'}));
 assert.equal(await page.evaluate(()=>state.companion.deaths.records.length),2);
 assert.match(await page.locator('#pvp-death-history').textContent(),/Killed Opponent/);
 await page.locator('#pvp-packet-enabled').uncheck();
 await page.evaluate(()=>emit({type:'pvpDeath',id:'off',at:Date.now(),victim_is_self:true,packet_verified:true,killer:'Ignored',source:'Decoded C1/17'}));
 assert.equal(await page.evaluate(()=>state.companion.deaths.records.length),2);
 await page.reload();await page.waitForSelector('body[data-ready="true"]');
 assert.equal(await page.locator('#pvp-packet-enabled').isChecked(),false);assert.equal(await page.evaluate(()=>state.companion.deaths.records.length),2);
 assert.equal(await page.evaluate(()=>state.companion.deaths.records.find(r=>r.killer==='Raigor').server_hp_damage),2283);
 await page.locator('[data-page="combat"]').click();await page.locator('#pvp-packet-enabled').check();
 await page.evaluate(()=>emit({type:'pvpDeath',id:'unknown',at:Date.now()+1800,victim_is_self:true,packet_verified:true,confirmed_pvp:false,killer:null,source:'Decoded C1/17; killer name unavailable'}));
 assert.match(await page.locator('#pvp-death-status').textContent(),/Unknown/);
 await page.screenshot({path:'artifacts/packet-history-ui.png'});
 await page.locator('#clear-death-history').click();assert.equal(await page.evaluate(()=>state.companion.deaths.records.length),0);
 assert.deepEqual(errors,[]);console.log('Packet UI checks passed: opt-in, auto-enable history, named kill/death, merge, single popup, off persistence, unknown killer, clear. Synthetic host events; no game or live capture access.');
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exit(1);});
