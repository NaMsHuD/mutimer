const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {chromium}=require('../artifacts/ui-tools/node_modules/playwright');
const web=path.resolve(__dirname,'../src/MuTimer.Desktop/Web');
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.MUTIMER_TEST_BROWSER||'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',headless:true});
 const context=await browser.newContext({viewport:{width:1440,height:1100}});
 await context.route('https://mutimer.test/**',route=>{
  const name=new URL(route.request().url()).pathname.slice(1)||'index.html',file=path.resolve(web,name);
  if(!file.startsWith(web+path.sep)||!fs.existsSync(file))return route.fulfill({status:404});
  return route.fulfill({body:fs.readFileSync(file),contentType:name.endsWith('.js')?'text/javascript':name.endsWith('.css')?'text/css':name.endsWith('.png')?'image/png':'text/html'});
 });
 await context.addInitScript(()=>{
  const listeners=[];window.desktopSent=[];
  window.desktopEmit=m=>listeners.forEach(fn=>fn({data:m}));window.chrome??={};
  window.chrome.webview={addEventListener:(type,fn)=>{if(type==='message')listeners.push(fn);},postMessage:m=>{
   window.desktopSent.push(m);
   if(m.type==='ready')queueMicrotask(()=>window.desktopEmit({type:'stateLoaded',payload:JSON.parse(localStorage.getItem('fixture-state')||'null')}));
   if(m.type==='stateAccepted'||m.type==='saveState'){localStorage.setItem('fixture-state',JSON.stringify(m.payload));if(m.type==='stateAccepted')queueMicrotask(()=>window.desktopEmit({type:'storageReady'}));}
  }};
 });
 const page=await context.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto('https://mutimer.test');await page.waitForSelector('body[data-ready="true"]');await page.locator('[data-page="events"]').click();
 assert.match(await page.locator('#lucky-character').textContent(),/Connect a game client/);
 assert.equal(await page.evaluate(()=>state.lucky.settings.notifications),'auto');
 const now=Date.now();
 async function feed(ratings,names=['Alice','Bob','Carol'],at=now){await page.evaluate(({ratings,names,at})=>desktopEmit({type:'luckyRanking',status:'ready',at,rows:names.map((name,i)=>({rank:i+1,name,rating:ratings[i]}))}),{ratings,names,at});}
 await feed([1000,800,600]);assert.equal(await page.locator('[data-lucky-rank]').count(),3);
 assert.match(await page.locator('#lucky-notification-status').textContent(),/Connect a game client/);
 async function connect(name){await page.evaluate(name=>desktopEmit({type:'playerObservation',world_active:true,character_name:name,player:null,at:Date.now()}),name);}
 await connect('Alice');assert.match(await page.locator('#lucky-notification-status').textContent(),/armed for Alice/);assert.match(await page.locator('#lucky-character').textContent(),/#1/);
 await page.locator('#lucky-notifications').selectOption('off');
 await feed([1200,1000,600],['Bob','Alice','Carol'],now+120000);
 assert.equal(await page.evaluate(()=>desktopSent.filter(m=>m.type==='notification'&&m.title==='Lucky of the Day').length),0);
 await connect('Bob');assert.match(await page.locator('#lucky-notification-status').textContent(),/off.*manual override/);
 await page.reload();await page.waitForSelector('body[data-ready="true"]');await page.locator('[data-page="events"]').click();
 assert.equal(await page.locator('#lucky-notifications').inputValue(),'off');
 await connect('Alice');await feed([1200,1000,600],['Bob','Alice','Carol'],now+240000);
 await page.locator('#lucky-notifications').selectOption('auto');
 await feed([1300,1200,600],['Alice','Bob','Carol'],now+360000);
 assert.match(await page.locator('#lucky-notices').textContent(),/Alice moved from #2 to #1/);
 assert.equal(await page.evaluate(()=>desktopSent.filter(m=>m.type==='notification'&&m.title==='Lucky of the Day').length),1);
 await page.evaluate(()=>desktopEmit({type:'luckyRanking',status:'error',error:'Website access was blocked.'}));
 assert.equal(await page.locator('[data-lucky-rank]').count(),3);assert.match(await page.locator('#lucky-status').textContent(),/last successful reading/);
 await page.evaluate(()=>desktopEmit({type:'clientStatus',status:'disconnected',message:'Fixture disconnected'}));assert.match(await page.locator('#lucky-character').textContent(),/Connect a game client/);
 await page.locator('#lucky-source').click();assert.equal(await page.evaluate(()=>desktopSent.at(-1).type),'showLuckySource');
 await connect('Alice');await page.evaluate(()=>{$('content-scroll').scrollTop=0;});
 await page.screenshot({path:path.resolve(__dirname,'../artifacts/lucky-top3-ui.png'),fullPage:true});
 await page.locator('#language-select').selectOption('ru');await page.waitForFunction(()=>document.querySelector('#lucky-heading').textContent.includes('Топ-3'));
 assert.equal(await page.locator('[data-lucky-rank="1"] .lucky-name').textContent(),'Alice');
 assert.equal(await page.locator('#lucky-notifications').inputValue(),'auto');
 assert.deepEqual(errors,[]);await browser.close();console.log('PASS Lucky UI: empty identity, Top 3, automatic connected-name activation, manual Off/reconnect/reload, rank notification, stale-data retention, disconnect and source control.');
})().catch(e=>{console.error(e);process.exit(1);});
