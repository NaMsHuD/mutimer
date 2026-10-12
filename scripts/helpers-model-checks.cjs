const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm');
const context={window:{},console};vm.createContext(context);vm.runInContext(fs.readFileSync('src/MuTimer.Desktop/Web/helper-model.js','utf8'),context);const H=context.window.CompanionSettings;
const plain=v=>JSON.parse(JSON.stringify(v));let count=0;const check=(name,fn)=>{fn();count++;console.log('PASS '+name);};
check('defaults are valid and pickup is not restored as armed',()=>{assert.ok(H.validate(H.defaults()));assert.equal(H.defaults().pickupArmed,undefined);});
check('native and web valuable IDs match',()=>{assert.deepEqual(plain(context.window.ValuableFilters.map(x=>x.id).sort()),JSON.parse(fs.readFileSync('artifacts/valuable-filter-ids.json')).sort());});
check('map coordinates and clamped zoom use Y upward',()=>{assert.deepEqual(plain(H.mapPoint(0,0,null,1,400)),{x:0,y:400,ox:0,oy:0,span:256});const c=H.mapPoint(250,250,{x:250,y:250},8,400);assert.equal(c.ox,224);assert.equal(c.oy,224);assert.ok(c.x<=400&&c.y>=0);});
check('old quest data does not block saved filters or map settings',()=>{const s=H.defaults();s.quests={profiles:{master:{target:'Iron Wheels'}}};assert.ok(H.validate(s));assert.equal(s.lootFilters.length,23);});
check('invalid filters, duplicate IDs, map sizes and zoom are rejected',()=>{for(const mutate of [s=>s.lootFilters.push('anything'),s=>s.lootFilters.push(s.lootFilters[0]),s=>s.minimap.zoom=9,s=>s.minimap.size=999,s=>s.minimap.opacity=NaN]){const s=H.defaults();mutate(s);assert.throws(()=>H.validate(s));}});
console.log(`${count}/${count} companion settings checks passed.`);
