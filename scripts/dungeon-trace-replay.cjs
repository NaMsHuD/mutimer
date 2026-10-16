const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');

const input=process.argv[2];
if(!input)throw Error('Usage: node scripts/dungeon-trace-replay.cjs <observations.jsonl>');
const rows=fs.readFileSync(path.resolve(input),'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
const samples=rows.filter(row=>row.type==='sample');
const summary=rows.find(row=>row.type==='summary');
assert.ok(samples.length>0,'trace contains samples');
assert.equal(summary?.dropped_samples,0,'trace has no dropped samples');

const context={window:{},crypto:{randomUUID:()=>`replay-${Math.random()}`}};
vm.createContext(context);
vm.runInContext(fs.readFileSync(path.resolve(__dirname,'../src/MuTimer.Desktop/Web/client-observer.js'),'utf8'),context);
const transitions=[];
const observer=new context.window.ClientObserver([],{dungeonPart:(part,fact)=>transitions.push({part,at:current.at,position:fact.position})});
let current=null;
const states=[];
for(const sample of samples){current=sample;observer.playerPosition(sample.map,sample.tile_x===null?null:[sample.tile_x,sample.tile_y]);states.push({at:Date.parse(sample.at),part:observer.dungeonPart,x:sample.tile_x,y:sample.tile_y});}
const at=time=>states.reduce((best,row)=>Math.abs(row.at-Date.parse(time))<Math.abs(best.at-Date.parse(time))?row:best);
assert.equal(at('2026-10-15T20:18:21Z').part,'Dungeon 1','reported Dungeon 1 entry is classified');
assert.equal(at('2026-10-15T20:21:47Z').part,'Dungeon 1','doorway holds prior part until forward crossing');
assert.equal(at('2026-10-15T20:22:16Z').part,'Dungeon 2','forward crossing establishes Dungeon 2');
assert.equal(at('2026-10-15T20:23:13Z').part,'Dungeon 2','overlapping later coordinates retain Dungeon 2');
assert.deepEqual(transitions.map(row=>row.part),['Dungeon 1','Dungeon 2']);
console.log(JSON.stringify({samples:samples.length,dropped:summary.dropped_samples,transitions},null,2));
