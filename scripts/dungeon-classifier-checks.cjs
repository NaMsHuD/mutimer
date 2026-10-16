const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');

const context={window:{},crypto:{randomUUID:()=>`session-${Math.random()}`}};
vm.createContext(context);
vm.runInContext(fs.readFileSync(path.resolve(__dirname,'../src/MuTimer.Desktop/Web/client-observer.js'),'utf8'),context);
const ClientObserver=context.window.ClientObserver;
const records=[
 {id:'e-d1',name:'Ancient Lord (E)',map:'Dungeon 1'},
 {id:'e-d2',name:'Ancient Lord (E)',map:'Dungeon 2'},
 {id:'soldier',name:'Soldier',map:'Dungeon'}
];
const kills=[],reviews=[],parts=[];
const observer=new ClientObserver(records,{kill:(id,fact)=>kills.push({id,fact}),review:fact=>reviews.push(fact),dungeonPart:(part,fact)=>parts.push({part,fact}),sighting:()=>false});
observer.armed=true;
observer.context('Dungeon',1);

observer.events([{seq:1,event:'killed',time:'2026-10-15T20:18:00Z',victim:{id:1,kind:'monster',name:'Ancient Lord (E)',position:[227,120]}}]);
assert.equal(reviews.length,1,'unknown route keeps manual part selection');
assert.equal(kills.length,0);

observer.playerPosition(1,[3,17]);
assert.equal(observer.dungeonPart,'Dungeon 1');
observer.events([{seq:2,event:'view_enter',object:{id:2,kind:'monster',name:'Ancient Lord (E)'}},{seq:3,event:'killed',time:'2026-10-15T20:19:00Z',victim:{id:2,kind:'monster',name:'Ancient Lord (E)',position:[120,80]}}]);
assert.equal(kills.at(-1).id,'e-d1');
assert.equal(kills.at(-1).fact.map,'Dungeon 1');

observer.playerPosition(1,[243,128]);
assert.equal(observer.dungeonPart,'Dungeon 1','doorway deadband retains prior part');
observer.playerPosition(1,[243,134]);
assert.equal(observer.dungeonPart,'Dungeon 2');
observer.playerPosition(1,[150,238]);
assert.equal(observer.dungeonPart,'Dungeon 2','overlapping later coordinates retain route progression');
observer.events([{seq:4,event:'view_enter',object:{id:3,kind:'monster',name:'Ancient Lord (E)'}},{seq:5,event:'killed',time:'2026-10-15T20:22:00Z',victim:{id:3,kind:'monster',name:'Ancient Lord (E)',position:[150,238]}}]);
assert.equal(kills.at(-1).id,'e-d2');
assert.equal(kills.at(-1).fact.map,'Dungeon 2');

observer.playerPosition(2,[10,10]);
assert.equal(observer.dungeonPart,null,'leaving map clears route state');
assert.deepEqual(parts.map(item=>item.part),['Dungeon 1','Dungeon 2']);
console.log('Dungeon classifier checks passed: unknown fallback, Dungeon 1 landing, doorway hysteresis, Dungeon 2 persistence, overlap handling, and map reset.');
