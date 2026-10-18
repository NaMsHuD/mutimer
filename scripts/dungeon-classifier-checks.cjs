const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');

const context={window:{},crypto:{randomUUID:()=>`session-${Math.random()}`}};
vm.createContext(context);
vm.runInContext(fs.readFileSync(path.resolve(__dirname,'../src/MuTimer.Desktop/Web/client-observer.js'),'utf8'),context);
const ClientObserver=context.window.ClientObserver;
const SpawnSlots=context.window.SpawnSlots;
const records=[
 {id:'e-d1',name:'Ancient Lord (E)',display_name:'Ancient Lord (E) 1',map:'Dungeon 1',spawn_group:'e-d1',spawn_slot:1},
 {id:'e-d1-2',name:'Ancient Lord (E)',display_name:'Ancient Lord (E) 2',map:'Dungeon 1',spawn_group:'e-d1',spawn_slot:2},
 {id:'e-d2',name:'Ancient Lord (E)',display_name:'Ancient Lord (E) 1',map:'Dungeon 2',spawn_group:'e-d2',spawn_slot:1},
 {id:'e-d2-2',name:'Ancient Lord (E)',display_name:'Ancient Lord (E) 2',map:'Dungeon 2',spawn_group:'e-d2',spawn_slot:2},
 {id:'soldier',name:'Soldier',map:'Dungeon'}
];
const kills=[],reviews=[],parts=[];
const snapshots=[];
const observer=new ClientObserver(records,{kill:(id,fact)=>kills.push({id,fact}),review:fact=>reviews.push(fact),dungeonPart:(part,fact)=>parts.push({part,fact}),snapshot:()=>snapshots.push({map:observer.map,part:observer.dungeonPart}),sighting:()=>false});
observer.armed=true;
observer.context('Dungeon',1);

observer.events([{seq:1,event:'killed',time:'2026-10-15T20:18:00Z',victim:{id:1,kind:'monster',name:'Ancient Lord (E)',position:[227,120]}}]);
assert.equal(reviews.length,1,'unknown route keeps manual part selection');
assert.equal(kills.length,0);

observer.playerPosition(1,[3,17]);
assert.equal(observer.dungeonPart,'Dungeon 1');
// This is the real native ordering on a map/session change: playerObservation,
// then scene-reset + map events, then the snapshot. The scene-reset must not
// discard the part which the position has just established.
observer.events([{seq:2,event:'scene',scene:'reset'},{seq:3,event:'map',map:1,map_name:'Dungeon'}]);
assert.equal(observer.dungeonPart,'Dungeon 1','native scene reset retains the position-derived part');
observer.snapshot({scene:'world',map:1,map_name:'Dungeon',nearby:[]});
assert.deepEqual(snapshots.at(-1),{map:'Dungeon',part:'Dungeon 1'},'snapshot callback sees current context');
observer.events([{seq:4,event:'view_enter',object:{id:2,kind:'monster',name:'Ancient Lord (E)'}},{seq:5,event:'killed',time:'2026-10-15T20:19:00Z',victim:{id:2,kind:'monster',name:'Ancient Lord (E)',position:[120,80]}}]);
assert.equal(kills.at(-1).id,'e-d1');
assert.deepEqual([...kills.at(-1).fact.candidates],['e-d1','e-d1-2']);
assert.equal(kills.at(-1).fact.map,'Dungeon 1');

observer.playerPosition(1,[243,128]);
assert.equal(observer.dungeonPart,'Dungeon 1','doorway deadband retains prior part');
observer.playerPosition(1,[243,134]);
assert.equal(observer.dungeonPart,'Dungeon 2');
observer.events([{seq:6,event:'scene',scene:'reset'},{seq:7,event:'map',map:1,map_name:'Dungeon'}]);
assert.equal(observer.dungeonPart,'Dungeon 2','native scene reset retains Dungeon 2 progression');
observer.playerPosition(1,[150,238]);
assert.equal(observer.dungeonPart,'Dungeon 2','overlapping later coordinates retain route progression');
observer.events([{seq:8,event:'view_enter',object:{id:3,kind:'monster',name:'Ancient Lord (E)'}},{seq:9,event:'killed',time:'2026-10-15T20:22:00Z',victim:{id:3,kind:'monster',name:'Ancient Lord (E)',position:[150,238]}}]);
assert.equal(kills.at(-1).id,'e-d2');
assert.equal(kills.at(-1).fact.map,'Dungeon 2');

observer.playerPosition(2,[10,10]);
assert.equal(observer.dungeonPart,null,'leaving map clears route state');
assert.deepEqual(parts.map(item=>item.part),['Dungeon 1','Dungeon 2']);

const midway=new ClientObserver(records,{dungeonPart:()=>{}});
midway.context('Dungeon',1);
midway.playerPosition(1,[243,128]);
assert.equal(midway.dungeonPart,'Dungeon 1','mid-route attach at the verified Dungeon 1 doorway recovers automatically');

const pool=records.slice(0,2),timers=new Map();
const timerFor=id=>timers.get(id)??{killAt:null,rule:null};
assert.equal(SpawnSlots.choose(pool,timerFor,1000).id,'e-d1','first death uses slot 1');
timers.set('e-d1',{killAt:1000,rule:{kind:'interval',nominal_seconds:1800}});
assert.equal(SpawnSlots.choose(pool,timerFor,2000).id,'e-d1-2','a second death while slot 1 is active uses slot 2');
timers.set('e-d1-2',{killAt:2000,rule:{kind:'interval',nominal_seconds:1800}});
assert.equal(SpawnSlots.choose(pool,timerFor,3000).id,'e-d1','when both are active the oldest slot is recycled');
assert.equal(SpawnSlots.choose(pool,timerFor,1801000).id,'e-d1','an elapsed slot is recycled before an empty slot');
const nativeFact={at:5000,captureMethod:'native-state'};
assert.equal(SpawnSlots.crossCaptureDuplicate([{bossId:'e-d1',server:'main',killAt:4000,type:'clientKill',undone:false,source:{captureMethod:'public-announcement'}}],pool,nativeFact,'main'),true);
assert.equal(SpawnSlots.crossCaptureDuplicate([{bossId:'e-d1',server:'main',killAt:4000,type:'clientKill',undone:false,source:{captureMethod:'native-state'}}],pool,nativeFact,'main'),false,'two native deaths remain distinct');
console.log('Dungeon classifier checks passed: native event ordering, two-slot Ancient Lord allocation, duplicate-source filtering, mid-route recovery, Dungeon 1 landing, doorway hysteresis, Dungeon 2 persistence, overlap handling, and map reset.');
