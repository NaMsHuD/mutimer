'use strict';
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const context={window:{},$:()=>null,Date,Number,Math};vm.createContext(context);vm.runInContext(fs.readFileSync('src/MuTimer.Desktop/Web/death-log.js','utf8'),context);
const model=context.window.PvPDeathLog,at=Date.now();let checks=0;
const memory={type:'playerDeathUnclassified',id:'memory',at,source:'Observed self death',victim_is_self:true,hp:0,max_hp:5000,damage_samples:[{at,direction:'taken',kind:'HP loss',amount:200,evidence:'Observed change'}]};
const packet={type:'pvpDeath',id:'packet',at:at+100,source:'Decoded C1/17',victim_is_self:true,packet_verified:true,confirmed_pvp:true,killer:'Raigor',killer_id:19989,victim_id:19426,victim:'ChuinonVN',skill_id:14};
function check(test){assert.ok(test);checks++;}
const first=model.record(memory,[],at),merged=model.record(packet,first,at);
check(merged.length===1&&merged[0].id==='memory'&&merged[0].killer==='Raigor'&&merged[0].packet_verified);
check(merged[0].hp===0&&merged[0].max_hp===5000&&merged[0].damage_samples.length===1);
const reverse=model.record(memory,model.record(packet,[],at),at);check(reverse.length===1&&reverse[0].killer==='Raigor'&&reverse[0].packet_verified&&reverse[0].hp===0);
check(model.record({...packet,killer:null,confirmed_pvp:false},[],at)[0].killer===null);
check(model.record({...packet,victim_is_self:false},[],at)===null);
check(model.record({...packet,at:at-10000},[],at)===null);
check(model.record(packet,model.record(packet,[],at),at)===null);
const kill={...packet,type:'playerKill',event_kind:'kill',killer_is_self:true,victim_is_self:false,id:'own-kill',victim:'Enemy'};
check(model.record(kill,merged,at).length===2&&model.record(kill,merged,at)[0].event_kind==='kill');
check(model.record({...kill,packet_verified:false},[],at)===null);
check(model.record({...kill,killer_is_self:false},[],at)===null);
let history=[];for(let i=0;i<8;i++)history=model.record({...packet,id:'death-'+i,at:at+i},history,at);check(history.length===5);
const serverPacket={...packet,server_window_observed:true,attacker_skill_messages:4,attacker_skill_span_ms:1500,server_damage_samples:[
 {at:at-100,victim_id:19426,hp_damage:2283,sd_damage:2790,flags:0,kind:'normal'},
 {at:at-90,victim_id:19989,hp_damage:999999,sd_damage:999999,flags:0,kind:'normal'},
 {at:at-6000,victim_id:19426,hp_damage:999999,sd_damage:999999,flags:0,kind:'normal'},
 {at:at+1000,victim_id:19426,hp_damage:999999,sd_damage:999999,flags:0,kind:'normal'}]};
const server=model.record(serverPacket,[],at)[0];
check(server.server_damage_samples.length===1&&server.server_hp_damage===2283&&server.server_sd_damage===2790);
check(server.attacker_skill_messages===4&&server.attack_speed===null&&server.attacker_skill_span_ms===1500);
const enriched=model.record(serverPacket,first,at)[0];check(enriched.hp===0&&enriched.server_hp_damage===2283&&enriched.damage_samples[0].amount===200);
const enrichedReverse=model.record(memory,model.record(serverPacket,[],at),at)[0];check(enrichedReverse.server_hp_damage===2283&&enrichedReverse.damage_samples.length===1);
check(model.record({...serverPacket,attacker_skill_span_ms:0},[],at)[0].attacker_skill_messages===null);
check(model.record({...serverPacket,packet_verified:false},[],at)[0].server_damage_samples.length===0);
check(model.record({...serverPacket,server_damage_samples:Array(201).fill(serverPacket.server_damage_samples[0])},[],at)[0].server_damage_truncated);
console.log(`${checks} packet death model checks passed.`);
