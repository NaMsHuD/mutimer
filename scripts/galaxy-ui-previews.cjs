const fs = require('node:fs');
const path = require('node:path');
let playwright;
try { playwright = require('playwright'); }
catch { playwright = require('../artifacts/ui-tools/node_modules/playwright'); }

const browserPath = process.env.MUTIMER_CHROMIUM || (process.platform === 'win32'
  ? 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe'
  : '/usr/bin/chromium');

(async () => {
  const output = path.resolve('artifacts/ui-redesign');
  const web = path.resolve('src/MuTimer.Desktop/Web');
  fs.mkdirSync(output, { recursive: true });
  const browser = await playwright.chromium.launch({
    executablePath: browserPath,
    headless: true,
    args: ['--no-sandbox', '--use-angle=swiftshader', '--enable-unsafe-swiftshader']
  });
  try {
    const context = await browser.newContext({ viewport: { width: 1440, height: 960 }, deviceScaleFactor: 1 });
    await context.route('https://mutimer.test/**', route => {
      const name = new URL(route.request().url()).pathname.slice(1) || 'index.html';
      const file = path.join(web, name);
      if (!/^[\w-]+\.(html|js|css|png)$/.test(name) || !fs.existsSync(file)) return route.fulfill({ status: 404 });
      return route.fulfill({
        body: fs.readFileSync(file),
        contentType: name.endsWith('.js') ? 'text/javascript' : name.endsWith('.css') ? 'text/css' : name.endsWith('.png') ? 'image/png' : 'text/html'
      });
    });
    await context.addInitScript(() => {
      let listener;
      window.chrome.webview = { addEventListener: (_name, fn) => listener = fn, postMessage: () => {} };
      window.emitNative = message => listener({ data: message });
    });
    const page = await context.newPage();
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    await page.goto('https://mutimer.test');
    await page.evaluate(() => { emitNative({ type: 'stateLoaded', payload: null }); emitNative({ type: 'storageReady' }); });
    await page.waitForSelector('body[data-ready="true"]');
    await page.evaluate(() => {
      window.MuGalaxy?.refresh(state.companion.appearance, true);
      emitNative({ type: 'clientStatus', status: 'connected', kind: 'main', character_name: 'ChuinonVN' });
      emitNative({ type: 'playerObservation', kind: 'main', character_name: 'ChuinonVN', world_active: true, at: Date.now(), server: { realm: 'Asgard' } });
      emitNative({ type: 'luckyRanking', at: Date.now(), rows: [
        { rank: 1, name: 'ChuinonVN', rating: 224075 },
        { rank: 2, name: 'Raigor', rating: 219840 },
        { rank: 3, name: 'ZalupaEgor', rating: 213610 }
      ] });
      emitNative({ type: 'questProgress', kind: 'main', character_name: 'ChuinonVN', realm: 'Asgard', target: 'Satyros', completed: 389, required: 700, at: Date.now() });
    });

    const capture = async (pageName, fileName) => {
      await page.locator(`[data-page="${pageName}"]`).click();
      await page.waitForTimeout(700);
      await page.evaluate(() => { const scroller = document.getElementById('content-scroll'); if (scroller) scroller.scrollTop = 0; const section=document.querySelector('#content-scroll>section:not([hidden])');section?.classList.remove('menu-enter');section?.getAnimations().forEach(animation=>animation.finish()); });
      await page.screenshot({ path: path.join(output, fileName) });
    };
    await capture('timers', '01-observatory.png');
    await capture('events', '02-events.png');
    await capture('quests', '03-quests.png');
    await capture('appearance', '04-appearance.png');
    if (errors.length) throw new Error(errors.join('\n'));
    console.log(`Wrote four UI previews to ${output}`);
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error); process.exit(1); });
