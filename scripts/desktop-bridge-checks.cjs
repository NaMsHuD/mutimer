const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright');
const web = path.resolve(__dirname, '../src/MuTimer.Desktop/Web');
(async () => {
 const browser = await chromium.launch({ executablePath:'/usr/bin/chromium', headless:true, args:['--no-sandbox'] });
 const context = await browser.newContext();
 await context.route('https://mutimer.test/**', route => {
  const file = new URL(route.request().url()).pathname.slice(1) || 'index.html';
  if (!['index.html','i18n.js','app.js','client-observer.js','event-logic.js','xp-tracker.js','build-advisor.js','dps-tracker.js','combat-ui.js','helper-model.js','helpers-ui.js','quest-model.js','quest-ui.js','lucky-model.js','lucky-ui.js','death-log.js','app-icon.png','app.css','ui-effects.js','character-viewer.js','premium-model.js','premium-ui.js','player-table.js','premium.css','galaxy.css','character.html','character-host.js'].includes(file)) return route.fulfill({status:404});
  return route.fulfill({body:fs.readFileSync(path.join(web,file)),contentType:file.endsWith('.js')?'text/javascript':file.endsWith('.css')?'text/css':'text/html'});
 });
 await context.addInitScript(() => {
  let listener; window.nativeMessages=[];
  window.chrome.webview = {addEventListener:(name,callback)=>{listener=callback;},postMessage:message=>window.nativeMessages.push(structuredClone(message))};
  window.nativeSend = message => listener({data:message});
 });
 const page = await context.newPage(); const errors=[]; page.on('pageerror',error=>errors.push(error.message)); await page.clock.install();
 await page.goto('https://mutimer.test');
 assert.equal((await page.evaluate(()=>nativeMessages))[0].type,'ready');
 await page.evaluate(()=>nativeSend({type:'stateLoaded',payload:null,storageBlocked:false}));
 await page.waitForSelector('body[data-ready="true"]');
 let messages = await page.evaluate(()=>nativeMessages); let accepted = messages.find(message=>message.type==='stateAccepted');
 assert.equal(accepted.payload.schemaVersion,2); assert.equal(accepted.payload.history.length,0);
 assert.equal(await page.locator('#connect-client').isDisabled(),true);
 await page.evaluate(()=>nativeSend({type:'storageReady'})); assert.equal(await page.locator('#connect-client').isDisabled(),false);
 await page.locator('[data-page="settings"]').click();
 await page.evaluate(()=>nativeSend({type:'clientList',clients:[{pid:8972,label:'Main.exe · supported build',supported:true}]}));
 await page.locator('#connect-client').click();
 assert.ok((await page.evaluate(()=>nativeMessages)).some(message=>message.type==='connectClient' && message.pid===8972));

 if(!await page.locator('#sound-mob-choose').isVisible())await page.locator('details').filter({has:page.locator('#sound-mob-choose')}).locator('summary').click();
 // Sound selection persists only an app-owned ID, and preview uses the native host.
 await page.locator('#sound-mob-choose').click();assert.equal((await page.evaluate(()=>nativeMessages)).at(-1).type,'chooseSound');
 await page.evaluate(()=>nativeSend({type:'soundSelected',id:'a'.repeat(64)+'.wav',name:'My notification.wav'}));
 assert.equal(await page.evaluate(()=>state.settings.customSound),'a'.repeat(64)+'.wav');
 assert.match(await page.locator('#custom-sound-name').textContent(),/My notification.wav/);
 await page.locator('#preview-sound').click();assert.equal((await page.evaluate(()=>nativeMessages)).at(-1).type,'previewSound');
 await page.locator('#sound-mob-clear').click();assert.equal(await page.evaluate(()=>state.settings.customSound),'');

 // A short torn player sample keeps the profile; prolonged unreadable data pauses XP.
 await page.evaluate(()=>nativeSend({type:'playerObservation',world_active:true,map:8,at:Date.now(),player:{class_id:4,level:120,xp:10000,next_xp:20000,session:'player-fixture'}}));
 await page.evaluate(()=>nativeSend({type:'playerObservation',world_active:true,map:8,at:Date.now(),player:null}));
 assert.equal(await page.evaluate(()=>playerState.level),120);
 await page.clock.runFor(6000);assert.equal(await page.evaluate(()=>playerState),null);assert.equal(await page.evaluate(()=>xpTracker.metrics().active),false);

 // A write error appears beside the watcher, pauses it and permits a safe retry.
 await page.evaluate(()=>nativeSend({type:'storageError',message:'Access to state.json was denied.',path:'C:\\Users\\Player\\AppData\\Local\\MuTimer\\state.json'}));
 assert.equal(await page.locator('#storage-recovery').isVisible(),true);
 assert.match(await page.locator('#storage-reason').textContent(),/Access to state.json was denied/);
 assert.equal(await page.locator('#connect-client').isDisabled(),true);
 await page.locator('#retry-storage').click(); assert.equal((await page.evaluate(()=>nativeMessages)).at(-1).type,'retryStorage');
 await page.evaluate(()=>{const valid=nativeMessages.find(message=>message.type==='stateAccepted').payload;nativeSend({type:'stateLoaded',payload:valid});nativeSend({type:'storageReady'});});
 assert.equal(await page.locator('#storage-recovery').isVisible(),false); assert.equal(await page.locator('#connect-client').isDisabled(),false);

 // Rejected data cannot be overwritten by UI actions; valid backup is returned for native archival.
 await page.evaluate(()=>nativeSend({type:'stateLoaded',payload:{schemaVersion:2,settings:{},timers:[],history:[],delivered:[]}}));
 assert.equal(await page.locator('#storage-recovery').isVisible(),true);
 assert.match(await page.locator('#storage-reason').textContent(),/Invalid saved settings/);
 const count = (await page.evaluate(()=>nativeMessages)).length;
 await page.locator('[data-page="timers"]').click(); await page.locator('#record-kill').click();
 assert.equal((await page.evaluate(()=>nativeMessages)).length,count);
 await page.locator('[data-page="settings"]').click(); await page.locator('#restore-storage-backup').click();
 assert.equal((await page.evaluate(()=>nativeMessages)).at(-1).type,'loadStorageBackup');
 await page.evaluate(()=>{const valid=nativeMessages.find(message=>message.type==='stateAccepted').payload;nativeSend({type:'stateLoaded',payload:valid,fromBackup:true});});
 accepted = (await page.evaluate(()=>nativeMessages)).at(-1); assert.equal(accepted.type,'stateAccepted'); assert.equal(accepted.fromBackup,true);
 await page.evaluate(()=>nativeSend({type:'storageReady',archive:'C:\\MuTimer\\Recovery\\kept-originals'}));
 assert.equal(await page.locator('#storage-recovery').isVisible(),false); assert.match(await page.locator('#storage-archive').textContent(),/kept-originals/);

 // The reset action is explicit and sends an empty state; native tests cover file preservation.
 await page.evaluate(()=>nativeSend({type:'stateLoaded',payload:null,storageBlocked:true,error:'Both saved files are unreadable.'}));
 await page.locator('#start-fresh-storage').click();
 const reset = (await page.evaluate(()=>nativeMessages)).at(-1); assert.equal(reset.type,'startFreshStorage'); assert.equal(reset.payload.timers.length,0);
 await page.evaluate(()=>{nativeSend({type:'stateLoaded',payload:nativeMessages.at(-1).payload});nativeSend({type:'storageRecovery',archive:'C:\\MuTimer\\Recovery\\fresh-start'});nativeSend({type:'storageReady'});});
 assert.equal(await page.locator('#connect-client').isDisabled(),false); assert.equal(await page.locator('#storage-recovery').isVisible(),false);
 assert.match(await page.locator('#storage-archive').textContent(),/fresh-start/);
 assert.deepEqual(errors,[]); await browser.close();
 console.log('Desktop bridge checks passed: startup gate, write failure, retry, backup validation, archival reset and watcher connection.');
})().catch(error=>{console.error(error);process.exit(1);});
