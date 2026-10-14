// Offline analysis of a consistent byte-length snapshot; never attaches to a process.
const fs = require('node:fs');
const path = require('node:path');
const args = process.argv.slice(2);
const option = name => { const i = args.indexOf(name); return i >= 0 ? args[i + 1] : undefined; };
const capture = option('--capture'), preparation = option('--preparation'), output = option('--out');
if (!capture || !preparation || !output) throw Error('--capture DIRECTORY --preparation DIRECTORY --out NEW_DIRECTORY required');
if (fs.existsSync(output)) throw Error('Preserve the existing output; use a new directory');
const markers = fs.readFileSync(path.join(preparation, 'markers.jsonl'), 'utf8').trim().split(/\r?\n/).filter(Boolean).map(JSON.parse);
const start = markers.findLast(x => x.Phase === 'player-hit-start');
const end = markers.findLast(x => x.Phase === 'player-hit-end');
if (!start || !end || Date.parse(end.Utc) <= Date.parse(start.Utc)) throw Error('Ordered start/end markers required');
const victimId = start.Snapshot.HeroId;
const actor = start.Snapshot.Players.find(x => x.Name === start.ReportedAttacker);
const startMs = Date.parse(start.Utc), endMs = Date.parse(end.Utc);
const counts = {}, records = {}, inputs = {}, errors = [];
function snapshot(file, callback) {
  const fd = fs.openSync(path.join(capture, file), 'r');
  const size = fs.fstatSync(fd).size;
  const buffer = Buffer.alloc(size);
  let read = 0;
  while (read < size) { const n = fs.readSync(fd, buffer, read, size-read, read); if (!n) break; read += n; }
  fs.closeSync(fd);
  const lastNewline = buffer.lastIndexOf(10, read - 1);
  const text = lastNewline < 0 ? '' : buffer.toString('utf8', 0, lastNewline + 1);
  inputs[file] = {bytesAtSnapshot:size, completeBytes:lastNewline+1, incompleteTailBytes:read-lastNewline-1};
  for (const line of text.split(/\r?\n/)) {
    if (!line) continue;
    const utc = line.match(/"(?:Utc|utc)":"([^"]+)"/)?.[1];
    if (!utc || Date.parse(utc) < startMs || Date.parse(utc) > endMs) continue;
    try { callback(JSON.parse(line)); } catch (error) { errors.push(error.message); }
  }
}
const frames = [], damage = [], deaths = [], references = [];
const word = (b, at) => b.readUInt16BE(at);
snapshot('frames.jsonl', frame => {
  counts[frame.Opcode] = (counts[frame.Opcode] || 0) + 1;
  frames.push(frame);
  if (!frame.Hex) return;
  const b = Buffer.from(frame.Hex, 'hex');
  if (b[0] !== 0xc1 || b[1] !== b.length) return;
  if (b[2] === 0xdc && b.length >= 14 && (word(b,3)&0x7fff) === victimId)
    damage.push({sequence:frame.Sequence,utc:frame.Utc,victimId,damage:(word(b,5)+word(b,10)*65536)>>>0,sdDamage:(word(b,8)+word(b,12)*65536)>>>0,flags:b[7],hex:frame.Hex,attackerId:null});
  if (b[2] === 0x17 && b.length >= 7 && word(b,3) === victimId)
    deaths.push({sequence:frame.Sequence,utc:frame.Utc,victimId,deathParameter:word(b,5),unprovenObjectReference:b.length>=9?word(b,7):null,hex:frame.Hex,attackerId:null});
  if (actor) {
    const matches = [];
    for (let at = 3; at + 1 < b.length; at++) if (word(b,at) === actor.Id) matches.push(at);
    if (matches.length) references.push({sequence:frame.Sequence,utc:frame.Utc,opcode:frame.Opcode,actorId:actor.Id,matchingBigEndianWordOffsets:matches,hex:frame.Hex,evidence:'Byte match only; field semantics unproven'});
  }
});
const combat = [], observations = [], taken = new Map();
snapshot('combat.jsonl', row => {
  const type = row.body.type; records[type] = (records[type]||0)+1;
  combat.push(row);
  for (const sample of row.body.recent_taken_observations || []) taken.set([sample.At,sample.Direction,sample.Kind,sample.Amount].join(':'),sample);
});
snapshot('observations.jsonl', row => { const type=row.body.type;records[type]=(records[type]||0)+1; observations.push(row); });
const playerDeaths = combat.filter(x=>x.body.type==='playerDeathUnclassified');
const stats = combat.filter(x=>x.body.type==='combatSample');
const resourceWords = stats.filter(x=>x.body.raw_attribute_sample).map(x=>{
  const raw=x.body.raw_attribute_sample;
  const a=Buffer.from(raw.first_hex,'hex'),b=Buffer.from(raw.second_hex,'hex');
  const words={};
  for(const offset of [0x28,0x2c,0x30,0x34,0x38,0x3c,0x54,0x58]) {
    const at=offset-0x1c;words[offset.toString(16).toUpperCase()]={first:a.readUInt32LE(at),second:b.readUInt32LE(at),stable:a.readUInt32LE(at)===b.readUInt32LE(at)};
  }
  return {utc:x.utc,words,evidence:'Raw words by offset; current/max resource semantics require validation'};
});
const result={
  interval:{start:start.Utc,end:end.Utc,durationSeconds:(endMs-startMs)/1000,reportedAttacker:start.ReportedAttacker,reportedAttackerObjectId:actor?.Id??null,victim:start.Snapshot.Name,victimId,mapAtStart:start.Snapshot.Map},
  attackerIdentity:'unproven',opcodeCounts:counts,loggedFrames:frames.length,observerRecordCounts:records,
  receivedVictimDamageFrames:damage,receivedVictimDeathFrames:deaths,observedPlayerDeaths:playerDeaths,
  takenObservations:[...taken.values()],matchingActorByteReferences:references,rawResourceWordSamples:resourceWords,
  inputs,parseErrors:errors,
  limits:'User markers bound reported actions, not exact server times. Raw object-ID byte matches are candidates only. Packet damage, resource changes and floating numbers must not be summed as independent damage. Captured packet counts exclude read/logging omissions; inspect capture progress/final summary. Hour capture is still running unless its final summary exists.'
};
fs.mkdirSync(output,{recursive:true});
fs.writeFileSync(path.join(output,'analysis.json'),JSON.stringify(result,null,2));
for(const [name,rows] of Object.entries({'frames.jsonl':frames,'combat.jsonl':combat,'observations.jsonl':observations}))fs.writeFileSync(path.join(output,name),rows.map(x=>JSON.stringify(x)).join('\n')+'\n');
console.log(JSON.stringify({interval:result.interval,loggedFrames:frames.length,opcodeCounts:counts,victimDamageFrames:damage.length,victimDeathFrames:deaths.length,observedDeaths:playerDeaths.length,actorReferenceFrames:references.length,attackerIdentity:result.attackerIdentity,parseErrors:errors,output},null,2));
