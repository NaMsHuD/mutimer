const { chromium } = require('playwright');
const path = require('path');
const fs = require('fs');
const http = require('http');

(async () => {
  const webRoot = path.resolve(__dirname, '../src/China1.Desktop/Web');
  const server = http.createServer((request, response) => {
    const pathname = decodeURIComponent(new URL(request.url, 'http://localhost').pathname);
    const relative = pathname === '/' ? 'index.html' : pathname.slice(1);
    const file = path.resolve(webRoot, relative);
    if (!file.startsWith(webRoot + path.sep) || !fs.existsSync(file) || !fs.statSync(file).isFile()) { response.writeHead(404).end(); return; }
    const type = file.endsWith('.html') ? 'text/html' : file.endsWith('.css') ? 'text/css' : file.endsWith('.js') ? 'text/javascript' : 'application/json';
    response.writeHead(200, { 'content-type': type }); fs.createReadStream(file).pipe(response);
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const browser = await chromium.launch({ headless: true, executablePath: process.env.CHINA1_CHROMIUM || '/usr/bin/chromium', args: ['--disable-gpu'] });
  const page = await browser.newPage({ viewport: { width: 1440, height: 900 }, deviceScaleFactor: 1 });
  await page.addInitScript(() => {
    window.__sent = [];
    window.addEventListener('china1-send', event => window.__sent.push(event.detail));
  });
  const target = `http://127.0.0.1:${server.address().port}/`;
  await page.goto(target, { waitUntil: 'load' });
  const check = async (condition, message) => { if (!await condition()) throw new Error(message); console.log('PASS ' + message); };
  await check(async () => (await page.evaluate(() => window.__sent.some(x => x.type === 'ready'))), 'real interface sends ready handshake');
  await page.evaluate(() => China1.receive({ type: 'bootstrap', payload: {
    version: '0.2.0', verification: { fixturePreview: true },
    settings: { accent: '#8B7CFF', nearbyLimit: 5, enemySort: 'distance', enemyExpanded: true, notificationSettingsExpanded: false, playerNames: true, notifications: { enabled: true, leadMinutes: 10, opacity: .92, durationSeconds: 8 }, enemyOverlay: { enabled: false, opacity: .88, clickThrough: true, x: 24, y: 120 }, xpOverlay: { enabled: false, opacity: .88, clickThrough: true, x: 24, y: 120 }, dpsOverlay: { enabled: false, opacity: .88, clickThrough: true, x: 24, y: 280 }, pickup: { enabled: false, filters: ['jewel-bless'], intervalMilliseconds: 800, retryMilliseconds: 2500, radiusTiles: 3 } }
  }}));
  const observation = (source, value, detail = null) => ({ availability: value === null ? 'unsupported' : 'available', source, observedAt: new Date().toISOString(), value, detail });
  await page.evaluate(({ observation }) => {}, { observation: null }).catch(() => {});
  await page.evaluate(() => China1.receive({ type: 'snapshot', payload: {
    sessionId: 'fixture-session', observedAt: new Date().toISOString(), clientProfile: 'bless-reforged-2026-10-13', clientHash: '9d81…',
    character: { availability: 'available', source: 'clientMemory', value: { nickname: 'VerifiedFixture', classId: 3, level: 400, experience: 987654321, nextExperience: 1000000000 } },
    stats: { availability: 'available', source: 'clientMemory', value: { strength: 1400, agility: 980, vitality: 1120, energy: 760, command: 0, maximumHealth: 18450, maximumMana: 9320, maximumAgility: 7100 } },
    equipment: { availability: 'available', source: 'clientMemory', value: { items: [{ slot: 0, type: 19, level: 13, name: 'Fixture Sword', durability: 80, skill: true, luck: true, excellentFlags: 3, ancientVersion: 1, visualOnly: false, twoHand: false, damageMin: 120, damageMax: 180, defense: 20, magicDefense: 0, speed: 15, magicPower: 0, requirements: { strength: 300, agility: 0, vitality: 0, energy: 0, command: 0 }, requiredLevel: 250 }], provenance: 'Fixture', addedStats: { strength: 25, agility: 30, vitality: 0, energy: 0, command: 0 }, availablePoints: 450, attackSpeed: 165, magicSpeed: 142 } },
    world: { availability: 'available', source: 'clientMemory', value: { mapId: 110, mapName: 'Arkania', heroPosition: { x: 1250, y: 3450, z: 20 }, server: { realm: 'Asgard', index: 1, key: 'main', label: 'Main' } } },
    nearbyPlayers: { availability: 'available', source: 'clientReceivedCache', value: [
      { objectId: 400, receivedName: 'Astra', classId: 2, level: null, position: { x: 1370, y: 3450, z: 20 }, distanceTiles: 1.2, receivedHealth: 12345, receivedMana: 700, visualEquipment: [], observedDps: 18420, observedDamage: 146800, resourceFreshness: 'Client-received cache; packet age is not exposed', nameIsUnknown: false },
      { objectId: 401, receivedName: 'Unknown', classId: 1, level: null, position: { x: 1590, y: 3450, z: 20 }, distanceTiles: 3.4, receivedHealth: null, receivedMana: null, visualEquipment: [], observedDps: 7320, observedDamage: 42800, resourceFreshness: 'Client-received cache; packet age is not exposed', nameIsUnknown: true },
      { objectId: 402, receivedName: 'Sable', classId: 0, level: null, position: { x: 2110, y: 3450, z: 20 }, distanceTiles: 8.6, receivedHealth: 8032, receivedMana: 3800, visualEquipment: [], observedDps: 0, observedDamage: 0, resourceFreshness: 'Client-received cache; packet age is not exposed', nameIsUnknown: false }
    ] },
    groundItems: { availability: 'available', source: 'clientMemory', value: [{ slot: 2, type: 41, level: 0, name: 'Jewel of Bless', visible: true, position: { x: 1300, y: 3450, z: 20 } }] },
    damage: { availability: 'available', source: 'clientVisualState', value: [{ slot: 0, damage: 12000, x: 1370, y: 3450, z: 20, gravity: 10, kind: 'excellent', doubleVisual: false, compact: false }] },
    enemyCapabilities: { receivedNames: true, class: true, position: true, receivedHealthMana: true, level: false, baseStats: false, shield: false, fullEquipment: false, gearScore: false, authoritativeDps: false }
  }}));
  await page.evaluate(() => China1.receive({ type: 'metrics', payload: {
    xp: { active: true, gained: 420000, lost: 0, net: 420000, activeSeconds: 180, recentPerHour: 8400000, sessionPerHour: 8400000, secondsToNext: 360, character: 'VerifiedFixture', level: 400, status: 'Observed XP counters.' },
    dps: { active: true, totalDamage: 146800, hits: 12, activeSeconds: 8, recentDps: 18420, sessionDps: 18350, hourProjection: 66312000, compactHits: 0, doubleVisualHits: 1, kinds: [{ kind: 'excellent', hits: 8, damage: 110000 }, { kind: 'critical', hits: 4, damage: 36800 }], status: 'Fresh visuals.' }
  }}));
  await page.evaluate(() => China1.receive({ type: 'bossState', payload: {
    kills: [{ id: 'fixture-kill', bossId: 'ancient-lord-e--dungeon-1', server: 'Main', killedAt: new Date().toISOString() }],
    timers: [{ boss: { id: 'ancient-lord-e--dungeon-1', name: 'Ancient Lord (E)', map: 'Dungeon 1', category: 'ancient', respawn: { kind: 'interval', raw: '30min', nominalSeconds: 1800 }, uncertain: false }, server: 'Main', killedAt: new Date().toISOString(), startsAt: new Date(Date.now() + 1800000).toISOString(), endsAt: new Date(Date.now() + 1800000).toISOString(), status: 'Upcoming' }]
  }}));
  await check(async () => await page.locator('#hero-name').textContent() === 'VerifiedFixture', 'supported character observation renders');
  await check(async () => await page.locator('#verification-badge').textContent() === 'Fixture preview', 'fixture screenshot is visibly labelled');
  await page.screenshot({ path: path.resolve(__dirname, '../artifacts/china1-overview.png'), fullPage: true });
  await page.click('[data-page="enemy"]');
  await check(async () => await page.locator('.enemy-row').count() === 3, 'Enemy Info renders received players');
  await check(async () => (await page.locator('#enemy-capabilities').textContent()).includes('Level · unavailable'), 'unsupported enemy level is explicit');
  await check(async () => (await page.locator('#enemy-list').textContent()).includes('packet age unknown'), 'received resources disclose unknown freshness');
  await page.selectOption('#enemy-sort', 'dps');
  await check(async () => (await page.locator('.enemy-row strong').first().textContent()) === 'Astra', 'DPS sorting is applied');
  await page.locator('#player-names').evaluate(element => { element.checked = false; element.dispatchEvent(new Event('change', { bubbles: true })); });
  await check(async () => (await page.locator('.enemy-row strong').first().textContent()) === 'Nearby player', 'Player Names toggle hides received names');
  await page.locator('#player-names').evaluate(element => { element.checked = true; element.dispatchEvent(new Event('change', { bubbles: true })); });
  await page.screenshot({ path: path.resolve(__dirname, '../artifacts/china1-enemy-info.png'), fullPage: true });
  await page.click('[data-page="bosses"]');
  await page.waitForFunction(() => document.querySelectorAll('#boss-select option').length > 20);
  await check(async () => (await page.locator('#boss-timers').textContent()).includes('Ancient Lord'), 'boss tracker renders persisted respawn timer');
  await page.fill('#boss-search', 'Asteroth');
  await check(async () => await page.locator('#boss-select option').count() === 1, 'boss catalogue search filters by name');
  await page.click('#boss-record');
  await check(async () => await page.evaluate(() => window.__sent.some(x => x.type === 'recordBoss' && x.server === 'Main')), 'boss kill uses native persistence bridge');
  await page.click('[data-page="xp"]');
  await check(async () => await page.locator('#xp-rate').textContent() === '8,400,000', 'XP tracker renders native active-time rate');
  await page.click('[data-page="dps"]');
  await check(async () => await page.locator('.breakdown-row').count() === 2, 'DPS tracker renders damage type breakdown');
  await page.click('[data-page="build"]');
  await page.waitForFunction(() => document.querySelector('#build-damage').textContent !== '—');
  await check(async () => (await page.locator('#gear-list').textContent()).includes('Fixture Sword'), 'stats build uses automatic equipment detection');
  await check(async () => Number((await page.locator('#build-damage').textContent()).replaceAll(',', '')) > 0, 'stats build calculates published formula estimate');
  await page.screenshot({ path: path.resolve(__dirname, '../artifacts/china1-trackers.png'), fullPage: true });
  await page.click('[data-page="settings"]');
  await check(async () => await page.locator('#notification-body').isHidden(), 'Desktop Notifications starts collapsed');
  await page.click('#notification-toggle');
  await check(async () => await page.locator('#notification-body').isVisible(), 'Desktop Notifications expands');
  await page.fill('#notification-lead', '15'); await page.locator('#notification-lead').dispatchEvent('change');
  await page.waitForTimeout(180);
  await check(async () => await page.evaluate(() => window.__sent.some(x => x.type === 'saveSettings' && x.settings.notifications.leadMinutes === 15)), 'settings changes use native persistence bridge');
  await page.locator('#xp-overlay-enabled').check(); await page.waitForTimeout(180);
  await check(async () => await page.evaluate(() => window.__sent.some(x => x.type === 'saveSettings' && x.settings.xpOverlay.enabled === true)), 'XP overlay toggle survives the settings bridge');
  await page.screenshot({ path: path.resolve(__dirname, '../artifacts/china1-settings.png'), fullPage: true });
  await page.click('[data-page="character"]');
  await check(async () => (await page.locator('#character-status').textContent()).includes('will not substitute a generic model'), 'character preview refuses generic substitution');
  await page.screenshot({ path: path.resolve(__dirname, '../artifacts/china1-character.png'), fullPage: true });
  await page.setViewportSize({ width: 900, height: 650 });
  await check(async () => (await page.locator('.rail').boundingBox()).width === 76, 'compact desktop layout collapses navigation rail');
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await check(async () => await page.evaluate(() => getComputedStyle(document.querySelector('.page')).animationName === 'none'), 'reduced-motion preference disables animation');
  await browser.close();
  await new Promise(resolve => server.close(resolve));
  console.log('22/22 China#1 browser checks passed.');
})().catch(error => { console.error(error); process.exit(1); });
