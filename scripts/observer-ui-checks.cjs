const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright');
const web = path.resolve(__dirname, '../src/MuTimer.Desktop/Web');
(async () => {
 const browser = await chromium.launch({ executablePath: process.env.MUTIMER_CHROMIUM || '/usr/bin/chromium', headless: true, args:['--no-sandbox'] });
 const context = await browser.newContext({ viewport:{ width:1440,height:1000 } });
 await context.route('https://mutimer.test/**', route => {
  const file = new URL(route.request().url()).pathname.slice(1) || 'index.html';
  if (!['index.html','i18n.js','app.js','client-observer.js','event-logic.js','xp-tracker.js','build-advisor.js','dps-tracker.js','combat-ui.js','helper-model.js','helpers-ui.js','quest-model.js','quest-ui.js','lucky-model.js','lucky-ui.js','death-log.js','app-icon.png','app.css','ui-effects.js','character-viewer.js','premium-model.js','premium-ui.js','player-table.js','premium.css','galaxy.css','character.html','character-host.js'].includes(file)) return route.fulfill({status:404});
  return route.fulfill({body:fs.readFileSync(path.join(web,file)),contentType:file.endsWith('.js')?'text/javascript':file.endsWith('.css')?'text/css':'text/html'});
 });
 const page = await context.newPage(); const errors=[]; page.on('pageerror', e=>errors.push(e.message));
 await page.clock.install({time:new Date('2026-10-12T10:00:00Z')}); await page.clock.pauseAt(new Date('2026-10-12T10:00:01Z'));
 await page.goto('https://mutimer.test'); await page.waitForSelector('body[data-ready="true"]');
 const read = () => page.evaluate(()=>JSON.parse(localStorage.getItem('mu-timer.asgard.v2')));
 const id='bullfighter-conqueror--ruined-lorencia';
 await page.locator(`[data-favorite="${id}"]`).click();
 assert.deepEqual((await read()).favorites,[id]);
 await page.locator('#favorite-filter').click(); assert.equal(await page.locator('[data-boss]').count(),1);
 await page.reload(); await page.waitForSelector('body[data-ready="true"]'); assert.deepEqual((await read()).favorites,[id]);
 await page.evaluate(()=>{
  clientStatus({status:'connected',message:'Fixture connection'});
  observer.snapshot({scene:'world',map:31,map_name:'Ruined Lorencia',nearby:[{id:10,kind:'monster',name:'Bullfighter Conqueror',alive:true,pixel:null}]});
 });
 assert.equal(await page.locator('#toast').isVisible(),false);
 await page.evaluate(()=>observer.snapshot({scene:'world',map:31,map_name:'Ruined Lorencia',nearby:[{id:10,kind:'monster',name:'Bullfighter Conqueror',alive:true,pixel:{x:100,y:100}}]}));
 assert.match(await page.locator('#toast-text').textContent(),/alive in client view/);
 await page.locator('#toast-close').click();
 await page.evaluate(()=>observer.snapshot({scene:'world',map:31,map_name:'Ruined Lorencia',nearby:[{id:10,kind:'monster',name:'Bullfighter Conqueror',alive:true,pixel:{x:100,y:100}}]}));
 assert.equal(await page.locator('#toast').isVisible(),false);
 await page.evaluate(()=>observer.events([{seq:1,event:'view_leave',object:{id:10}}])); assert.equal((await read()).timers.length,0);
 await page.evaluate(()=>observer.events([{seq:2,event:'killed',time:'2026-10-12T10:00:00Z',victim:{id:10,kind:'monster',name:'Bullfighter Conqueror'}}]));
 assert.equal((await read()).history.length,1); assert.equal((await read()).timers[0].id,id); assert.equal((await read()).history[0].type,'clientKill');
 await page.evaluate(()=>observer.events([{seq:3,event:'killed',time:'2026-10-12T10:00:00Z',victim:{id:10,kind:'monster',name:'Bullfighter Conqueror'}}])); assert.equal((await read()).history.length,1);
 await page.clock.fastForward(1000);
 await page.evaluate(()=>observer.events([{seq:4,event:'view_enter',object:{id:10,kind:'monster',name:'Bullfighter Conqueror'}},{seq:5,event:'killed',time:'2026-10-12T10:00:02Z',victim:{id:10,kind:'monster',name:'Bullfighter Conqueror'}}])); assert.equal((await read()).history.length,2);
 await page.evaluate(()=>observer.events([{seq:6,event:'map',map:1,map_name:'Dungeon'},{seq:7,event:'killed',time:'2026-10-12T10:00:02Z',victim:{id:11,kind:'monster',name:'Ancient Lord (E)',position:[227,120]}}]));
 assert.equal((await read()).timers.length,1); assert.equal((await read()).observations.length,1);
 assert.equal(await page.locator('#review-count').textContent(),'1');
 await page.locator('#pending-reviews').click();
 assert.match(await page.locator('#review-list').textContent(),/X 227, Y 120/);
 assert.match(await page.locator('#review-list').textContent(),/Map ID 1/);
 await page.locator('[data-page="history"]').click();
 await page.locator('[data-candidate="ancient-lord-e--dungeon-2"]').click();
 assert.equal((await read()).timers.length,2); assert.equal((await read()).observations[0].resolved,true);
 assert.ok(!(await read()).timers.some(t=>t.id==='ancient-lord-e--dungeon-1'));
 assert.equal(await page.locator('#pending-reviews').isVisible(),false);
 await page.reload(); await page.waitForSelector('body[data-ready="true"]'); assert.equal((await read()).timers.length,2);
 await page.evaluate(()=>{
  clientStatus({status:'connected',message:'Fixture connection'});
  observer.snapshot({scene:'world',map:31,map_name:'Ruined Lorencia',nearby:[{id:12,kind:'monster',name:'Bullfighter Conqueror',alive:false,pixel:{x:100,y:100}}]});
 });
 assert.equal(await page.locator('#toast').isVisible(),false);
 await page.clock.fastForward(1000);
 await page.evaluate(()=>observer.events([{seq:8,event:'killed',time:'2026-10-12T10:00:03Z',victim:{id:12,kind:'monster',name:'Bullfighter Conqueror'}}])); assert.equal((await read()).history.length,3);
 await page.evaluate(()=>{clientStatus({status:'disconnected',message:'Coverage gap'});observer.events([{seq:8,event:'killed',time:'2026-10-12T10:00:02Z',victim:{id:13,kind:'monster',name:'Bullfighter Conqueror'}}]);}); assert.equal((await read()).history.length,3);
 await page.locator('[data-page="settings"]').click(); await page.locator('#sighting-audio-toggle').check(); assert.equal((await read()).settings.sightingAudio,true);
 // Installed-client adapter: explicit view flag, local observation provenance, no socket UI.
 assert.equal(await page.locator('#socket-path').count(),0);
 await page.evaluate(()=>{
  clientList([{pid:42,label:'Main.exe · PID 42 · supported build',supported:true},{pid:43,label:'different build',supported:false}]);
  clientStatus({status:'connected',message:'Native fixture'});
  observer.snapshot({scene:'world',map:106,map_name:'Ruined Lorencia',nearby:[{id:90,kind:'monster',name:'Bullfighter Conqueror',alive:true,in_view:false,pixel:{x:10,y:10}}]});
 });
 assert.equal(await page.locator('#game-process').inputValue(),'42'); assert.equal(await page.locator('#game-process option[value="43"]').isDisabled(),true);
 assert.equal(await page.locator('#toast').isVisible(),false);
 await page.evaluate(()=>observer.snapshot({scene:'world',map:106,map_name:'Ruined Lorencia',nearby:[{id:90,kind:'monster',name:'Bullfighter Conqueror',alive:true,in_view:true}]}));
 assert.match(await page.locator('#toast-text').textContent(),/alive in client view/);
 await page.locator('#toast-close').click();
 await page.clock.fastForward(1000);
 await page.evaluate(()=>observer.events([{seq:9,event:'killed',time:'2026-10-12T10:00:04Z',capture_method:'native-state',timing:'local-observation',poll_ms:100,victim:{id:90,kind:'monster',name:'Bullfighter Conqueror'}}]));
 assert.equal((await read()).history.at(-1).source.captureMethod,'native-state');
 assert.equal((await read()).history.at(-1).source.timing,'local-observation');
 await page.locator('[data-page="history"]').click(); assert.match(await page.locator('#history-list').textContent(),/Observed death state · local observation time/);
 await page.reload(); await page.waitForSelector('body[data-ready="true"]'); assert.equal((await read()).history.at(-1).source.captureMethod,'native-state');
 await page.clock.fastForward(1000);
 await page.evaluate(()=>{
  clientStatus({status:'connected',message:'Dungeon fixture'});
  observer.snapshot({scene:'world',map:1,map_name:null,nearby:[{id:91,kind:'monster',name:'Ancient Lord (D)',position:[101,202],alive:true,in_view:true}]});
  observer.events([{seq:10,event:'killed',time:'2026-10-12T10:00:05Z',capture_method:'native-state',victim:{id:91,kind:'monster',name:'Ancient Lord (D)',position:[-1,999]}}]);
 });
 assert.equal((await read()).observations.at(-1).name,'Ancient Lord (D)');
 assert.equal((await read()).observations.at(-1).position,null);
 assert.equal((await read()).observations.at(-1).mapId,1);
 assert.equal((await read()).timers.length,2);
 await page.locator('[data-page="settings"]').click();
 assert.match(await page.locator('#dungeon-diagnostics').textContent(),/X 101, Y 202/);
 await page.evaluate(()=>Object.defineProperty(navigator,'clipboard',{value:{writeText:async text=>{window.copiedDungeonReport=text;}},configurable:true}));
 await page.locator('#dungeon-observations summary').click();
 await page.locator('#copy-dungeon-diagnostics').click();
 const diagnostic=await page.evaluate(()=>JSON.parse(window.copiedDungeonReport));
 assert.equal(diagnostic.mapId,1);
 assert.equal(diagnostic.monsters[0].name,'Ancient Lord (D)');
 assert.deepEqual(diagnostic.monsters[0].position,[101,202]);
 assert.equal(diagnostic.observedDeaths.at(-1).name,'Ancient Lord (D)');
 assert.equal(diagnostic.lastSeenMonsters[0].name,'Ancient Lord (D)');
 // Live 2026-10-15 route: low landing establishes Dungeon 1; crossing the
 // (243,128) doorway with hysteresis establishes Dungeon 2 and remains set
 // while later map coordinates overlap the pre-part route.
 await page.evaluate(()=>{
  observer.playerPosition(1,[3,17]);
  observer.events([{seq:20,event:'view_enter',object:{id:94,kind:'monster',name:'Ancient Lord (E)'}},{seq:21,event:'killed',time:'2026-10-12T10:00:06Z',capture_method:'native-state',victim:{id:94,kind:'monster',name:'Ancient Lord (E)',position:[120,80]}}]);
 });
 assert.ok((await read()).timers.some(timer=>timer.id==='ancient-lord-e--dungeon-1'));
 await page.evaluate(()=>observer.events([{seq:24,event:'view_enter',object:{id:96,kind:'monster',name:'Ancient Lord (E)'}},{seq:25,event:'killed',time:'2026-10-12T10:00:07Z',capture_method:'native-state',victim:{id:96,kind:'monster',name:'Ancient Lord (E)',position:[121,80]}}]));
 assert.ok((await read()).timers.some(timer=>timer.id==='ancient-lord-e--dungeon-1--2'),'second same-part death starts Ancient Lord (E) timer 2');
 assert.equal((await read()).observations.length,2);
 await page.evaluate(()=>{
  observer.playerPosition(1,[243,128]);
  observer.playerPosition(1,[243,134]);
  observer.playerPosition(1,[150,238]);
  observer.events([{seq:22,event:'view_enter',object:{id:95,kind:'monster',name:'Ancient Lord (D)'}},{seq:23,event:'killed',time:'2026-10-12T10:00:07Z',capture_method:'native-state',victim:{id:95,kind:'monster',name:'Ancient Lord (D)',position:[150,238]}}]);
 });
 assert.equal(await page.evaluate(()=>observer.dungeonPart),'Dungeon 2');
 assert.ok((await read()).timers.some(timer=>timer.id==='ancient-lord-d--dungeon-2'));
 assert.equal((await read()).observations.length,2);
 await page.evaluate(()=>observer.events([{seq:11,event:'killed',time:'2026-10-12T10:00:05Z',victim:{id:92,kind:'monster',name:'Ancient Lord',monster_type:999,position:[10,20]}}]));
 await page.locator('#copy-dungeon-diagnostics').click();
 assert.equal(await page.evaluate(()=>JSON.parse(window.copiedDungeonReport).observedDeaths.at(-1).name),'Ancient Lord');
 assert.equal((await read()).observations.length,2); // An unmatched name remains diagnostic evidence, not an inferred boss.
 await page.evaluate(()=>observer.events([{seq:12,event:'killed',time:'2026-10-12T10:00:05Z',capture_method:'native-state',victim:{id:93,kind:'monster',name:'Soldier',position:null}}]));
 assert.ok((await read()).timers.some(timer=>timer.id==='soldier--dungeon'));
 await page.locator('[data-page="history"]').click();
 assert.match(await page.locator('#review-list').textContent(),/Monster coordinates unavailable/);
 await page.evaluate(()=>clientStatus({status:'disconnected',message:'Disconnected'}));
 assert.equal(await page.locator('#dungeon-diagnostics').isVisible(),false);
 await page.locator('[data-page="settings"]').click();
 await page.screenshot({path:path.resolve(__dirname,'../artifacts/observer-settings.png'),fullPage:true});
 fs.writeFileSync(path.resolve(__dirname,'../artifacts/Observer-state.json'), JSON.stringify(await read(),null,2));
 assert.deepEqual(errors,[]);
 await browser.close(); console.log('Observer UI checks passed; no browser errors.');
})().catch(e=>{console.error(e);process.exit(1);});
