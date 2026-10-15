// Input: JSON array exported from the public encyclopedia's vm.quests (no account data).
const fs=require('node:fs'),path=require('node:path'),Q=require('../src/MuTimer.Desktop/Web/quest-model');
if(!process.argv[2])throw Error('Usage: node scripts/import-quest-catalogue.cjs PUBLIC_QUEST_ARRAY.json [YYYY-MM-DD]');
const records=Q.fromOfficial(JSON.parse(fs.readFileSync(process.argv[2],'utf8'))),retrieved=process.argv[3]||new Date().toISOString().slice(0,10);
if(!/^\d{4}-\d\d-\d\d$/.test(retrieved))throw Error('Invalid catalogue date.');
fs.writeFileSync(path.join(__dirname,'../data/quest-catalogue.json'),JSON.stringify({source:'https://bless.gs/en/index.php?page=quests',retrieved,scope:'Public unselected quest encyclopedia; server-specific differences must be checked in game',records},null,2)+'\n');
console.log(`Imported ${records.length} official quests. Run scripts/sync-web.py to update embedded data.`);
