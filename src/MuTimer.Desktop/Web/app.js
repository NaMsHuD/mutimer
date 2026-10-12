'use strict';
const $ = id => document.getElementById(id);
const catalogue = JSON.parse($('boss-catalogue').textContent);
const records = catalogue.records;
const byId = new Map(records.map(record => [record.id, record]));
const legacyById = new Map(catalogue.migration_records.map(record => [record.id, record]));
const bridge = window.chrome?.webview;
const KEY = 'mu-timer.asgard.v2';
const OLD_KEY = 'mu-timer.asgard.v1';
const labels = { ancient: 'Ancient / Set', shard: 'Condor shard', 'high-value': 'High value' };
const collator = new Intl.Collator('en', { numeric: true });
const ui = { category: 'all', location: 'all', search: '', compact: false, page: 'timers', favorites: false };
let state = fresh(), ready = false, blocked = false, toastTimeout, audio, originalRaw = null;
let storageReady = !bridge, storageMessage = '', recoveryArchive = null;
const escaped = value => String(value).replace(/[&<>"']/g, char => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[char]));
const clone = value => JSON.parse(JSON.stringify(value));
const emptyTimer = record => ({ id: record.id, name: record.name, map: record.map, killAt: null, eventId: null, rule: null, alertAt: null });
function fresh() {
  return { schemaVersion: 2, selectedGroupId: 'bullfighter-conqueror--ruined-lorencia',
    settings: { audio: false, leadSeconds: 180, reducedMotion: false, topmost: false, sightingAlerts: true, sightingAudio: false, socketPath: "" },
    favorites: [], observations: [], timers: [], history: [], delivered: [], archived: [], legacyBackup: null };
}
function timerFor(id) { return state.timers.find(timer => timer.id === id) ?? emptyTimer(byId.get(id)); }
function ruleFor(id) { return timerFor(id).rule ?? byId.get(id).respawn; }
function duration(ms) {
  const total = Math.max(0, Math.ceil(ms / 1000)), hours = Math.floor(total / 3600);
  const minutes = Math.floor(total % 3600 / 60), seconds = total % 60;
  return `${hours ? `${hours}:` : ''}${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`;
}
function clock(time) { return time === null ? 'Not recorded' : new Intl.DateTimeFormat('en-GB', { timeZone: 'Europe/Riga', hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false }).format(time); }
function timeWithDate(time) { return new Intl.DateTimeFormat('en-GB', { timeZone: 'Europe/Riga', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false }).format(time); }
function status(id, now = Date.now()) {
  const timer = timerFor(id), rule = ruleFor(id);
  if (rule.kind === 'daily') return { value: 'Daily', caption: 'Spawn time unknown', detail: 'Time unknown', note: 'A daily spawn time and server time zone are needed. No 24-hour countdown is assumed.', css: 'daily' };
  if (timer.killAt === null) return { value: 'Not tracked', caption: 'Record a kill to start', detail: 'No timer yet', note: 'Select this boss and location when recording a kill.', css: 'untracked' };
  const approximate = rule.approximate ? '≈' : '';
  if (rule.kind === 'window') {
    const start = timer.killAt + rule.minimum_seconds * 1000, end = timer.killAt + rule.maximum_seconds * 1000;
    if (now < start) return { value: approximate + duration(start - now), caption: 'Window opens', detail: approximate + duration(start - now), note: `Approximate 3–7 h window. Ends ${timeWithDate(end)}.`, css: 'approximate' };
    if (now <= end) return { value: 'Window open', caption: `Ends ${clock(end)}`, detail: 'Window open', note: `Possible spawn until ${timeWithDate(end)}. A spawn is not confirmed.`, css: 'window-open' };
    return { value: 'Window passed', caption: 'Check the map', detail: 'Window passed', note: 'The supplied window has elapsed. A spawn is not confirmed.', css: 'window-passed' };
  }
  const deadline = timer.killAt + rule.nominal_seconds * 1000;
  if (now < deadline) return { value: approximate + duration(deadline - now), caption: `Estimate ${clock(deadline)}`, detail: approximate + duration(deadline - now), note: rule.approximate ? 'Approximate interval; variation bounds are unspecified.' : `Estimated for ${timeWithDate(deadline)}.`, css: rule.approximate ? 'approximate' : 'listed' };
  return { value: 'Estimate reached', caption: 'Spawn unconfirmed', detail: 'Estimate reached', note: 'The interval has elapsed. Check the location; this does not confirm a spawn.', css: 'expired' };
}
function visible() {
  return records.filter(record => (ui.category === 'all' || record.category === ui.category) &&
    (ui.location === 'all' || record.map === ui.location) && (!ui.favorites || state.favorites.includes(record.id)) && `${record.name} ${record.map}`.toLowerCase().includes(ui.search))
    .sort((a, b) => collator.compare(a.map, b.map) ||
      (a.respawn.nominal_seconds ?? a.respawn.minimum_seconds ?? Infinity) - (b.respawn.nominal_seconds ?? b.respawn.minimum_seconds ?? Infinity) || collator.compare(a.name, b.name));
}
function intervalLabel(rule) { return rule.raw === '1.3h' ? '1 h 18 min' : rule.raw; }
function initials(name) { const grade = name.match(/\(([A-E])\)/); return grade ? `A${grade[1]}` : name.split(' ').slice(0, 2).map(word => word[0]).join(''); }
function renderList() {
  const shown = visible(), groups = new Map();
  for (const record of shown) { if (!groups.has(record.map)) groups.set(record.map, []); groups.get(record.map).push(record); }
  if (shown.length && !shown.some(record => record.id === state.selectedGroupId)) { state.selectedGroupId = shown[0].id; save(); }
  $('boss-list').innerHTML = shown.length ? [...groups].map(([map, bosses]) => `<section class="location-group" data-location="${escaped(map)}"><header class="location-heading"><h2>${escaped(map)}</h2><span>${bosses.length} ${bosses.length === 1 ? 'boss' : 'bosses'}</span></header><div class="location-rows">${bosses.map(record => {
    const item = status(record.id);
    return `<div class="boss-entry"><button class="boss-row${record.respawn.approximate ? ' approximate' : ''}${record.id === state.selectedGroupId ? ' selected' : ''}" data-boss="${record.id}" aria-pressed="${record.id === state.selectedGroupId}" aria-label="${escaped(record.name)}, ${escaped(map)}, ${escaped(item.value)}"><span class="boss-initial" aria-hidden="true">${initials(record.name)}</span><span class="boss-info"><span class="boss-name">${escaped(record.name)}</span><span class="boss-meta"><span>${labels[record.category]}</span><span class="separator">·</span><span class="type-label">${escaped(intervalLabel(record.respawn))}</span>${record.spawn_count ? '<span class="separator">·</span><span>1 in this part</span>' : ''}${record.uncertain ? '<span class="uncertain-badge">Uncertain</span>' : ''}</span></span><span class="boss-time"><span class="time-value ${item.css}">${escaped(item.value)}</span><span class="time-caption">${escaped(item.caption)}</span></span><span class="row-chevron" aria-hidden="true"></span></button><button class="favorite-star${state.favorites.includes(record.id) ? ' active' : ''}" data-favorite="${record.id}" aria-pressed="${state.favorites.includes(record.id)}" aria-label="${state.favorites.includes(record.id) ? 'Unfavorite' : 'Favorite'} ${escaped(record.name)}, ${escaped(map)}">${state.favorites.includes(record.id) ? '★' : '☆'}</button></div>`;
  }).join('')}</div></section>`).join('') : '<div class="empty-list">No matching bosses or locations.</div>';
  $('list-summary').textContent = `${groups.size} ${groups.size === 1 ? 'location' : 'locations'} · ${shown.length} entries · ${state.timers.filter(timer => timer.killAt !== null).length} tracked`;
  $('nav-count').textContent = records.length;
  $('inspector').hidden = shown.length === 0;
  $('compact-record').disabled = $('compact-correct').disabled = shown.length === 0 || !ready;
  document.querySelectorAll('[data-filter]').forEach(button => { button.classList.toggle('active', button.dataset.filter === ui.category); button.setAttribute('aria-pressed', String(button.dataset.filter === ui.category)); });
  if (shown.length) renderInspector();
}
function renderInspector() {
  const record = byId.get(state.selectedGroupId); if (!record) return;
  const timer = timerFor(record.id), item = status(record.id), rule = ruleFor(record.id);
  const event = state.history.find(event => event.id === timer.eventId && !event.undone);
  $('inspector').innerHTML = `<div class="inspector-main"><div class="inspector-eyebrow"><span>SELECTED LOCATION</span><span class="demo-chip">${event?.type === 'clientKill' ? 'CLIENT DEATH' : 'MANUAL'}</span></div><h2>${escaped(record.name)}</h2><p class="inspector-map">${escaped(record.map)}${record.spawn_count ? ' · 1 monster in this part' : ''}</p><div class="detail-status">${rule.kind === 'window' ? 'Respawn window' : rule.kind === 'daily' ? 'Daily schedule' : 'Respawn estimate'}</div><div class="detail-countdown ${['untracked', 'daily', 'expired', 'window-open', 'window-passed'].includes(item.css) ? 'phrase' : ''} ${item.css}" id="detail-countdown">${escaped(item.detail)}</div><p class="detail-caption" id="detail-caption">${escaped(item.note)}</p></div><div class="inspector-facts"><hr class="detail-divider"><div class="detail-facts"><div><div class="detail-fact-label">LISTED INTERVAL</div><div class="detail-fact-value">${escaped(intervalLabel(rule))}</div></div><div><div class="detail-fact-label">LAST KILL</div><div class="detail-fact-value">${clock(timer.killAt)}</div></div></div>${record.uncertain ? `<div class="notice"><p class="notice-text">${escaped(record.uncertainty_note)}. No percentage is inferred.</p></div>` : ''}</div><div class="inspector-actions"><button class="button primary" id="record-kill" ${ready ? '' : 'disabled'}>Record kill now</button><button class="button ghost" id="correct-time" ${ready ? '' : 'disabled'}>Correct kill time</button>${event ? '<button class="button ghost small" id="inspector-undo">Undo last record</button>' : ''}</div><p class="inspector-disclaimer">This record affects ${escaped(record.map)} only. Intervals follow your configuration; actual spawns remain unconfirmed. Automatic estimates use the latest observed kill here; multiple spawn instances may exist.</p>`;
  $('record-kill').onclick = () => recordKill(record.id, Date.now(), 'manualKill');
  $('correct-time').onclick = correction;
  if ($('inspector-undo')) $('inspector-undo').onclick = () => undo(event.id);
}
function renderHistory() {
  renderReviews();
  $('history-list').innerHTML = state.history.length ? [...state.history].reverse().map(event => `<div class="history-row${event.undone ? ' undone' : ''}"><div><div class="history-item-title">${escaped(event.name)} · ${escaped(event.map)}</div><div class="history-item-meta">${timeWithDate(event.killAt)} · ${event.type === 'clientKill' ? event.source?.captureMethod === 'native-state' ? 'Observed death state · local observation time' : 'Client-confirmed death · client UTC time' : event.type === 'manualCorrection' ? 'Correction' : 'Manual kill'}</div></div>${event.undone ? '<span class="history-state">Undone</span>' : timerFor(event.bossId).eventId === event.id ? `<button class="button small" data-undo="${event.id}">Undo</button>` : '<span class="history-state">Earlier record</span>'}</div>`).join('') : '<div class="empty-list">No kills recorded yet.</div>';
}
function settings() {
  $('sighting-toggle').checked = state.settings.sightingAlerts; $('sighting-audio-toggle').checked = state.settings.sightingAudio;
  $('audio-toggle').checked = state.settings.audio; $('preview-sound').disabled = !state.settings.audio;
  $('motion-toggle').checked = state.settings.reducedMotion; $('topmost-toggle').checked = state.settings.topmost;
  $('lead-select').value = String(state.settings.leadSeconds); document.body.classList.toggle('reduce-motion', state.settings.reducedMotion);
}
function send(message) { if (bridge) bridge.postMessage(message); }
function warn(message) { $('storage-warning').hidden = false; $('storage-warning').textContent = message; }
function storagePanel() {
  $('storage-recovery').hidden = !blocked;
  $('storage-reason').textContent = storageMessage;
  $('storage-archive').hidden = !recoveryArchive;
  $('storage-archive').textContent = recoveryArchive ? `Original files preserved in ${recoveryArchive}` : '';
}
function storageFailure(message) {
  blocked = true; storageReady = false; storageMessage = message;
  warn(message); $('storage-indicator').textContent = 'Storage error'; storagePanel();
  clientStatus({status: 'disconnected', message: `Storage: ${message}`});
}
function save() {
  if (!ready || blocked) return;
  try {
    if (bridge) { $('storage-indicator').textContent = 'Saving…'; send({ type: 'saveState', payload: state }); }
    else { localStorage.setItem(KEY, JSON.stringify(state)); $('storage-indicator').textContent = 'Saved locally'; }
  } catch (error) { storageFailure(`Changes cannot be saved: ${error.message}. Export before closing.`); }
}
function makeTimer(record, killAt, eventId, rule) {
  return { id: record.id, name: record.name, map: record.map, killAt, eventId, rule,
    alertAt: rule.kind === 'daily' ? null : killAt + (rule.kind === 'window' ? rule.minimum_seconds : rule.nominal_seconds) * 1000 };
}
function recordKill(id, killAt, type, source = null) {
  if (!ready || blocked || !storageReady) { toast(storageMessage || 'Storage is still initializing.'); return; }
  if (state.history.length >= 20000) { toast('History is full. Export a backup before recording more kills.'); return; }
  const record = byId.get(id), eventId = crypto.randomUUID();
  const previousTimer = clone(timerFor(id));
  const timer = makeTimer(record, killAt, eventId, clone(record.respawn));
  state.history.push({ id: eventId, bossId: id, name: record.name, map: record.map, at: Date.now(), killAt, type, source, undone: false, previousTimer });
  state.timers = state.timers.filter(timer => timer.id !== id); state.timers.push(timer);
  renderList(); renderHistory(); save(); toast(`${type === 'clientKill' ? 'Death observed' : 'Kill recorded'} · ${record.map}`, eventId);
}
function undo(eventId) {
  if (blocked || !storageReady) return;
  const event = state.history.find(event => event.id === eventId);
  if (!event || event.undone || timerFor(event.bossId).eventId !== eventId) return;
  event.undone = true;
  state.timers = state.timers.filter(timer => timer.id !== event.bossId);
  if (event.previousTimer.killAt !== null) state.timers.push(clone(event.previousTimer));
  renderList(); renderHistory(); save(); toast('Previous timer restored.');
}
function toast(message, eventId = null) {
  clearTimeout(toastTimeout); $('toast-text').textContent = message; $('toast').hidden = false; $('toast-undo').hidden = !eventId;
  $('toast-undo').onclick = () => undo(eventId); toastTimeout = setTimeout(() => { $('toast').hidden = true; }, 7500);
}
function correction() {
  $('minutes-ago').value = '0'; $('correction-dialog').showModal();
}
function validate(value) {
  const timestamp = time => Number.isSafeInteger(time) && time >= 0 && time <= 253402300799999;
  if (!value || value.schemaVersion !== 2 || !Array.isArray(value.timers) || !Array.isArray(value.history) || !Array.isArray(value.delivered) || !value.settings) throw Error('Unsupported saved data. Original files are preserved.');
  if (value.history.length > 20000 || value.timers.length > 500) throw Error('Saved data exceeds the supported size.');
  for (const key of ['audio', 'reducedMotion', 'topmost']) if (typeof value.settings[key] !== 'boolean') throw Error('Invalid saved settings.');
  if (!Number.isFinite(value.settings.leadSeconds) || value.settings.leadSeconds < 0 || value.settings.leadSeconds > 86400) throw Error('Invalid alert lead.');
  value = clone(value);
  value.favorites ??= []; value.observations ??= [];
  value.settings.sightingAlerts ??= true; value.settings.sightingAudio ??= false; value.settings.socketPath ??= '';
  if (!Array.isArray(value.favorites) || value.favorites.some(id => !byId.has(id)) || new Set(value.favorites).size !== value.favorites.length) throw Error('Invalid favorite list.');
  if (typeof value.settings.sightingAlerts !== 'boolean' || typeof value.settings.sightingAudio !== 'boolean' || typeof value.settings.socketPath !== 'string' || value.settings.socketPath.length > 104) throw Error('Invalid client settings.');
  if (!Array.isArray(value.observations) || value.observations.length > 1000 || value.observations.some(item => !item || typeof item.id !== 'string' || !timestamp(item.at) || !Array.isArray(item.candidates) || item.candidates.length < 1 || item.candidates.some(id => !byId.has(id)) || typeof item.resolved !== 'boolean')) throw Error('Invalid client observation history.');
  const ids = new Set();
  const historyIds = new Set();
  for (const event of value.history) {
    if (!event || typeof event.id !== 'string' || historyIds.has(event.id) || !byId.has(event.bossId) || typeof event.name !== 'string' || typeof event.map !== 'string' || !timestamp(event.killAt) || typeof event.undone !== 'boolean' || !event.previousTimer || event.previousTimer.id !== event.bossId) throw Error('Invalid saved history.');
    if (event.previousTimer.killAt !== null && (!timestamp(event.previousTimer.killAt) || !event.previousTimer.rule || typeof event.previousTimer.eventId !== 'string')) throw Error('Invalid undo snapshot.');
    historyIds.add(event.id);
  }
  for (const timer of value.timers) {
    if (!byId.has(timer.id) || ids.has(timer.id) || !timestamp(timer.killAt) || typeof timer.eventId !== 'string' || !timer.rule) throw Error('Invalid saved timer identity.');
    const source = byId.get(timer.id);
    if (timer.name !== source.name || timer.map !== source.map) throw Error('Saved timer name or location does not match its identity.');
    ids.add(timer.id);
    if (!['interval', 'window', 'daily'].includes(timer.rule.kind)) throw Error('Invalid timer rule.');
    if (timer.rule.kind === 'interval' && (!Number.isFinite(timer.rule.nominal_seconds) || timer.rule.nominal_seconds <= 0 || timer.rule.nominal_seconds > 31536000)) throw Error('Invalid timer interval.');
    if (timer.rule.kind === 'window' && !(Number.isFinite(timer.rule.minimum_seconds) && Number.isFinite(timer.rule.maximum_seconds) && timer.rule.minimum_seconds > 0 && timer.rule.maximum_seconds >= timer.rule.minimum_seconds && timer.rule.maximum_seconds <= 31536000)) throw Error('Invalid respawn window.');
    const expected = timer.rule.kind === 'daily' ? null : timer.killAt + (timer.rule.kind === 'window' ? timer.rule.minimum_seconds : timer.rule.nominal_seconds) * 1000;
    if (timer.alertAt !== expected) throw Error('Saved deadline does not match its rule.');
    const event = value.history.find(event => event.id === timer.eventId);
    if (!event || event.undone || event.bossId !== timer.id || event.killAt !== timer.killAt) throw Error('Saved timer history is inconsistent.');
  }
  if (value.delivered.some(id => typeof id !== 'string')) throw Error('Invalid reminder history.');
  return clone(value);
}
function migrate(old) {
  if (!old || old.schemaVersion !== 1 || !Array.isArray(old.timers) || !Array.isArray(old.history)) throw Error('Unsupported older saved data.');
  const next = fresh(); next.legacyBackup = clone(old);
  for (const key of ['audio', 'leadSeconds', 'reducedMotion', 'topmost']) if (old.settings?.[key] !== undefined) next.settings[key] = old.settings[key];
  const snapshotRule = (id, seconds) => ({ kind: 'interval', raw: `${seconds / 60} min (saved)`, approximate: legacyById.get(id)?.respawn.approximate ?? false, nominal_seconds: seconds, minimum_seconds: null, maximum_seconds: null });
  for (const timer of old.timers) {
    if (timer.killAt === null) continue;
    if (!byId.has(timer.id)) { next.archived.push(clone(timer)); continue; }
    const record = byId.get(timer.id); next.timers.push(makeTimer(record, timer.killAt, timer.eventId, snapshotRule(timer.id, timer.intervalSeconds)));
  }
  for (const event of old.history) {
    if (!byId.has(event.bossId)) continue;
    const record = byId.get(event.bossId);
    const prior = event.previousEventId ? old.history.find(item => item.id === event.previousEventId) : null;
    next.history.push({ ...clone(event), name: record.name, map: record.map,
      previousTimer: event.previous === null ? emptyTimer(record) : makeTimer(record, event.previous, event.previousEventId, snapshotRule(record.id, prior?.intervalSeconds ?? event.intervalSeconds)) });
  }
  if (byId.has(old.selectedGroupId)) next.selectedGroupId = old.selectedGroupId;
  return validate(next);
}
function loaded(value, error = null, storageBlocked = false, fromBackup = false) {
  blocked = false; storageReady = !bridge; storageMessage = '';
  $('storage-warning').hidden = true;
  try {
    if (storageBlocked) throw Error(error || 'Saved files could not be read.');
    state = value === null ? fresh() : value.schemaVersion === 1 ? migrate(value) : validate(value);
    if (!byId.has(state.selectedGroupId)) state.selectedGroupId = records[0].id;
    if (state.archived?.length) warn(`${state.archived.length} earlier location records are preserved in the backup. Dungeon E/D records need a part selected; they were not assigned automatically.`);
    if (error) warn(error);
    send({ type: 'stateAccepted', payload: state, fromBackup });
  } catch (failure) { state = fresh(); storageFailure(failure.message); send({ type: 'stateRejected', reason: failure.message }); }
  ready = true; document.body.dataset.ready = 'true'; $('storage-indicator').textContent = blocked ? 'Storage error' : bridge ? 'Checking storage…' : value ? 'Saved locally' : 'No saved timers';
  $('connect-client').disabled = Boolean(bridge) && !storageReady;
  storagePanel();
  settings(); renderList(); renderHistory(); tick();
  if (!bridge && value?.schemaVersion === 1 && !blocked) save();
}
function chime() {
  const Context = window.AudioContext || window.webkitAudioContext; if (!Context) return;
  audio ??= new Context(); audio.resume();
  const oscillator = audio.createOscillator(), gain = audio.createGain(); oscillator.frequency.value = 660;
  gain.gain.setValueAtTime(.06, audio.currentTime); gain.gain.exponentialRampToValueAtTime(.001, audio.currentTime + .3);
  oscillator.connect(gain); gain.connect(audio.destination); oscillator.start(); oscillator.stop(audio.currentTime + .3);
}
function tick() {
  $('display-clock').textContent = clock(Date.now());
  document.querySelectorAll('[data-boss]').forEach(row => { const item = status(row.dataset.boss); row.querySelector('.time-value').textContent = item.value; row.querySelector('.time-value').className = `time-value ${item.css}`; row.querySelector('.time-caption').textContent = item.caption; });
  if ($('detail-countdown')) { const item = status(state.selectedGroupId); $('detail-countdown').textContent = item.detail; $('detail-countdown').className = `detail-countdown ${['untracked', 'daily', 'expired', 'window-open', 'window-passed'].includes(item.css) ? 'phrase' : ''} ${item.css}`; $('detail-caption').textContent = item.note; }
  if (bridge || !ready || blocked) return;
  const due = state.timers.filter(timer => timer.alertAt !== null && Date.now() >= timer.alertAt - state.settings.leadSeconds * 1000 && !state.delivered.includes(timer.eventId));
  if (due.length) { state.delivered.push(...due.map(timer => timer.eventId)); save(); if (state.settings.audio) chime(); toast(due.length > 1 ? `${due.length} respawn estimates need attention.` : `${due[0].name} · ${due[0].map}: estimate or window approaching.`); }
}
function exportState() {
  if (bridge) { send({ type: 'exportBackup', payload: blocked ? null : state }); return; }
  const url = URL.createObjectURL(new Blob([blocked && originalRaw !== null ? originalRaw : JSON.stringify(state, null, 2)], { type: 'application/json' }));
  const a = document.createElement('a'); a.href = url; a.download = 'MuTimer-backup.json'; a.click(); setTimeout(() => URL.revokeObjectURL(url), 1000);
}
document.querySelectorAll('[data-page]').forEach(button => button.onclick = () => { ui.page = button.dataset.page; ['timers', 'history', 'settings'].forEach(page => { $(`${page}-page`).hidden = page !== ui.page; }); document.querySelectorAll('[data-page]').forEach(item => item.classList.toggle('active', item === button)); $('breadcrumb-page').textContent = ui.page; $('focus-toggle').hidden = ui.page !== 'timers'; });
document.querySelectorAll('[data-filter]').forEach(button => button.onclick = () => { ui.category = button.dataset.filter; renderList(); $('boss-list').scrollTop = 0; });
const maps = [...new Set(records.map(record => record.map))].sort(collator.compare);
$('location-filter').innerHTML += maps.map(map => `<option value="${escaped(map)}">${escaped(map)}</option>`).join('');
$('location-filter').onchange = event => { ui.location = event.target.value; renderList(); $('boss-list').scrollTop = 0; };
$('boss-search').oninput = event => { ui.search = event.target.value.trim().toLowerCase(); renderList(); $('boss-list').scrollTop = 0; };
$('boss-list').onclick = event => { const star = event.target.closest('[data-favorite]'); if (star) { toggleFavorite(star.dataset.favorite); return; } const row = event.target.closest('[data-boss]'); if (!row) return; state.selectedGroupId = row.dataset.boss; document.querySelectorAll('[data-boss]').forEach(item => { item.classList.toggle('selected', item === row); item.setAttribute('aria-pressed', String(item === row)); }); renderInspector(); save(); };
$('boss-list').onkeydown = event => { if (!['ArrowDown', 'ArrowUp'].includes(event.key)) return; const rows = [...document.querySelectorAll('[data-boss]')], index = rows.indexOf(document.activeElement); if (index < 0) return; event.preventDefault(); const next = rows[Math.max(0, Math.min(rows.length - 1, index + (event.key === 'ArrowDown' ? 1 : -1)))]; next.focus(); next.click(); };
$('focus-toggle').onclick = () => { ui.compact = !ui.compact; $('app').classList.toggle('focus-mode', ui.compact); $('focus-toggle').setAttribute('aria-pressed', String(ui.compact)); $('focus-toggle').querySelector('span').textContent = ui.compact ? 'Full view' : 'Focus view'; send({ type: 'setCompact', enabled: ui.compact }); };
$('compact-record').onclick = () => recordKill(state.selectedGroupId, Date.now(), 'manualKill'); $('compact-correct').onclick = correction;
$('history-list').onclick = event => { const button = event.target.closest('[data-undo]'); if (button) undo(button.dataset.undo); };
$('toast-close').onclick = () => { $('toast').hidden = true; }; $('cancel-correction').onclick = () => $('correction-dialog').close();
$('correction-form').onsubmit = event => { event.preventDefault(); const minutes = Number($('minutes-ago').value); if (!Number.isFinite(minutes) || minutes < 0 || minutes > 10080) return; recordKill(state.selectedGroupId, Math.round(Date.now() - minutes * 60000), 'manualCorrection'); $('correction-dialog').close(); };
for (const [id, key] of [['sighting-toggle', 'sightingAlerts'], ['sighting-audio-toggle', 'sightingAudio'], ['audio-toggle', 'audio'], ['motion-toggle', 'reducedMotion'], ['topmost-toggle', 'topmost']]) $(id).onchange = event => { state.settings[key] = event.target.checked; settings(); save(); if (key === 'topmost') send({ type: 'setTopmost', enabled: event.target.checked }); };
$('lead-select').onchange = event => { state.settings.leadSeconds = Number(event.target.value); save(); }; $('preview-sound').onclick = chime; $('export-backup').onclick = exportState;
document.onkeydown = event => { if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'f') { event.preventDefault(); $('boss-search').focus(); } };

function toggleFavorite(id) {
  if (!ready || blocked || !storageReady) return;
  state.favorites = state.favorites.includes(id) ? state.favorites.filter(item => item !== id) : [...state.favorites, id];
  renderList(); save();
}
function renderReviews() {
  $('review-list').innerHTML = state.observations.filter(item => !item.resolved).reverse().map(item => `<div class="history-row review-row"><div><div class="history-item-title">${escaped(item.name)} · ${escaped(item.map)} · choose part</div><p class="setting-description">Death confirmed at ${timeWithDate(item.at)}. Dungeon coordinates are unverified; its timer has not changed.</p><div class="review-actions">${item.candidates.map(id => `<button class="button small" data-resolve="${escaped(item.id)}" data-candidate="${id}">${escaped(byId.get(id).map)}</button>`).join('')}<button class="button ghost small" data-dismiss="${escaped(item.id)}">Dismiss</button></div></div></div>`).join('');
}
function observedKill(id, fact) {
  if (!ready || blocked || state.history.some(item => item.source?.id === fact.id)) return;
  if (timerFor(id).killAt !== null && timerFor(id).killAt >= fact.at) { toast('Earlier client death preserved; the newer timer stays in place.'); return; }
  recordKill(id, fact.at, 'clientKill', fact);
}
const observer = new ClientObserver(records, {
  kill: observedKill,
  sighting: fact => {
    if (!ready || blocked || !state.settings.sightingAlerts || !fact.candidates.some(record => state.favorites.includes(record.id))) return false;
    const text = `${fact.name} · ${fact.map}${fact.candidates.length > 1 ? ' (part unknown)' : ''} · alive in client view`;
    toast(text); if (bridge) send({ type: 'sightingAlert', message: text, audio: state.settings.sightingAudio }); else if (state.settings.sightingAudio) chime();
    return true;
  },
  review: fact => {
    if (!ready || blocked) return;
    if (state.observations.length >= 1000) { toast('Observation history is full. Export a backup before recording more.'); return; }
    state.observations.push({ ...fact, resolved: false }); save(); renderHistory(); toast('Dungeon death confirmed. Choose its part in History.');
  }
});
function clientStatus(message) {
  const connected = message.status === 'connected', connecting = message.status === 'connecting';
  if (!connected) observer.reset(); else observer.armed = true;
  $('observer-title').textContent = connected ? 'Client observations active' : connecting ? 'Connecting client' : 'Manual timer mode';
  $('observer-message').textContent = $('connection-status').textContent = message.message;
  $('watcher').classList.toggle('paused', !connected);
  $('connect-client').disabled = connecting || connected || (Boolean(bridge) && !storageReady); $('disconnect-client').disabled = !connecting && !connected;
}
$('retry-storage').onclick = () => { if (bridge) send({type: 'retryStorage'}); else toast('Reload the page to retry browser storage.'); };
$('restore-storage-backup').onclick = () => { if (bridge) send({type: 'loadStorageBackup'}); else toast('Backup recovery is available in the Windows app.'); };
$('start-fresh-storage').onclick = () => { if (bridge) send({type: 'startFreshStorage', payload: fresh()}); else toast('File archival recovery is available in the Windows app.'); };
$('favorite-filter').onclick = () => { ui.favorites = !ui.favorites; $('favorite-filter').setAttribute('aria-pressed', String(ui.favorites)); $('favorite-filter').classList.toggle('active', ui.favorites); renderList(); };
$('refresh-clients').onclick = () => {
  if (!bridge) { toast('Game observation is available in the Windows desktop app.'); return; }
  $('refresh-clients').disabled = true; send({ type: 'refreshClients' });
};
function clientList(clients) {
  const selected = $('game-process').value;
  $('game-process').innerHTML = clients.length ? clients.map(item => `<option value="${Number(item.pid)}" ${item.supported ? '' : 'disabled'}>${escaped(item.label)}</option>`).join('') : '<option value="">No Main.exe found · start the game and refresh</option>';
  const supported = clients.filter(item => item.supported);
  if (supported.some(item => String(item.pid) === selected)) $('game-process').value = selected;
  else $('game-process').value = supported.length ? String(supported[0].pid) : '';
  $('refresh-clients').disabled = false;
}
$('connect-client').onclick = () => {
  if (!bridge) { toast('Game observation is available in the Windows desktop app.'); return; }
  const pid = Number($('game-process').value);
  if (!Number.isSafeInteger(pid) || pid <= 0) { toast('Start the game and refresh the client list first.'); return; }
  clientStatus({ status: 'connecting', message: 'Checking the installed client build…' }); send({ type: 'connectClient', pid });
};
$('disconnect-client').onclick = () => send({ type: 'disconnectClient' });
$('review-list').onclick = event => {
  const button = event.target.closest('[data-resolve], [data-dismiss]'); if (!button || blocked) return;
  const fact = state.observations.find(item => item.id === (button.dataset.resolve || button.dataset.dismiss)); if (!fact || fact.resolved) return;
  if (button.dataset.resolve && fact.candidates.includes(button.dataset.candidate)) observedKill(button.dataset.candidate, fact);
  fact.resolved = true; save(); renderHistory();
};

window.addEventListener('pagehide', save);
renderList(); settings();
if (bridge) {
  bridge.addEventListener('message', event => { const message = event.data;
    if (message.type === 'stateLoaded') loaded(message.payload, message.error, message.storageBlocked, message.fromBackup);
    else if (message.type === 'storageReady') {
      blocked = false; storageReady = true; storageMessage = ''; recoveryArchive = message.archive || recoveryArchive;
      $('storage-indicator').textContent = 'Saved on this PC'; $('connect-client').disabled = false; storagePanel();
      clientStatus({status: 'disconnected', message: 'Storage ready · select your running game to start watching'});
    }
    else if (message.type === 'storageRecovery') { recoveryArchive = message.archive; storagePanel(); }
    else if (message.type === 'stateSaved') $('storage-indicator').textContent = 'Saved on this PC';
    else if (message.type === 'storageError') storageFailure(message.message + (message.path ? ` · ${message.path}` : ''));
    else if (message.type === 'operationError') { $('refresh-clients').disabled = false; toast(message.message); }
    else if (message.type === 'alertError' && !blocked) warn(message.message);
    else if (message.type === 'alert') toast(message.message);
    else if (message.type === 'clientStatus') clientStatus(message);
    else if (message.type === 'clientList') clientList(message.clients);
    else if (message.type === 'clientSnapshot') observer.snapshot(message.payload);
    else if (message.type === 'clientEvents') observer.events(message.payload.events);
    else if (message.type === 'flushState') { save(); send({ type: 'flushComplete', requestId: message.requestId }); }
  }); send({ type: 'ready' });
} else {
  try { const raw = localStorage.getItem(KEY) ?? localStorage.getItem(OLD_KEY); originalRaw = raw; loaded(raw === null ? null : JSON.parse(raw)); }
  catch (error) { loaded(null, error.message, true); }
}
setInterval(tick, 1000);
