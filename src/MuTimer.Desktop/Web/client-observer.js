'use strict';
class SpawnSlots {
  static key(record){return record?.spawn_group||record?.id||null;}
  static label(record){return record?.display_name||record?.name||'';}
  static samePool(records){return records.length>0&&records.every(record=>this.key(record)===this.key(records[0]));}
  static pool(anchor,candidateIds,byId){
    const key=this.key(anchor), records=(candidateIds||[anchor.id]).map(id=>byId.get(id)).filter(record=>record&&this.key(record)===key);
    return (records.length?records:[anchor]).sort((a,b)=>(a.spawn_slot??1)-(b.spawn_slot??1)||a.id.localeCompare(b.id));
  }
  static elapsed(timer,at){
    if(!timer||timer.killAt===null||!timer.rule)return false;
    if(timer.rule.kind==='interval')return timer.killAt+timer.rule.nominal_seconds*1000<=at;
    if(timer.rule.kind==='window')return timer.killAt+timer.rule.maximum_seconds*1000<at;
    return false;
  }
  static choose(records,timerFor,at){
    const entries=records.map(record=>({record,timer:timerFor(record.id)}));
    return (entries.find(entry=>this.elapsed(entry.timer,at))||entries.find(entry=>entry.timer.killAt===null)||entries.sort((a,b)=>a.timer.killAt-b.timer.killAt)[0]).record;
  }
  static crossCaptureDuplicate(history,records,fact,server){
    if(!['native-state','public-announcement'].includes(fact.captureMethod))return false;
    const ids=new Set(records.map(record=>record.id));
    return history.some(event=>!event.undone&&event.type==='clientKill'&&ids.has(event.bossId)&&(event.server??null)===(server??null)&&
      ['native-state','public-announcement'].includes(event.source?.captureMethod)&&event.source.captureMethod!==fact.captureMethod&&Math.abs(event.killAt-fact.at)<=5000);
  }
  static choices(records){const seen=new Set();return records.filter(record=>{const key=this.key(record);if(seen.has(key))return false;seen.add(key);return true;});}
}
// Interprets decoded client facts. Disappearance and HP snapshots never imply death.
class ClientObserver {
  constructor(records, callbacks) { this.records = records; this.callbacks = callbacks; this.reset(); }
  reset() { this.session = crypto.randomUUID(); this.server=null;this.map = null; this.mapId = null; this.objects = new Map(); this.dead = new Set(); this.armed = false; this.resetDungeonPart(); }
  resetDungeonPart(){this.dungeonPart=null;this.dungeonPosition=null;}
  setServer(server){if(server!==this.server){this.objects.clear();this.dead.clear();this.resetDungeonPart();}this.server=server;}
  context(map, mapId) {
    const label = mapId === 1 ? 'Dungeon' : map === 'Land of Trial' ? 'Land of Trial 1' : map;
    if (label !== this.map || mapId !== this.mapId) { this.objects.clear(); this.dead.clear(); this.resetDungeonPart(); }
    this.map = label; this.mapId = mapId;
  }
  playerPosition(mapId, position) {
    if (mapId !== 1 || !Array.isArray(position) || position.length !== 2 || !position.every(value => Number.isInteger(value) && value >= 0 && value <= 255)) {
      if(mapId !== 1)this.resetDungeonPart();
      return this.dungeonPart;
    }
    if(this.mapId!==1)this.context('Dungeon',1);
    const [x,y]=position, before=this.dungeonPart;
    // Verified 2026-10-15 route: the first-part landing is (3,17), and the
    // second-part doorway is (243,128). Later coordinates overlap the area
    // before part 1, so retain route progression instead of using a Y split.
    if((x<=12&&y<=25)||(this.dungeonPart===null&&y<=133))this.dungeonPart='Dungeon 1';
    if(this.dungeonPart==='Dungeon 1'&&x>=235&&y>=134)this.dungeonPart='Dungeon 2';
    else if(this.dungeonPart==='Dungeon 2'&&x>=235&&y<=122)this.dungeonPart='Dungeon 1';
    this.dungeonPosition=[x,y];
    if(before!==this.dungeonPart)this.callbacks.dungeonPart?.(this.dungeonPart,{position:[x,y],previous:before});
    return this.dungeonPart;
  }
  candidates(name) {
    return this.records.filter(record => record.name === name && (record.map === this.map ||
      (this.map === 'Dungeon' && (this.dungeonPart ? record.map === this.dungeonPart : ['Dungeon 1', 'Dungeon 2'].includes(record.map)))));
  }
  snapshot(state) {
    if (state.scene !== 'world') { this.context(null, null); this.callbacks.snapshot?.(state); return; }
    this.context(state.map_name || null, state.map);
    // Publish diagnostics after applying the snapshot context so the UI sees
    // the current map and the dungeon part established by playerPosition().
    this.callbacks.snapshot?.(state);
    const present = new Set();
    for (const object of state.nearby || []) {
      if (object.kind !== 'monster' || !Number.isInteger(object.id)) continue;
      present.add(object.id);
      let tracked = this.objects.get(object.id);
      if (!tracked || tracked.name !== object.name || (tracked.dead && object.alive === true)) {
        tracked = { name: object.name, sighted: false, dead: false }; this.objects.set(object.id, tracked); this.dead.delete(object.id);
      }
      tracked.dead ||= object.alive === false;
      // A corpse present at startup is not a new observed death.
      if (object.alive === false) this.dead.add(object.id);
      const candidates = this.candidates(object.name);
      const inView = object.in_view === true || (object.in_view === undefined && object.pixel &&
        Number.isFinite(object.pixel.x) && Number.isFinite(object.pixel.y));
      if (this.armed && !tracked.sighted && !tracked.dead && object.alive === true && inView && candidates.length) {
        tracked.sighted = this.callbacks.sighting({ name: object.name, server:this.server,map: this.map, candidates, objectId: object.id });
      }
    }
    for (const id of this.objects.keys()) if (!present.has(id)) this.objects.delete(id);
  }
  events(events) {
    if (!this.armed) return;
    for (const event of events) {
      if (event.event === 'map') { this.context(event.map_name || null, event.map); continue; }
      if (event.event === 'disconnect') { this.context(null, null); continue; }
      if (event.event === 'scene') {
        // The native tracker emits "scene/reset" immediately after the
        // playerObservation which establishes a newly entered dungeon part.
        // Clear viewport identities here, but let the paired map event or the
        // following snapshot change world context. Resetting context now used
        // to erase the detected part on every dungeon entry.
        this.objects.clear(); this.dead.clear(); continue;
      }
      if (event.event === 'view_leave') { this.objects.delete(event.object?.id); continue; }
      if (event.event === 'view_enter') {
        const object = event.object;
        if (object?.kind === 'monster' && Number.isInteger(object.id)) {
          // A new viewport generation may reuse the same 15-bit object id.
          if (!this.objects.has(object.id) || this.objects.get(object.id).dead) {
            this.dead.delete(object.id); this.objects.set(object.id, { name: object.name, sighted: false, dead: false });
          }
        }
        continue;
      }
      if (event.event !== 'killed') continue;
      this.callbacks.deathDiagnostic?.(event, this.mapId);
      const victim = event.victim, at = Date.parse(event.time);
      if (!victim || victim.kind !== 'monster' || !Number.isInteger(victim.id) || !Number.isFinite(at) || at < 0 || at > Date.now() + 300000 || this.dead.has(victim.id)) continue;
      const candidates = this.candidates(victim.name);
      if (!candidates.length) continue;
      this.dead.add(victim.id);
      const tracked = this.objects.get(victim.id); if (tracked) tracked.dead = true;
      const factMap=this.map==='Dungeon'&&this.dungeonPart?this.dungeonPart:this.map;
      const fact = { id: `${this.session}:${event.seq}`, name: victim.name,server:this.server,map: factMap, mapId: this.mapId, at, objectId: victim.id,
        monsterType: victim.monster_type ?? null,
        position: Array.isArray(victim.position) && victim.position.length === 2 && victim.position.every(value => Number.isInteger(value) && value >= 0 && value <= 255) ? victim.position : null,
        dungeonPart: this.map==='Dungeon'?this.dungeonPart:null,
        candidates: candidates.map(record => record.id),
        captureMethod: event.capture_method ?? 'control-socket', timing: event.timing ?? 'client-event', pollMs: event.poll_ms ?? null };
      if (candidates.length === 1 || SpawnSlots.samePool(candidates)) this.callbacks.kill(candidates[0].id, fact);
      else this.callbacks.review(fact); // No guessed Dungeon region.
    }
  }
}
window.SpawnSlots = SpawnSlots;
window.ClientObserver = ClientObserver;
