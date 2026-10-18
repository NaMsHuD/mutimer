const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright');
const root = path.resolve(__dirname, '..');
const web = path.join(root, 'src/MuTimer.Desktop/Web');
const artifacts = path.join(root, 'artifacts');
const KEY = 'mu-timer.asgard.v2';
const errors = [];
async function serve(context) {
  await context.route('https://mutimer.test/**', route => {
    const file = new URL(route.request().url()).pathname.slice(1) || 'index.html';
    if (!['index.html', 'i18n.js', 'app.js', 'client-observer.js', 'event-logic.js', 'xp-tracker.js','build-advisor.js','dps-tracker.js','combat-ui.js','helper-model.js','helpers-ui.js','quest-model.js','quest-ui.js','lucky-model.js','lucky-ui.js','death-log.js', 'app-icon.png', 'app.css','ui-effects.js','character-viewer.js','premium-model.js','premium-ui.js','player-table.js','premium.css','galaxy.css','character.html','character-host.js'].includes(file)) return route.fulfill({ status: 404 });
    return route.fulfill({ body: fs.readFileSync(path.join(web, file)), contentType: file.endsWith('.css') ? 'text/css' : file.endsWith('.js') ? 'text/javascript' : 'text/html' });
  });
}
async function open(context) {
  const page = await context.newPage(); page.on('pageerror', error => errors.push(error.message));
  await page.clock.install({ time: new Date('2026-10-12T10:00:00Z') });
  await page.clock.pauseAt(new Date('2026-10-12T10:00:01Z'));
  await page.goto('https://mutimer.test/index.html'); await page.waitForSelector('body[data-ready="true"]'); return page;
}
const saved = page => page.evaluate(key => JSON.parse(localStorage.getItem(key)), KEY);
(async () => {
  fs.mkdirSync(artifacts, { recursive: true });
  const browser = await chromium.launch({ executablePath: process.env.MUTIMER_CHROMIUM || '/usr/bin/chromium', headless: true, args: ['--no-sandbox'] });
  let checkCount = 0;
  try {
    const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } }); await serve(context);
    const page = await open(context);
    const data = JSON.parse(fs.readFileSync(path.join(root, 'data/boss-catalogue.json'), 'utf8'));
    assert.equal(data.records.length, 83); assert.equal(new Set(data.records.map(r => r.name)).size, 29);
    assert.deepEqual(await page.evaluate(() => JSON.parse(document.getElementById('boss-catalogue').textContent).records), data.records);
    assert.equal(await page.locator('[data-boss]').count(), 83);
    await page.evaluate(() => clientList([{pid:0,supported:false,hash:'a'.repeat(64),label:'Installed Main.exe · update required'}]));
    assert.equal(await page.locator('#client-update-screen').isVisible(), true);
    await page.locator('#client-update-manual').click();
    assert.equal(await page.locator('#client-update-screen').isVisible(), false);
    await page.evaluate(() => clientList([{pid:42,supported:true,hash:'b'.repeat(64),compatible:true,label:'Main.exe · compatible'}]));
    assert.equal(await page.locator('#client-update-screen').isVisible(), false);
    assert.equal(await page.locator('.location-group').count(), 23);
    const locations = await page.locator('.location-heading h2').allTextContents();
    assert.deepEqual(locations, [...locations].sort(new Intl.Collator('en', { numeric: true }).compare));
    assert.equal(await page.locator('.time-value.untracked').count(), 82);
    assert.equal(await page.locator('.time-value.daily').count(), 1);
    checkCount++;

    for (const part of ['Dungeon 1', 'Dungeon 2']) {
      await page.locator('#location-filter').selectOption(part);
      assert.equal(await page.locator('[data-boss]').count(), 3);
      assert.deepEqual(await page.locator('.boss-name').allTextContents(), ['Ancient Lord (E) 1', 'Ancient Lord (E) 2', 'Ancient Lord (D)']);
      assert.equal(await page.locator('.boss-meta').filter({ hasText: /Timer [12] of 2/ }).count(), 2);
    }
    await page.locator('#location-filter').selectOption('Dungeon');
    assert.equal(await page.locator('[data-boss]').count(), 4);
    assert.ok(!(await page.locator('.boss-name').allTextContents()).some(name => name.startsWith('Ancient Lord')));
    checkCount++;

    await page.locator('#location-filter').selectOption('Dungeon 1');
    await page.locator('[data-boss="ancient-lord-e--dungeon-1"]').click();
    await page.locator('#record-kill').click(); assert.equal(await page.locator('#detail-countdown').textContent(), '30:00');
    let state = await saved(page);
    assert.equal(state.timers.length, 1); assert.equal(state.timers[0].id, 'ancient-lord-e--dungeon-1');
    await page.locator('#location-filter').selectOption('Dungeon 2');
    assert.equal(await page.locator('.time-value.untracked').count(), 3);
    await page.locator('[data-boss="ancient-lord-d--dungeon-2"]').click();
    await page.locator('#record-kill').click(); assert.equal(await page.locator('#detail-countdown').textContent(), '1:00:00');
    state = await saved(page); assert.equal(state.timers.length, 2);
    checkCount++;

    await page.reload(); await page.waitForSelector('body[data-ready="true"]');
    assert.equal((await saved(page)).timers.length, 2);
    await page.locator('#inspector-undo').click(); assert.equal((await saved(page)).timers.length, 1);
    assert.equal((await saved(page)).timers[0].id, 'ancient-lord-e--dungeon-1');
    checkCount++;

    await page.locator('#location-filter').selectOption('Swamp of Peace');
    await page.locator('[data-filter="shard"]').click(); assert.equal(await page.locator('[data-boss]').count(), 2);
    await page.locator('[data-boss="condor-beast--swamp-of-peace"]').click();
    await page.locator('#record-kill').click(); assert.equal(await page.locator('#detail-countdown').textContent(), '≈3:00:00');
    await page.clock.fastForward(3 * 3600000);
    assert.equal(await page.locator('#detail-countdown').textContent(), 'Window open');
    await page.clock.fastForward(4 * 3600000 + 1000);
    assert.equal(await page.locator('#detail-countdown').textContent(), 'Window passed');
    checkCount++;

    await page.locator('[data-filter="all"]').click(); await page.locator('#location-filter').selectOption('Bless Arena');
    await page.locator('[data-boss="asteroth--bless-arena"]').click();
    await page.locator('#record-kill').click(); assert.equal(await page.locator('#detail-countdown').textContent(), 'Time unknown');
    assert.equal((await saved(page)).timers.find(timer => timer.id === 'asteroth--bless-arena').alertAt, null);
    assert.match(await page.locator('#detail-caption').textContent(), /No 24-hour countdown/);
    checkCount++;

    await page.locator('#location-filter').selectOption('Elbeland');
    await page.locator('[data-boss="ragehorn--elbeland"]').click(); await page.locator('#record-kill').click();
    assert.equal(await page.locator('#detail-countdown').textContent(), '1:18:00');
    await page.locator('#location-filter').selectOption('all'); await page.locator('#boss-search').fill('Erohim');
    assert.equal(await page.locator('[data-boss]').count(), 4);
    await page.locator('[data-boss="erohim--land-of-trial-2"]').click(); await page.locator('#record-kill').click();
    assert.equal(await page.locator('#detail-countdown').textContent(), '25:00:00');
    checkCount++;

    await page.locator('#boss-search').fill(''); await page.locator('#location-filter').selectOption('Land of Trial 1');
    assert.equal(await page.locator('[data-boss="ancient-lord-a--land-of-trial"]').count(), 1);
    await page.locator('[data-filter="ancient"]').click(); assert.equal(await page.locator('[data-boss]').count(), 6);
    await page.locator('[data-filter="high-value"]').click(); assert.equal(await page.locator('[data-boss]').count(), 3);
    await page.locator('[data-filter="all"]').click(); await page.locator('#location-filter').selectOption('all'); await page.locator('#boss-search').fill('nothing-matches');
    assert.equal(await page.locator('[data-boss]').count(), 0); assert.ok(await page.locator('#inspector').isHidden());
    await page.locator('#boss-search').fill(''); await page.locator('#location-filter').selectOption('Dungeon 1');
    await page.locator('[data-boss]').first().focus(); await page.keyboard.press('ArrowDown');
    assert.equal(await page.evaluate(() => document.activeElement.dataset.boss), 'ancient-lord-e--dungeon-1--2');
    await page.keyboard.press('ArrowUp'); assert.equal(await page.evaluate(() => document.activeElement.dataset.boss), 'ancient-lord-e--dungeon-1');
    checkCount++;

    await page.locator('#focus-toggle').click(); assert.ok(await page.locator('#compact-record').isVisible());
    await page.locator('#compact-record').click(); await page.locator('#focus-toggle').click();
    await page.locator('[data-page="settings"]').click(); await page.locator('#motion-toggle').check(); await page.locator('#topmost-toggle').check(); await page.locator('#lead-select').selectOption('60');
    const file = page.waitForEvent('download'); await page.locator('#export-backup').click();
    await (await file).saveAs(path.join(artifacts, 'UI-state.json'));
    assert.deepEqual(JSON.parse(fs.readFileSync(path.join(artifacts, 'UI-state.json'))), await saved(page));
    await page.reload(); await page.waitForSelector('body[data-ready="true"]'); await page.locator('[data-page="settings"]').click();
    assert.ok(await page.locator('#motion-toggle').isChecked()); assert.ok(await page.locator('#topmost-toggle').isChecked());
    assert.equal(await page.locator('#lead-select').inputValue(), '60');
    checkCount++;
    await context.close();

    const migration = await browser.newContext(); await serve(migration);
    const legacy = { schemaVersion: 1, selectedGroupId: 'ancient-lord-e--dungeon', settings: { audio: false, leadSeconds: 180, reducedMotion: false, topmost: false },
      timers: [{ id: 'ancient-lord-e--dungeon', name: 'Ancient Lord (E)', map: 'Dungeon', killAt: 1791799000000, eventId: 'old-dungeon-event', intervalSeconds: 1800, deadlineUtcMs: 1791800800000 }], history: [] };
    await migration.addInitScript(value => localStorage.setItem('mu-timer.asgard.v1', JSON.stringify(value)), legacy);
    const migrated = await open(migration); const converted = await saved(migrated);
    assert.equal(converted.timers.length, 0); assert.equal(converted.archived.length, 1); assert.deepEqual(converted.legacyBackup, legacy);
    assert.ok(await migrated.locator('#storage-warning').isVisible());
    assert.equal(await migrated.locator('[data-boss="ancient-lord-e--dungeon-1"] .time-value').textContent(), 'Not tracked');
    assert.equal(await migrated.locator('[data-boss="ancient-lord-e--dungeon-2"] .time-value').textContent(), 'Not tracked');
    checkCount++;
    await migration.close();

    const corrupt = await browser.newContext(); await serve(corrupt);
    await corrupt.addInitScript(key => localStorage.setItem(key, '{unreadable'), KEY);
    const broken = await open(corrupt); await broken.locator('#record-kill').click();
    assert.equal(await broken.evaluate(key => localStorage.getItem(key), KEY), '{unreadable');
    assert.ok(await broken.locator('#storage-warning').isVisible()); checkCount++; await corrupt.close();

    const mismatch = await browser.newContext(); await serve(mismatch);
    const wrong = JSON.parse(fs.readFileSync(path.join(artifacts, 'UI-state.json')));
    wrong.timers[0].map = 'Dungeon 2';
    await mismatch.addInitScript(({ key, value }) => localStorage.setItem(key, JSON.stringify(value)), { key: KEY, value: wrong });
    const rejected = await open(mismatch);
    assert.match(await rejected.locator('#storage-warning').textContent(), /location does not match/);
    assert.equal((await saved(rejected)).timers[0].map, 'Dungeon 2'); checkCount++; await mismatch.close();

    const preview = await browser.newContext({ viewport: { width: 1440, height: 1000 } }); await serve(preview);
    const view = await open(preview);
    assert.ok(await view.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await view.screenshot({ path: path.join(artifacts, 'locations-preview.png'), fullPage: true });
    await view.locator('#location-filter').selectOption('Dungeon 1'); await view.locator('#record-kill').click();
    await view.clock.runFor(8000);
    await view.screenshot({ path: path.join(artifacts, 'dungeon-preview.png'), fullPage: true });
    await view.locator('#focus-toggle').click(); await view.setViewportSize({ width: 860, height: 650 });
    assert.ok(await view.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await view.screenshot({ path: path.join(artifacts, 'compact-preview.png'), fullPage: true });
    await view.setViewportSize({ width: 420, height: 900 }); assert.ok(await view.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    checkCount++; await preview.close();
    assert.deepEqual(errors, []);
    fs.writeFileSync(path.join(artifacts, 'UI-checks.json'), JSON.stringify({ passed: true, groups: checkCount, errors }, null, 2));
    process.stdout.write(JSON.stringify({ passed: true, groups: checkCount, errors }) + '\n');
  } finally { await browser.close(); }
})().catch(error => { process.stderr.write(error.stack + '\n'); process.exitCode = 1; });
