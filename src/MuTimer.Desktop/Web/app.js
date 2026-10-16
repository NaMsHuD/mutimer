'use strict';
const $ = id => document.getElementById(id);
const catalogue = JSON.parse($('boss-catalogue').textContent);
const records = catalogue.records;
const byId = new Map(records.map(record => [record.id, record]));
const legacyById = new Map(catalogue.migration_records.map(record => [record.id, record]));
const eventCatalogue = JSON.parse($('event-catalogue').textContent), eventLogic = new EventLogic(eventCatalogue), xpTracker = new XpTracker();
const classCatalogue=JSON.parse($('class-formulas').textContent), buildAdvisor=new BuildAdvisor(classCatalogue), dpsTracker=new DpsTracker(), currentDpsTracker=new DpsTracker();
const classNames = ['Dark Wizard', 'Dark Knight', 'Fairy Elf', 'Magic Gladiator', 'Dark Lord', 'Summoner', 'Rage Fighter'];
const serverLabels={main:'Main',sub1:'Sub1',sub2:'Sub2',unassigned:'Unassigned'};
let connectedServer=null;
const validServer=value=>value===null||['main','sub1','sub2'].includes(value);
const scopeKey=value=>value??'unassigned';
function mapLabel(map,server=state?.settings?.timerServer??null){return `${map} (${serverLabels[scopeKey(server)]})`;}
let playerState = null, playerMap = null, playerMapName = null, playerObservedAt = 0;
const bridge = window.chrome?.webview;
const KEY = 'mu-timer.asgard.v2';
const OLD_KEY = 'mu-timer.asgard.v1';
const alertSoundTypes={mob:'Mob spawn alerts',event:'Event alerts',favorite:'Beep for favorites',sighting:'Favorite sighting notifications'};
const soundDefaults=()=>Object.fromEntries(Object.keys(alertSoundTypes).map((key,index)=>[key,{id:'',name:'',builtin:['chime','bell','beep','pulse'][index]}]));
const labels = { ancient: 'Ancient / Set', shard: 'Condor shard', 'high-value': 'High value' };
const collator = new Intl.Collator('en', { numeric: true });
const ui = { category: 'all', location: 'all', search: '', compact: false, page: 'timers', favorites: false };
let state = fresh(), ready = false, blocked = false, toastTimeout, audio, originalRaw = null;
let storageReady = !bridge, storageMessage = '', recoveryArchive = null;
let dungeonReadout = null, dungeonDeaths = [], dungeonSeen = new Map();
const escaped = value => String(value).replace(/[&<>"']/g, char => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[char]));
const clone = value => JSON.parse(JSON.stringify(value));
const emptyTimer = (record,server=state.settings.timerServer) => ({server, id: record.id, name: record.name, map: record.map, killAt: null, eventId: null, rule: null, alertAt: null });
function fresh() {
  return { schemaVersion: 2, selectedGroupId: 'bullfighter-conqueror--ruined-lorencia',
    settings: { audio: false, leadSeconds: 180, reducedMotion: false, topmost: false, sightingAlerts: true, sightingAudio: false, socketPath: "", eventAudio: false, bossAnnouncements: true, customSound: '', customSoundName: '', timerServer:null, accent:'#ae78f0', alertSounds:soundDefaults(), sightingNotificationAudio:false, xpOverlay:false, xpOverlayLocked:false, xpOverlayOpacity:0.9, overlayX:null, overlayY:null, dpsOverlay:false, dpsOverlayLocked:false, dpsOverlayOpacity:0.9, dpsOverlayX:null, dpsOverlayY:null, language:'en', alertsMuted:false, dpsHideEmpty:false },
    quests:{...QuestTracker.defaults(),catalogue:JSON.parse($('quest-catalogue').textContent).records,profiles:[{key:'manual',name:'Manual tracker',selected:0,progress:[]}]}, eventSettings: {enabled:eventCatalogue.events.map(event=>event.id),leadSeconds:180,overrides:{},delivered:[]}, eventNotices: [], lucky:{settings:window.LuckyRankingModel?.defaults()??{notifications:'auto',closingPercent:10,audio:false},cache:null,notices:[]}, companion:PremiumSettings.defaults(), buildSettings:BuildAdvisor.defaults(),
    favorites: [], observations: [], timers: [], history: [], delivered: [], archived: [], legacyBackup: null };
}
function timerFor(id,server=state.settings.timerServer) {return state.timers.find(timer=>timer.id===id&&(timer.server??null)===(server??null))??emptyTimer(byId.get(id),server);}
function ruleFor(id) { return timerFor(id).rule ?? byId.get(id).respawn; }
function duration(ms) {
  const total = Math.max(0, Math.ceil(ms / 1000)), hours = Math.floor(total / 3600);
  const minutes = Math.floor(total % 3600 / 60), seconds = total % 60;
  return `${hours ? `${hours}:` : ''}${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`;
}
function clock(time) { return time === null ? 'Not recorded' : new Intl.DateTimeFormat('en-GB', { timeZone: 'Europe/Riga', hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false }).format(time); }
function timeWithDate(time) { return new Intl.DateTimeFormat(state.settings.language==='ru'?'ru-RU':'en-GB', { timeZone: 'Europe/Riga', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false }).format(time); }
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
  $('boss-list').innerHTML = shown.length ? [...groups].map(([map, bosses]) => `<section class="location-group" data-location="${escaped(map)}"><header class="location-heading"><h2>${escaped(mapLabel(map))}</h2><span>${bosses.length} ${bosses.length === 1 ? 'boss' : 'bosses'}</span></header><div class="location-rows">${bosses.map(record => {
    const item = status(record.id);
    return `<div class="boss-entry"><button class="boss-row${record.respawn.approximate ? ' approximate' : ''}${record.id === state.selectedGroupId ? ' selected' : ''}" data-boss="${record.id}" aria-pressed="${record.id === state.selectedGroupId}" aria-label="${escaped(record.name)}, ${escaped(map)}, ${escaped(item.value)}"><span class="boss-initial" aria-hidden="true">${initials(record.name)}</span><span class="boss-info"><span class="boss-name">${escaped(record.name)}</span><span class="boss-meta"><span>${labels[record.category]}</span><span class="separator">·</span><span class="type-label">${escaped(intervalLabel(record.respawn))}</span>${record.spawn_count ? '<span class="separator">·</span><span>1 in this part</span>' : ''}${record.uncertain ? '<span class="uncertain-badge">Uncertain</span>' : ''}</span></span><span class="boss-time"><span class="time-value ${item.css}">${escaped(item.value)}</span><span class="time-caption">${escaped(item.caption)}</span></span><span class="row-chevron" aria-hidden="true"></span></button><button class="favorite-star${state.favorites.includes(record.id) ? ' active' : ''}" data-favorite="${record.id}" aria-pressed="${state.favorites.includes(record.id)}" aria-label="${state.favorites.includes(record.id) ? 'Unfavorite' : 'Favorite'} ${escaped(record.name)}, ${escaped(map)}">${state.favorites.includes(record.id) ? '★' : '☆'}</button></div>`;
  }).join('')}</div></section>`).join('') : '<div class="empty-list">No matching bosses or locations.</div>';
  $('list-summary').textContent = `${groups.size} ${groups.size === 1 ? 'location' : 'locations'} · ${shown.length} entries · ${state.timers.filter(timer => timer.killAt !== null&&(timer.server??null)===state.settings.timerServer).length} tracked`;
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
  $('inspector').innerHTML = `<div class="inspector-main"><div class="inspector-eyebrow"><span>SELECTED LOCATION</span><span class="demo-chip">${event?.type === 'clientKill' ? 'CLIENT DEATH' : 'MANUAL'}</span></div><h2>${escaped(record.name)}</h2><p class="inspector-map">${escaped(mapLabel(record.map))}${record.spawn_count ? ' · 1 monster in this part' : ''}</p><div class="detail-status">${rule.kind === 'window' ? 'Respawn window' : rule.kind === 'daily' ? 'Daily schedule' : 'Respawn estimate'}</div><div class="detail-countdown ${['untracked', 'daily', 'expired', 'window-open', 'window-passed'].includes(item.css) ? 'phrase' : ''} ${item.css}" id="detail-countdown">${escaped(item.detail)}</div><p class="detail-caption" id="detail-caption">${escaped(item.note)}</p></div><div class="inspector-facts"><hr class="detail-divider"><div class="detail-facts"><div><div class="detail-fact-label">LISTED INTERVAL</div><div class="detail-fact-value">${escaped(intervalLabel(rule))}</div></div><div><div class="detail-fact-label">LAST KILL</div><div class="detail-fact-value">${clock(timer.killAt)}</div></div></div>${record.uncertain ? `<div class="notice"><p class="notice-text">${escaped(record.uncertainty_note)}. No percentage is inferred.</p></div>` : ''}</div><div class="inspector-actions"><button class="button primary" id="record-kill" ${ready ? '' : 'disabled'}>Record kill now</button><button class="button ghost" id="correct-time" ${ready ? '' : 'disabled'}>Correct kill time</button>${event ? '<button class="button ghost small" id="inspector-undo">Undo last record</button>' : ''}</div><p class="inspector-disclaimer">Latest observed kill · spawn estimate.</p>`;
  $('record-kill').onclick = () => recordKill(record.id, Date.now(), 'manualKill');
  $('correct-time').onclick = correction;
  if ($('inspector-undo')) $('inspector-undo').onclick = () => undo(event.id);
}
function renderHistory() {
  renderReviews();
  $('history-list').innerHTML = state.history.length ? [...state.history].reverse().map(event => `<div class="history-row${event.undone ? ' undone' : ''}"><div><div class="history-item-title">${escaped(event.name)} · ${escaped(mapLabel(event.map,event.server??null))}</div><div class="history-item-meta">${timeWithDate(event.killAt)} · ${event.type === 'clientKill' ? event.source?.captureMethod === 'native-state' ? 'Observed death state · local observation time' : event.source?.captureMethod === 'public-announcement' ? 'Public death announcement · local observation time' : 'Client-confirmed death · client UTC time' : event.type === 'manualCorrection' ? 'Correction' : 'Manual kill'}</div></div>${event.undone ? '<span class="history-state">Undone</span>' : timerFor(event.bossId,event.server??null).eventId === event.id ? `<button class="button small" data-undo="${event.id}">Undo</button>` : '<span class="history-state">Earlier record</span>'}</div>`).join('') : '<div class="empty-list">No kills recorded yet.</div>';
}
function renderServerLabel(){const text=connectedServer?`${connectedServer.realm} · ${connectedServer.label}`:'Not connected';$('app-server').textContent=text;$('app-server').title=text;}
function settings() {
  document.documentElement.style.setProperty('--accent',state.settings.accent);$('accent-color').value=state.settings.accent;
  renderServerLabel();
  window.MuI18n?.setLanguage(state.settings.language);
  $('timer-server').value=scopeKey(state.settings.timerServer);
  $('connected-server').textContent=connectedServer?`Connected: ${connectedServer.realm} · ${connectedServer.label}`:'Connected server unavailable';
  $('language-select').value=state.settings.language; $('mute-alerts').textContent=state.settings.alertsMuted?'Unmute alerts':'Mute alerts'; $('mute-alerts').setAttribute('aria-pressed',String(state.settings.alertsMuted)); $('dps-hide-empty').checked=state.settings.dpsHideEmpty;
  $('sighting-toggle').checked = state.settings.sightingAlerts; $('sighting-audio-toggle').checked = state.settings.sightingAudio;
  $('audio-toggle').checked = state.settings.audio; $('preview-sound').disabled = false;
  $('event-audio-toggle').checked = state.settings.eventAudio; $('boss-notice-toggle').checked = state.settings.bossAnnouncements;
  $('custom-sound-name').textContent = state.settings.alertSounds.mob.id ? `${state.settings.alertSounds.mob.name} · mob reminders` : 'Built-in chime · mob reminders';
  $('sighting-notification-audio').checked=state.settings.sightingNotificationAudio;
  for(const kind of Object.keys(alertSoundTypes)){const sound=state.settings.alertSounds[kind];$(`sound-${kind}-name`).textContent=sound.id?sound.name:'Built-in';$(`sound-${kind}-builtin`).value=sound.builtin;}
  $('event-lead').value = String(state.eventSettings.leadSeconds);
  $('xp-overlay-toggle').textContent=state.settings.xpOverlay?'Hide overlay':'Show overlay'; $('xp-overlay-toggle').setAttribute('aria-pressed',String(state.settings.xpOverlay));
  $('dps-overlay-toggle').textContent=state.settings.dpsOverlay?'Hide overlay':'Show overlay'; $('dps-overlay-toggle').setAttribute('aria-pressed',String(state.settings.dpsOverlay));
  $('dps-overlay-lock').checked=state.settings.dpsOverlayLocked; $('dps-overlay-opacity').value=String(state.settings.dpsOverlayOpacity);
  $('xp-overlay-lock').checked=state.settings.xpOverlayLocked; $('xp-overlay-opacity').value=String(state.settings.xpOverlayOpacity);
  $('motion-toggle').checked = state.settings.reducedMotion; $('topmost-toggle').checked = state.settings.topmost;
  $('lead-select').value = String(state.settings.leadSeconds); document.body.classList.toggle('reduce-motion', state.settings.reducedMotion);window.MuEffects?.refresh();window.MuPremium?.load();
}
function send(message) {
  if(message.type==='overlayMetrics')message={...message,payload:Object.fromEntries(Object.entries(message.payload).map(([key,value])=>[key,key==='character'?value:window.MuI18n?.translate(value)||value]))};
  if(message.type==='notification'||message.type==='sightingAlert')message={...message,...(message.title?{title:window.MuI18n?.translate(message.title)||message.title}:{}),message:window.MuI18n?.translate(message.message)||message.message};
  if (bridge) bridge.postMessage(message);
}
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
function makeTimer(record, killAt, eventId, rule,server=state.settings.timerServer) {
  return { server, id: record.id, name: record.name, map: record.map, killAt, eventId, rule,
    alertAt: rule.kind === 'daily' ? null : killAt + (rule.kind === 'window' ? rule.minimum_seconds : rule.nominal_seconds) * 1000 };
}
function recordKill(id, killAt, type, source = null) {
  if (!ready || blocked || !storageReady) { toast(storageMessage || 'Storage is still initializing.'); return; }
  if (state.history.length >= 20000) { toast('History is full. Export a backup before recording more kills.'); return; }
  const record = byId.get(id), eventId = crypto.randomUUID();
  const server=type==='clientKill'?(source?.server??null):state.settings.timerServer;
  const previousTimer = clone(timerFor(id,server));
  const timer = makeTimer(record, killAt, eventId, clone(record.respawn),server);
  state.history.push({ id: eventId, server,bossId: id, name: record.name, map: record.map, at: Date.now(), killAt, type, source, undone: false, previousTimer });
  state.timers = state.timers.filter(timer => timer.id !== id||(timer.server??null)!==server); state.timers.push(timer);
  renderList(); renderHistory(); save(); toast(`${type === 'clientKill' ? 'Death observed' : 'Kill recorded'} · ${mapLabel(record.map,server)}`, eventId);
}
function undo(eventId) {
  if (blocked || !storageReady) return;
  const event = state.history.find(event => event.id === eventId);
  if (!event || event.undone || timerFor(event.bossId,event.server??null).eventId !== eventId) return;
  event.undone = true;
  state.timers = state.timers.filter(timer => timer.id !== event.bossId||(timer.server??null)!==(event.server??null));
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
  value.settings.timerServer ??= null;
  if(!validServer(value.settings.timerServer))throw Error('Invalid timer server.');
  for(const entry of [...value.timers,...value.history,...value.observations]){entry.server??=null;if(!validServer(entry.server))throw Error('Invalid saved server.');}
  value.settings.sightingAlerts ??= true; value.settings.sightingAudio ??= false; value.settings.socketPath ??= '';
  value.settings.eventAudio ??= false; value.settings.bossAnnouncements ??= true; value.settings.customSound ??= ''; value.settings.customSoundName ??= '';
  value.settings.alertSounds ??= Object.fromEntries(Object.entries(soundDefaults()).map(([key,item])=>[key,{...item,id:value.settings.customSound,name:value.settings.customSoundName}]));
  value.settings.sightingNotificationAudio ??= false;
  if(typeof value.settings.sightingNotificationAudio!=='boolean'||!value.settings.alertSounds||Array.isArray(value.settings.alertSounds)||Object.keys(value.settings.alertSounds).some(key=>!Object.hasOwn(alertSoundTypes,key)))throw Error('Invalid alert sounds.');
  for(const kind of Object.keys(alertSoundTypes)){const sound=value.settings.alertSounds[kind];if(!sound||typeof sound.id!=='string'||(sound.id!==''&&!/^[a-f0-9]{64}\.(?:wav|mp3)$/.test(sound.id))||typeof sound.name!=='string'||sound.name.length>255||!['chime','bell','beep','pulse'].includes(sound.builtin))throw Error('Invalid alert sound.');}
  value.settings.xpOverlay ??= false; value.settings.xpOverlayLocked ??= false; value.settings.xpOverlayOpacity ??= 0.9; value.settings.overlayX ??= null; value.settings.overlayY ??= null;
  value.settings.dpsOverlay ??= false; value.settings.dpsOverlayLocked ??= false; value.settings.dpsOverlayOpacity ??= 0.9; value.settings.dpsOverlayX ??= null; value.settings.dpsOverlayY ??= null;
  if(typeof value.settings.dpsOverlay!=='boolean'||typeof value.settings.dpsOverlayLocked!=='boolean'||!Number.isFinite(value.settings.dpsOverlayOpacity)||value.settings.dpsOverlayOpacity<0.5||value.settings.dpsOverlayOpacity>1||['dpsOverlayX','dpsOverlayY'].some(key=>value.settings[key]!==null&&(!Number.isFinite(value.settings[key])||Math.abs(value.settings[key])>100000)))throw Error('Invalid DPS overlay settings.');
  if(typeof value.settings.xpOverlay!=='boolean'||typeof value.settings.xpOverlayLocked!=='boolean'||!Number.isFinite(value.settings.xpOverlayOpacity)||value.settings.xpOverlayOpacity<0.5||value.settings.xpOverlayOpacity>1||['overlayX','overlayY'].some(key=>value.settings[key]!==null&&(!Number.isFinite(value.settings[key])||Math.abs(value.settings[key])>100000)))throw Error('Invalid XP overlay settings.');
  value.settings.accent??='#ae78f0';if(typeof value.settings.accent!=='string'||!/^#[a-fA-F0-9]{6}$/.test(value.settings.accent))throw Error('Invalid accent color.');
  value.settings.language ??= 'en'; value.settings.alertsMuted ??= false; value.settings.dpsHideEmpty ??= false;
  if(!['en','ru'].includes(value.settings.language)||typeof value.settings.alertsMuted!=='boolean'||typeof value.settings.dpsHideEmpty!=='boolean')throw Error('Invalid display preferences.');
  value.eventSettings ??= fresh().eventSettings; value.eventNotices ??= [];
  value.quests??=fresh().quests;QuestTracker.validate(value.quests);
  value.lucky??=fresh().lucky;window.LuckyRankingModel?.validate(value.lucky.settings);
  if(value.lucky.cache!==null){window.LuckyRankingModel?.rows(value.lucky.cache.rows);if(!Number.isFinite(value.lucky.cache.at)||value.lucky.cache.at<=0)throw Error('Invalid saved leaderboard time.');}
  if(!Array.isArray(value.lucky.notices)||value.lucky.notices.length>50||value.lucky.notices.some(n=>!n||typeof n.message!=='string'||n.message.length>500||!Number.isFinite(n.at)))throw Error('Invalid saved leaderboard notifications.');
  value.buildSettings ??= BuildAdvisor.defaults();BuildAdvisor.validate(value.buildSettings);
  delete value.helperSettings;
  value.companion=PremiumSettings.migrate(value.companion,value);
  const eventIds = eventCatalogue.events.map(event=>event.id), validTimes = times => Array.isArray(times) && times.length > 0 && times.length <= 48 && times.every(time=>typeof time==='string'&&/^(?:[01]\d|2[0-3]):[0-5]\d$/.test(time)) && new Set(times).size===times.length;
  if (typeof value.settings.eventAudio !== 'boolean' || typeof value.settings.bossAnnouncements !== 'boolean' || typeof value.settings.customSound !== 'string' || (value.settings.customSound!==''&&!/^[a-f0-9]{64}\.(?:wav|mp3)$/.test(value.settings.customSound)) || typeof value.settings.customSoundName!=='string' || value.settings.customSoundName.length>255) throw Error('Invalid notification settings.');
  if (!value.eventSettings || !Array.isArray(value.eventSettings.enabled) || value.eventSettings.enabled.some(id=>!eventIds.includes(id)) || new Set(value.eventSettings.enabled).size!==value.eventSettings.enabled.length || ![60,180,300].includes(value.eventSettings.leadSeconds) || !value.eventSettings.overrides || typeof value.eventSettings.overrides!=='object' || Array.isArray(value.eventSettings.overrides) || Object.entries(value.eventSettings.overrides).some(([id,times])=>!eventIds.includes(id)||!validTimes(times)) || !Array.isArray(value.eventSettings.delivered) || value.eventSettings.delivered.length>10000 || value.eventSettings.delivered.some(key=>typeof key!=='string')) throw Error('Invalid event schedule settings.');
  if (!Array.isArray(value.eventNotices) || value.eventNotices.length>300 || value.eventNotices.some(item=>!item||typeof item.id!=='string'||!eventCatalogue.events.some(event=>event.name===item.name)||!timestamp(item.at)||(item.map!==null&&typeof item.map!=='string')||!['notice','upcoming','active','open','ended'].includes(item.phase))) throw Error('Invalid event observation history.');
  if (!Array.isArray(value.favorites) || value.favorites.some(id => !byId.has(id)) || new Set(value.favorites).size !== value.favorites.length) throw Error('Invalid favorite list.');
  if (typeof value.settings.sightingAlerts !== 'boolean' || typeof value.settings.sightingAudio !== 'boolean' || typeof value.settings.socketPath !== 'string' || value.settings.socketPath.length > 104) throw Error('Invalid client settings.');
  if (!Array.isArray(value.observations) || value.observations.length > 1000 || value.observations.some(item => !item || typeof item.id !== 'string' || !timestamp(item.at) || !Array.isArray(item.candidates) || item.candidates.length < 1 || item.candidates.some(id => !byId.has(id)) || typeof item.resolved !== 'boolean')) throw Error('Invalid client observation history.');
  const ids = new Set();
  const historyIds = new Set();
  for (const event of value.history) {
    if (!event || typeof event.id !== 'string' || historyIds.has(event.id) || !byId.has(event.bossId) || typeof event.name !== 'string' || typeof event.map !== 'string' || !timestamp(event.killAt) || typeof event.undone !== 'boolean' || !event.previousTimer || event.previousTimer.id !== event.bossId||(event.previousTimer.server??null)!==event.server) throw Error('Invalid saved history.');
    if (event.previousTimer.killAt !== null && (!timestamp(event.previousTimer.killAt) || !event.previousTimer.rule || typeof event.previousTimer.eventId !== 'string')) throw Error('Invalid undo snapshot.');
    historyIds.add(event.id);
  }
  for (const timer of value.timers) {
    if (!byId.has(timer.id) || ids.has(`${timer.id}:${scopeKey(timer.server)}`) || !timestamp(timer.killAt) || typeof timer.eventId !== 'string' || !timer.rule) throw Error('Invalid saved timer identity.');
    const source = byId.get(timer.id);
    if (timer.name !== source.name || timer.map !== source.map) throw Error('Saved timer name or location does not match its identity.');
    ids.add(`${timer.id}:${scopeKey(timer.server)}`);
    if (!['interval', 'window', 'daily'].includes(timer.rule.kind)) throw Error('Invalid timer rule.');
    if (timer.rule.kind === 'interval' && (!Number.isFinite(timer.rule.nominal_seconds) || timer.rule.nominal_seconds <= 0 || timer.rule.nominal_seconds > 31536000)) throw Error('Invalid timer interval.');
    if (timer.rule.kind === 'window' && !(Number.isFinite(timer.rule.minimum_seconds) && Number.isFinite(timer.rule.maximum_seconds) && timer.rule.minimum_seconds > 0 && timer.rule.maximum_seconds >= timer.rule.minimum_seconds && timer.rule.maximum_seconds <= 31536000)) throw Error('Invalid respawn window.');
    const expected = timer.rule.kind === 'daily' ? null : timer.killAt + (timer.rule.kind === 'window' ? timer.rule.minimum_seconds : timer.rule.nominal_seconds) * 1000;
    if (timer.alertAt !== expected) throw Error('Saved deadline does not match its rule.');
    const event = value.history.find(event => event.id === timer.eventId);
    if (!event || event.undone || event.bossId !== timer.id || event.server!==timer.server || event.killAt !== timer.killAt) throw Error('Saved timer history is inconsistent.');
  }
  if (value.delivered.some(id => typeof id !== 'string')) throw Error('Invalid reminder history.');
  return clone(value);
}
function migrate(old) {
  if (!old || old.schemaVersion !== 1 || !Array.isArray(old.timers) || !Array.isArray(old.history)) throw Error('Unsupported older saved data.');
  const next = fresh(); next.legacyBackup = clone(old);
  for (const key of ['audio', 'leadSeconds', 'reducedMotion', 'topmost']) if (old.settings?.[key] !== undefined) next.settings[key] = old.settings[key];
  next.companion.notifications.bossWarnings=[next.settings.leadSeconds];
  const snapshotRule = (id, seconds) => ({ kind: 'interval', raw: `${seconds / 60} min (saved)`, approximate: legacyById.get(id)?.respawn.approximate ?? false, nominal_seconds: seconds, minimum_seconds: null, maximum_seconds: null });
  for (const timer of old.timers) {
    if (timer.killAt === null) continue;
    if (!byId.has(timer.id)) { next.archived.push(clone(timer)); continue; }
    const record = byId.get(timer.id); next.timers.push(makeTimer(record, timer.killAt, timer.eventId, snapshotRule(timer.id, timer.intervalSeconds),null));
  }
  for (const event of old.history) {
    if (!byId.has(event.bossId)) continue;
    const record = byId.get(event.bossId);
    const prior = event.previousEventId ? old.history.find(item => item.id === event.previousEventId) : null;
    next.history.push({ ...clone(event), name: record.name, map: record.map,
      previousTimer: event.previous === null ? emptyTimer(record,null) : makeTimer(record, event.previous, event.previousEventId, snapshotRule(record.id, prior?.intervalSeconds ?? event.intervalSeconds),null) });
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
  settings(); renderList(); renderHistory(); renderEvents(); window.MuLucky?.load();window.MuQuests?.load();tick();
  if (!bridge && value?.schemaVersion === 1 && !blocked) save();
}
function chime(kind='mob',preview=false) {
  if(!preview&&state.settings.alertsMuted)return;
  const Context = window.AudioContext || window.webkitAudioContext; if (!Context) return;
  audio ??= new Context(); audio.resume();
  const oscillator = audio.createOscillator(), gain = audio.createGain(); oscillator.frequency.value = {chime:660,bell:880,beep:1200,pulse:440}[state.settings.alertSounds?.[kind]?.builtin||'chime'];
  gain.gain.setValueAtTime(.06, audio.currentTime); gain.gain.exponentialRampToValueAtTime(.001, audio.currentTime + .3);
  oscillator.connect(gain); gain.connect(audio.destination); oscillator.start(); oscillator.stop(audio.currentTime + .3);
}
function tick() {
  if (playerState && playerObservedAt && Date.now() - playerObservedAt > 5000) {playerState=null;playerMap=null;xpTracker.observe(null,Date.now());}
  window.MuLucky?.tick();window.MuQuests?.tick();
  $('display-clock').textContent = clock(Date.now());
  eventTicks(); renderXp();
  window.MuCombat?.render();
  window.MuEffects?.refresh();window.MuPremium?.refresh();
  document.querySelectorAll('[data-boss]').forEach(row => { const item = status(row.dataset.boss); row.querySelector('.time-value').textContent = item.value; row.querySelector('.time-value').className = `time-value ${item.css}`; row.querySelector('.time-caption').textContent = item.caption; });
  if ($('detail-countdown')) { const item = status(state.selectedGroupId); $('detail-countdown').textContent = item.detail; $('detail-countdown').className = `detail-countdown ${['untracked', 'daily', 'expired', 'window-open', 'window-passed'].includes(item.css) ? 'phrase' : ''} ${item.css}`; $('detail-caption').textContent = item.note; }
  if (bridge || !ready || blocked) return;
  for (const event of eventCatalogue.events.filter(event=>state.eventSettings.enabled.includes(event.id))) {
    for (const slot of eventLogic.slots(event,Date.now(),state.eventSettings)) if(slot.at-Date.now()>=-30000 && slot.at-Date.now()<=state.eventSettings.leadSeconds*1000 && !state.eventSettings.delivered.includes(slot.key)) {
      state.eventSettings.delivered.push(slot.key); state.eventSettings.delivered=state.eventSettings.delivered.slice(-10000); save(); toast(`${event.name} · ${event.marker.toLowerCase()} soon${slot.map?' · expected '+slot.map:''}`); if(state.settings.eventAudio)chime('event');
    }
  }
  const due = state.timers.filter(timer => timer.alertAt !== null && Date.now() >= timer.alertAt - state.settings.leadSeconds * 1000 && !state.delivered.includes(timer.eventId));
  if (due.length) { state.delivered.push(...due.map(timer => timer.eventId)); save(); if (state.settings.audio) chime(); toast(due.length > 1 ? `${due.length} respawn estimates need attention.` : `${due[0].name} · ${mapLabel(due[0].map,due[0].server??null)}: estimate or window approaching.`); }
}
function exportState() {
  if (bridge) { send({ type: 'exportBackup', payload: blocked ? null : state }); return; }
  const url = URL.createObjectURL(new Blob([blocked && originalRaw !== null ? originalRaw : JSON.stringify(state, null, 2)], { type: 'application/json' }));
  const a = document.createElement('a'); a.href = url; a.download = 'MuTimer-backup.json'; a.click(); setTimeout(() => URL.revokeObjectURL(url), 1000);
}
function activatePage(button){const activate=()=>{ ui.page = button.dataset.page; ['timers', 'events', 'xp', 'combat', 'build', 'history', 'settings','appearance','quests'].forEach(page => { $(`${page}-page`).hidden = page !== ui.page; }); document.querySelectorAll('[data-page]').forEach(item => {item.classList.toggle('active', item === button); if(item===button)item.setAttribute('aria-current','page');else item.removeAttribute('aria-current');}); $('content-scroll').scrollTop=0; $('focus-toggle').hidden = ui.page !== 'timers'; window.MuCombat?.load();window.MuEffects?.navigate(button); };if(window.MuPremium)MuPremium.navigate(button,activate);else activate();}
document.querySelectorAll('.nav [data-page]').forEach(button=>button.onclick=()=>activatePage(button));
document.querySelectorAll('[data-filter]').forEach(button => button.onclick = () => { ui.category = button.dataset.filter; renderList(); $('boss-list').scrollTop = 0; });
const maps = [...new Set(records.map(record => record.map))].sort(collator.compare);
$('location-filter').innerHTML += maps.map(map => `<option value="${escaped(map)}">${escaped(map)}</option>`).join('');
$('timer-server').onchange=e=>{state.settings.timerServer=e.target.value==='unassigned'?null:e.target.value;renderList();settings();save();};
function observeServer(server){if(JSON.stringify(server??null)===JSON.stringify(connectedServer))return;connectedServer=server&&typeof server.realm==='string'&&typeof server.label==='string'?server:null;const key=connectedServer?.key;observer.setServer(validServer(key)?key:null);if(['main','sub1','sub2'].includes(key)&&state.settings.timerServer!==key){state.settings.timerServer=key;renderList();save();}settings();}
$('location-filter').onchange = event => { ui.location = event.target.value; renderList(); $('boss-list').scrollTop = 0; };
$('boss-search').oninput = event => { ui.search = event.target.value.trim().toLowerCase(); renderList(); $('boss-list').scrollTop = 0; };
$('boss-list').onclick = event => { const star = event.target.closest('[data-favorite]'); if (star) { toggleFavorite(star.dataset.favorite); return; } const row = event.target.closest('[data-boss]'); if (!row) return; state.selectedGroupId = row.dataset.boss; document.querySelectorAll('[data-boss]').forEach(item => { item.classList.toggle('selected', item === row); item.setAttribute('aria-pressed', String(item === row)); }); renderInspector(); save(); };
$('boss-list').onkeydown = event => { if (!['ArrowDown', 'ArrowUp'].includes(event.key)) return; const rows = [...document.querySelectorAll('[data-boss]')], index = rows.indexOf(document.activeElement); if (index < 0) return; event.preventDefault(); const next = rows[Math.max(0, Math.min(rows.length - 1, index + (event.key === 'ArrowDown' ? 1 : -1)))]; next.focus(); next.click(); };
$('focus-toggle').onclick = () => { ui.compact = !ui.compact; $('app').classList.toggle('focus-mode', ui.compact); $('focus-toggle').setAttribute('aria-pressed', String(ui.compact)); $('focus-toggle').querySelector('span').textContent = ui.compact ? 'Full view' : 'Focus view'; send({ type: 'setCompact', enabled: ui.compact }); };
$('compact-record').onclick = () => recordKill(state.selectedGroupId, Date.now(), 'manualKill'); $('compact-correct').onclick = correction;
$('history-list').onclick = event => { const button = event.target.closest('[data-undo]'); if (button) undo(button.dataset.undo); };
$('toast-close').onclick = () => { $('toast').hidden = true; }; $('cancel-correction').onclick = () => $('correction-dialog').close();
$('correction-form').onsubmit = event => { event.preventDefault(); const minutes = Number($('minutes-ago').value); if (!Number.isFinite(minutes) || minutes < 0 || minutes > 10080) return; recordKill(state.selectedGroupId, Math.round(Date.now() - minutes * 60000), 'manualCorrection'); $('correction-dialog').close(); };
for (const [id, key] of [['event-audio-toggle','eventAudio'],['boss-notice-toggle','bossAnnouncements'],['sighting-toggle', 'sightingAlerts'], ['sighting-audio-toggle', 'sightingAudio'],['sighting-notification-audio','sightingNotificationAudio'], ['audio-toggle', 'audio'], ['motion-toggle', 'reducedMotion'], ['topmost-toggle', 'topmost']]) $(id).onchange = event => { state.settings[key] = event.target.checked; settings(); save(); if (key === 'topmost') send({ type: 'setTopmost', enabled: event.target.checked }); };
$('lead-select').onchange = event => { state.settings.leadSeconds = Number(event.target.value);state.companion.notifications.bossWarnings=[state.settings.leadSeconds];window.MuPremium?.load();save(); }; $('preview-sound').onclick = () => bridge?send({type:'previewSound',kind:'mob'}):chime('mob',true); $('export-backup').onclick = exportState;
$('choose-sound').onclick = () => bridge?send({type:'chooseSound',kind:'mob'}):toast('Custom WAV and MP3 selection is available in the Windows app.');
$('clear-sound').onclick = () => {state.settings.customSound='';state.settings.customSoundName='';state.settings.alertSounds.mob.id='';state.settings.alertSounds.mob.name='';settings();save();};
document.onkeydown = event => { if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'f') { event.preventDefault(); $('boss-search').focus(); } };

function toggleFavorite(id) {
  if (!ready || blocked || !storageReady) return;
  state.favorites = state.favorites.includes(id) ? state.favorites.filter(item => item !== id) : [...state.favorites, id];
  renderList(); save();
}
function renderReviews() {
  const pending = state.observations.filter(item => !item.resolved);
  $('review-count').hidden = $('pending-reviews').hidden = pending.length === 0;
  $('review-count').textContent = pending.length;
  $('pending-reviews').textContent = `${pending.length} Dungeon deaths recorded · choose part in History`;
  $('review-list').innerHTML = pending.reverse().map(item => `<div class="history-row review-row"><div><div class="history-item-title">${escaped(item.name)} · ${escaped(mapLabel(item.map,item.server??null))} · choose part</div><p class="setting-description">Death confirmed at ${timeWithDate(item.at)}. Its timer starts after you select the part.</p><p class="setting-description">${escaped(observedPosition(item.position))}${Number.isInteger(item.mapId) ? ` · Map ID ${item.mapId}` : ''}. The Dungeon part was not established for this observation.</p><div class="review-actions">${item.candidates.map(id => `<button class="button small" data-resolve="${escaped(item.id)}" data-candidate="${id}">${escaped(mapLabel(byId.get(id).map,item.server??null))}</button>`).join('')}<button class="button ghost small" data-dismiss="${escaped(item.id)}">Dismiss</button></div></div></div>`).join('');
}
function observedPosition(position) {
  return Array.isArray(position) && position.length === 2 && position.every(value => Number.isInteger(value) && value >= 0 && value <= 255)
    ? `Observed monster coordinates: X ${position[0]}, Y ${position[1]}` : 'Monster coordinates unavailable';
}
function dungeonDiagnostics(snapshot) {
  const active = snapshot.scene === 'world' && snapshot.map === 1;
  $('dungeon-diagnostics').hidden = !active;
  if (!active) { $('dungeon-diagnostics').textContent = ''; $('dungeon-observations').hidden = dungeonReadout === null; return; }
  dungeonReadout = { server:observer.server,mapId:1, map:'Dungeon',part:observer.dungeonPart,playerPosition:observer.dungeonPosition, observedAt:new Date().toISOString(), monsters:(snapshot.nearby || []).filter(monster=>monster.kind==='monster').map(diagnosticMonster) };
  for(const monster of dungeonReadout.monsters) dungeonSeen.set(monster.id,{...monster,observedAt:dungeonReadout.observedAt});
  while(dungeonSeen.size>400) dungeonSeen.delete(dungeonSeen.keys().next().value);
  $('dungeon-observations').hidden = false;
  $('dungeon-monsters').textContent = dungeonReadout.monsters.map(monster => `${monster.name} · type ${monster.type} · object ${monster.id} · ${monster.alive ? 'alive' : 'dead'} · ${observedPosition(monster.position)} · death counter ${monster.deathCounter ?? ''}`).join('\n') || 'No monsters in the current observation';
  const ancient = (snapshot.nearby || []).filter(monster => monster.kind === 'monster' && ['Ancient Lord (E)', 'Ancient Lord (D)'].includes(monster.name));
  const part=observer.dungeonPart||'part not established';
  $('dungeon-diagnostics').textContent = `Dungeon · Map ID 1 · ${part} · ${ancient.length ? ancient.map(monster => `${monster.name} · ${observedPosition(monster.position)}`).join(' · ') : 'No Ancient Lord in the current observation'}. ${observer.dungeonPart?'Dungeon deaths are assigned to the detected part.':'Dungeon deaths need a part selected in History.'}`;
}
function diagnosticMonster(monster) { return {name:monster.name,id:monster.id,type:monster.monster_type??null,alive:monster.alive,position:monster.position??null,deathCounter:monster.death_frames??null}; }
$('copy-dungeon-diagnostics').onclick = async () => {
  if (!dungeonReadout) return;
  const text = JSON.stringify({clientBuild:'9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6',...dungeonReadout,lastSeenMonsters:[...dungeonSeen.values()],observedDeaths:dungeonDeaths},null,2);
  try {if(bridge)send({type:'copyText',text});else await navigator.clipboard.writeText(text);toast('Dungeon diagnostics copied');} catch {toast('Could not copy summary');}
};
$('pending-reviews').onclick = () => document.querySelector('.nav-button[data-page="history"]').click();
function observedKill(id, fact) {
  if (!ready || blocked || state.history.some(item => item.source?.id === fact.id)) return;
  const current=timerFor(id,fact.server??null), previous=state.history.find(item=>item.id===current.eventId);
  if(previous?.type==='clientKill' && previous.source?.captureMethod!==fact.captureMethod && ['native-state','public-announcement'].includes(previous.source?.captureMethod) && ['native-state','public-announcement'].includes(fact.captureMethod) && Math.abs(previous.killAt-fact.at)<=5000) return;
  if (current.killAt !== null && current.killAt >= fact.at) { toast('Earlier client death preserved; the newer timer stays in place.'); return; }
  recordKill(id, fact.at, 'clientKill', fact);
}
for(const kind of Object.keys(alertSoundTypes)){
  $(`sound-${kind}-choose`).onclick=()=>bridge?send({type:'chooseSound',kind}):toast('Custom WAV and MP3 selection is available in the Windows app.');
  $(`sound-${kind}-preview`).onclick=()=>bridge?send({type:'previewSound',kind}):chime(kind,true);
  $(`sound-${kind}-clear`).onclick=()=>{state.settings.alertSounds[kind].id='';state.settings.alertSounds[kind].name='';if(kind==='mob'){state.settings.customSound='';state.settings.customSoundName='';}settings();save();};
  $(`sound-${kind}-builtin`).onchange=e=>{state.settings.alertSounds[kind].builtin=e.target.value;state.settings.alertSounds[kind].id='';state.settings.alertSounds[kind].name='';settings();save();};
}
const observer = new ClientObserver(records, {
  snapshot: dungeonDiagnostics,
  deathDiagnostic: (event,mapId) => {if(mapId===1&&event.victim?.kind==='monster') {dungeonDeaths.push({at:event.time,...diagnosticMonster(event.victim)});dungeonDeaths=dungeonDeaths.slice(-50);}},
  kill: observedKill,
  dungeonPart: part => {if(dungeonReadout){dungeonReadout.part=part;dungeonReadout.playerPosition=observer.dungeonPosition;}},
  sighting: fact => {
    if (!ready || blocked || (!state.settings.sightingAlerts&&!state.settings.sightingAudio) || !fact.candidates.some(record => state.favorites.includes(record.id))) return false;
    const text = `${fact.name} · ${mapLabel(fact.map,fact.server??null)}${fact.candidates.length > 1 ? ' (part unknown)' : ''} · alive in client view`;
    if(state.settings.sightingAlerts)toast(text); if (bridge) send({ type: 'sightingAlert', message: text, notification:state.settings.sightingAlerts, beep:state.settings.sightingAudio, audio:state.settings.sightingAlerts&&state.settings.sightingNotificationAudio }); else if (state.settings.sightingAudio||state.settings.sightingNotificationAudio) chime(state.settings.sightingAudio?'favorite':'sighting');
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
  if (!connected) {connectedServer=null;renderServerLabel();observer.reset();dungeonReadout=null;dungeonDeaths=[];dungeonSeen.clear();dungeonDiagnostics({scene:'other'});playerState=null;playerMap=null;xpTracker.observe(null,Date.now());dpsTracker.pause();window.MuCombat?.disconnected();} else observer.armed = true;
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
  $('game-process').innerHTML = clients.length ? clients.map(item => `<option value="${Number(item.pid)}" ${item.supported && item.pid > 0 ? '' : 'disabled'}>${escaped(item.label)}</option>`).join('') : '<option value="">No Main.exe found · start the game and refresh</option>';
  const supported = clients.filter(item => item.supported && item.pid > 0);
  if (supported.some(item => String(item.pid) === selected)) $('game-process').value = selected;
  else $('game-process').value = supported.length ? String(supported[0].pid) : '';
  $('refresh-clients').disabled = false;
  const unsupported = clients.find(item => !item.supported && /^[0-9a-f]{64}$/i.test(item.hash || ''));
  const screen = $('client-update-screen');
  if (unsupported) {
    $('client-update-hash').textContent = `Detected Main.exe SHA-256: ${unsupported.hash}`;
    if (screen.dataset.dismissedHash !== unsupported.hash) screen.hidden = false;
  } else { screen.hidden = true; screen.dataset.dismissedHash = ''; }
}
$('client-update-retry').onclick = () => { $('client-update-retry').disabled = true; send({type:'refreshClients'}); setTimeout(() => { $('client-update-retry').disabled = false; }, 1500); };
$('client-update-manual').onclick = () => { const screen = $('client-update-screen'); screen.dataset.dismissedHash = $('client-update-hash').textContent.split(': ').at(-1); screen.hidden = true; };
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
  bridge.addEventListener('message', event => { const message = event.data;window.MuDeaths?.message(message);
    window.MuLucky?.message(message);window.MuQuests?.message(message);
    window.MuPremium?.message(message);
    if(['clientSnapshot','clientEvents','playerObservation','publicNotice'].includes(message.type)&&Object.hasOwn(message,'server'))observeServer(message.server);
    if (message.type === 'stateLoaded') loaded(message.payload, message.error, message.storageBlocked, message.fromBackup);
    else if (message.type === 'storageReady') {
      blocked = false; storageReady = true; storageMessage = ''; recoveryArchive = message.archive || recoveryArchive;
      $('storage-indicator').textContent = 'Saved on this PC'; $('connect-client').disabled = false; storagePanel();
      clientStatus({status: 'disconnected', message: 'Storage ready · select your running game to start watching'});
      send({type:'refreshClients'});
    }
    else if (message.type === 'storageRecovery') { recoveryArchive = message.archive; storagePanel(); }
    else if (message.type === 'stateSaved') $('storage-indicator').textContent = 'Saved on this PC';
    else if (message.type === 'storageError') storageFailure(message.message + (message.path ? ` · ${message.path}` : ''));
    else if (message.type === 'operationError') { $('refresh-clients').disabled = false; toast(message.message); }
    else if (message.type === 'soundSelected') {const kind=message.kind||'mob';if(!Object.hasOwn(alertSoundTypes,kind))return;state.settings.alertSounds[kind].id=message.id;state.settings.alertSounds[kind].name=message.name;if(kind==='mob'){state.settings.customSound=message.id;state.settings.customSoundName=message.name;}settings();save();}
    else if(message.type==='opponentDiagnosticsCopied')toast('Opponent data check copied');
    else if (message.type === 'soundError') toast(message.message);
    else if(message.type==='dpsOverlayChanged'){state.settings.dpsOverlay=Boolean(message.enabled);settings();window.MuCombat?.render();window.MuDeaths?.load();}
    else if (message.type === 'overlayHidden') {state.settings[message.kind==='dps'?'dpsOverlay':'xpOverlay']=false;settings();save();}
    else if (message.type === 'overlayMoved') {if(Number.isFinite(message.x)&&Number.isFinite(message.y)&&Math.abs(message.x)<=100000&&Math.abs(message.y)<=100000){state.settings[message.kind==='dps'?'dpsOverlayX':'overlayX']=message.x;state.settings[message.kind==='dps'?'dpsOverlayY':'overlayY']=message.y;save();}}
    else if (message.type === 'combatSnapshot') window.MuCombat?.snapshot(message);
    else if (message.type === 'targetDamage') {window.MuCombat?.damage(message);}
    else if (message.type === 'playerObservation') {observer.playerPosition(message.map,message.position);if(message.player||!message.world_active){playerState=message.player;playerMap=message.player?message.map:null;playerMapName=message.map_name||null;playerObservedAt=Date.now();xpTracker.observe(message.player,message.at);}eventTicks();renderXp();}
    else if (message.type === 'publicNotice') publicNotice(message);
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
if (bridge) setInterval(() => { if (storageReady && !$('refresh-clients').disabled) send({type:'refreshClients'}); }, 60000);

function renderEvents() {
  $('event-list').innerHTML=eventCatalogue.events.map(event=>`<article class="event-card" data-event="${event.id}"><div class="event-card-header"><h2>${escaped(event.name)}</h2><input type="checkbox" class="switch" data-event-enabled="${event.id}" aria-label="Notify for ${escaped(event.name)}" ${state.eventSettings.enabled.includes(event.id)?'checked':''}></div><strong class="event-countdown" data-event-countdown></strong><p data-event-when></p><strong class="entry-label" data-event-entry></strong><p data-event-entry-note></p><p data-event-location></p><p data-event-observed></p><details><summary>Schedule and rules</summary><p>${escaped(event.note)}</p>${event.locations?`<p>${event.locations.map(location=>`${escaped(location.map)} ${location.x},${location.y}`).join(' · ')}</p>`:''}<label class="setting-description">Times in Europe/Riga<input type="text" data-event-times="${event.id}" value="${escaped((state.eventSettings.overrides[event.id]||event.times).join(', '))}" aria-label="${escaped(event.name)} schedule times"></label><div class="review-actions"><button class="button small" data-save-schedule="${event.id}">Save times</button><button class="button ghost small" data-reset-schedule="${event.id}">Published times</button></div></details></article>`).join('');
  renderEventNotices(); eventTicks();
}
function eventTicks() {
  $('event-clock').textContent=clock(Date.now());
  $('event-character').innerHTML=playerState?playerLabel(playerState):'Connect the game to read your class and level';
  document.querySelectorAll('[data-event]').forEach(card=>{
    const event=eventCatalogue.events.find(event=>event.id===card.dataset.event), now=Date.now(), next=eventLogic.next(event,now,state.eventSettings);
    card.querySelector('[data-event-countdown]').textContent=next?duration(next.at-now):'Schedule unavailable';
    card.querySelector('[data-event-when]').textContent=next?`${event.marker} · ${timeWithDate(next.at)} · published estimate`:'Set your subserver times in the schedule.';
    const entry=eventLogic.entry(event.id,playerState,playerMap);
    card.querySelector('[data-event-entry]').textContent=entry?.label||''; card.querySelector('[data-event-entry-note]').textContent=entry?.note||'';
    card.querySelector('[data-event-location]').textContent=next?.map?`Expected map: ${next.map} · chest coordinates unknown`:event.id==='king-ring'?'Next location: wait for the server announcement':'';
    const last=[...state.eventNotices].reverse().find(item=>item.name===event.name);
    card.querySelector('[data-event-observed]').textContent=last?`Last observed: ${last.phase}${last.map?' · '+last.map:''} · ${timeWithDate(last.at)}${event.id==='king-ring'?' (not a next-map prediction)':''}`:'No matching client announcement observed yet.';
  });
}
function renderEventNotices() {
  $('event-observations').innerHTML=state.eventNotices.length?[...state.eventNotices].reverse().slice(0,30).map(item=>`<div class="history-row"><div><div class="history-item-title">${escaped(item.name)}${item.map?' · '+escaped(item.map):''}</div><div class="history-item-meta">${escaped(item.phase)} · ${timeWithDate(item.at)} · client announcement observed</div></div></div>`).join(''):'<div class="empty-list">No event announcements observed. The published schedule still provides reminders.</div>';
}
function publicNotice(message) {
  if(!ready||blocked||!Number.isSafeInteger(message.at)||message.at<0||message.at>Date.now()+300000)return;
  if(message.kind==='bossKill'&&state.settings.bossAnnouncements) {
    const map=message.map==='Land of Trial'?'Land of Trial 1':message.map;
    const candidates=records.filter(record=>record.name===message.name&&(record.map===map||(map==='Dungeon'&&['Dungeon 1','Dungeon 2'].includes(record.map))));
    if(!candidates.length)return;
    const fact={id:message.id,name:message.name,map,server:message.server?.key??null,at:message.at,objectId:null,position:null,candidates:candidates.map(record=>record.id),captureMethod:'public-announcement',timing:'local-observation',pollMs:100};
    if(candidates.length===1)observedKill(candidates[0].id,fact);else if(!state.observations.some(item=>item.id===fact.id)){if(state.observations.length>=1000){toast('Observation history is full. Export a backup before recording more.');return;}state.observations.push({...fact,resolved:false});save();renderHistory();}
    const text=`${message.name} · ${mapLabel(map,message.server?.key??null)} · public death announcement observed`;toast(text);send({type:'notification',kind:'mob',title:'Boss killed',message:text,audio:state.settings.audio});
  } else if(message.kind==='event') {
    const event=eventCatalogue.events.find(event=>event.name===message.name);if(!event||state.eventNotices.some(item=>item.id===message.id))return;
    state.eventNotices.push({id:message.id,name:message.name,map:message.map||null,phase:message.phase,at:message.at});state.eventNotices=state.eventNotices.slice(-300);save();renderEventNotices();eventTicks();
    if(state.eventSettings.enabled.includes(event.id)){const text=`${message.name} · ${message.phase}${message.map?' · '+message.map:''}`;toast(text);send({type:'notification',kind:'event',title:'Event observed',message:text,audio:state.settings.eventAudio});}
  }
}
function playerLabel(player) { return `${player.nickname?'<span data-no-i18n>'+escaped(player.nickname)+'</span> · ':''}${escaped(classNames[player.class_id]||'Unknown class')} · level ${player.level}`; }
function renderXp() {
  $('sidebar-character').innerHTML=playerState?playerLabel(playerState):'Asgard · Bless GS';
  const metrics=xpTracker.metrics(), number=value=>new Intl.NumberFormat('en-GB',{maximumFractionDigits:0}).format(value);
  $('xp-character').innerHTML=playerState?playerLabel(playerState):'Waiting for client observation';
  $('xp-status').textContent=metrics.message; $('xp-elapsed').textContent=duration(metrics.seconds*1000);
  $('xp-rate').textContent=metrics.rate===null?'Collecting…':number(metrics.rate);$('xp-projection').textContent=metrics.projection===null?'Collecting…':number(metrics.projection);
  $('xp-net').textContent=number(metrics.net);$('xp-gross').textContent=`${number(metrics.gained)} gained · ${number(metrics.lost)} counter loss`;
  $('xp-average').textContent=metrics.sessionRate===null?'Collecting…':number(metrics.sessionRate);
  $('xp-next').textContent=metrics.nextSeconds===null?'—':duration(metrics.nextSeconds*1000);
  $('xp-next-info').textContent=playerState?`${number(playerState.xp)} current XP · ${number(playerState.next_xp)} next-level counter · estimate at recent pace`:'Waiting for the next-level counter.';
  if(bridge&&state.settings.xpOverlay)send({type:'overlayMetrics',payload:{character:playerState?`${playerState.nickname?playerState.nickname+' · ':''}${window.MuI18n.translate(classNames[playerState.class_id]||'Unknown class')} · ${window.MuI18n.translate('level')} ${playerState.level}`:window.MuI18n.translate('Waiting for client observation'),rate:$('xp-rate').textContent,projection:$('xp-projection').textContent,average:$('xp-average').textContent,net:$('xp-net').textContent,gross:$('xp-gross').textContent,next:`Next level ${$('xp-next').textContent} · observed ${$('xp-elapsed').textContent}`,counter:playerState?`${number(playerState.xp)} XP / ${number(playerState.next_xp)} next level`:'Waiting for XP counters',status:metrics.message}});
}
$('reset-xp').onclick=()=>{xpTracker.reset();renderXp();};
$('xp-overlay-toggle').onclick=()=>{if(!bridge){toast('The floating overlay is available in the Windows app.');return;}state.settings.xpOverlay=!state.settings.xpOverlay;settings();save();renderXp();};
$('xp-overlay-lock').onchange=event=>{state.settings.xpOverlayLocked=event.target.checked;save();};
$('xp-overlay-opacity').onchange=event=>{state.settings.xpOverlayOpacity=Number(event.target.value);save();};
$('event-lead').onchange=event=>{state.eventSettings.leadSeconds=Number(event.target.value);save();};
$('event-list').onchange=event=>{const id=event.target.dataset.eventEnabled;if(!id||blocked)return;state.eventSettings.enabled=event.target.checked?[...new Set([...state.eventSettings.enabled,id])]:state.eventSettings.enabled.filter(item=>item!==id);save();};
$('event-list').onclick=event=>{
  const button=event.target.closest('[data-save-schedule],[data-reset-schedule]');if(!button||blocked)return;
  const id=button.dataset.saveSchedule||button.dataset.resetSchedule;
  if(button.dataset.resetSchedule)delete state.eventSettings.overrides[id];
  else {const times=button.closest('[data-event]').querySelector('[data-event-times]').value.split(',').map(value=>value.trim()).filter(Boolean);if(!times.length||times.length>48||times.some(time=>!/^(?:[01]\d|2[0-3]):[0-5]\d$/.test(time))||new Set(times).size!==times.length){toast('Enter unique times as HH:mm, separated by commas.');return;}state.eventSettings.overrides[id]=times.sort();}
  save();renderEvents();toast('Event schedule saved.');
};

for(const kind of ['xp','dps'])$(`${kind}-overlay-reset`).onclick=()=>{if(!bridge){toast('Overlays require the Windows app.');return;}state.settings[kind==='dps'?'dpsOverlayX':'overlayX']=null;state.settings[kind==='dps'?'dpsOverlayY':'overlayY']=null;save();send({type:'resetOverlayPosition',kind});};

$('accent-color').onchange=e=>{state.settings.accent=e.target.value;state.companion.appearance.primary=e.target.value;state.companion.appearance.preset='custom';settings();save();};$('reset-accent').onclick=()=>{state.settings.accent='#ae78f0';state.companion.appearance.primary='#ae78f0';settings();save();};
$('language-select').onchange=e=>{state.settings.language=e.target.value;settings();save();window.MuCombat?.load();renderXp();eventTicks();};
$('mute-alerts').onclick=()=>{state.settings.alertsMuted=!state.settings.alertsMuted;settings();save();};
document.addEventListener('keydown',e=>{if(e.defaultPrevented||e.target.closest('input,textarea,select,[contenteditable="true"]')||$('correction-dialog').open)return;const tabs=[...document.querySelectorAll('[data-page]')];if(e.altKey&&!e.ctrlKey&&!e.metaKey&&/^[1-7]$/.test(e.key)){e.preventDefault();tabs[Number(e.key)-1]?.click();}else if(e.key==='/'&&!e.altKey&&!e.ctrlKey&&!e.metaKey){e.preventDefault();tabs[0].click();$('boss-search').focus();}});
