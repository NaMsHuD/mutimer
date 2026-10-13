'use strict';

class BonusLedger {
  static fields = {
    strength:['Strength',65535],agility:['Agility',65535],vitality:['Vitality',65535],energy:['Energy',65535],command:['Command',65535],
    physicalFlat:['Physical damage · flat',4294967295],magicFlat:['Wizardry damage · flat',4294967295],damagePercent:['Damage %',1000],physicalPercent:['Physical damage %',1000],magicPercent:['Wizardry damage %',1000],
    defenseFlat:['Defense · flat',4294967295],defensePercent:['Defense %',1000],speedFlat:['Attack speed · flat',10000],hpFlat:['HP · flat',4294967295],hpPercent:['HP %',1000],manaFlat:['Mana · flat',4294967295],manaPercent:['Mana %',1000],
    excellent:['Excellent chance · percentage points',100],critical:['Critical chance · percentage points',100],double:['Double chance · percentage points',100],ignore:['Ignore defense chance · percentage points',100],
    excellentBonus:['Excellent damage · flat',4294967295],criticalBonus:['Critical damage · flat',4294967295],reduction:['Damage reduction · percentage points',100],truePvpDamage:['True PvP damage · flat',4294967295],xpPercent:['Experience %',1000],
    reflect:['Reflect chance % · recorded only',100],sdIgnore:['SD ignore chance % · recorded only',100],ravenPercent:['Dark Raven damage % · recorded only',1000],level:['Buff / set points · recorded only',2000000000]
  };
  static validate(sources){if(!Array.isArray(sources)||sources.length>60)throw Error('Too many bonus sources.');const ids=new Set();for(const s of sources){
    if(!s||typeof s.id!=='string'||!/^[a-zA-Z0-9_-]{1,60}$/.test(s.id)||ids.has(s.id)||typeof s.name!=='string'||s.name.length>100||typeof s.enabled!=='boolean'||!['gear','ancient','set','power','guild','wings','pet','harmony','socket','skill','consumable','siege','other'].includes(s.category)||!['both','pve','pvp'].includes(s.scope)||!s.values||typeof s.values!=='object'||Array.isArray(s.values))throw Error('Invalid bonus source.');ids.add(s.id);
    for(const [key,value] of Object.entries(s.values))if(!this.fields[key]||(value!==null&&(!Number.isFinite(value)||value<0||value>this.fields[key][1])))throw Error('Invalid bonus value.');
  }return sources;}
  static totals(sources){const values={},unknown=[];for(const s of sources){for(const [key,value] of Object.entries(s.values)){if(value===null){unknown.push(s.name+': '+key);continue;}values[key]=(values[key]||0)+value;}}return {values,unknown};}
  static apply(profile,sources,mode,observedResources=false){const {values:v,unknown}=this.totals(sources),p={...profile,bonuses:{...profile.bonuses},rates:{...profile.rates}};
    for(const key of ['strength','agility','vitality','energy','command'])p.bonuses[key]+=v[key]||0;
    const flat=(mode==='magic'?v.magicFlat:v.physicalFlat)||0;p.weaponMin+=flat;p.weaponMax+=flat;p.defenseBonus+=v.defenseFlat||0;p.speedBonus+=v.speedFlat||0;
    for(const key of ['excellentBonus','criticalBonus'])p[key]+=v[key]||0;
    for(const key of ['excellent','critical','double','ignore'])p.rates[key]=p.rates[key]===null?null:Math.min(100,p.rates[key]+(v[key]||0));
    p.damageReduction=p.damageReduction===null?null:Math.min(100,p.damageReduction+(v.reduction||0));p.truePvpDamage=p.truePvpDamage===null?null:p.truePvpDamage+(v.truePvpDamage||0);
    p.damagePercent=(v.damagePercent||0)+(mode==='magic'?v.magicPercent||0:v.physicalPercent||0);p.defensePercent=v.defensePercent||0;
    // Live HP/mana are final client counters: never add listed buffs to them again.
    if(!observedResources){if(p.maxHp>0)p.maxHp=(p.maxHp+(v.hpFlat||0))*(1+(v.hpPercent||0)/100);if(p.maxMana>0)p.maxMana=(p.maxMana+(v.manaFlat||0))*(1+(v.manaPercent||0)/100);}
    p.hpBonus=(1+p.hpBonus/100)*(1+(v.hpPercent||0)/100)*100-100;
    p.bonusTotals=v;p.bonusUnknown=unknown;return p;
  }
}
window.BonusLedger=BonusLedger;

class BuildAdvisor {
  static defaults(){const profile=goal=>({useObserved:true,useEquipment:true,autoBuffs:true,mode:'physical',goal,useSkill:false,baseline:{strength:0,agility:0,vitality:0,energy:0,command:0},bonuses:{strength:0,agility:0,vitality:0,energy:0,command:0},minimums:{strength:0,agility:0,vitality:0,energy:0,command:0},requirementsChecked:false,maxHp:0,maxMana:0,maxAg:0,comboAg:null,manaPerEnergy:0,hpBonus:0,freePoints:0,defenseRate:null,rates:{excellent:null,critical:null,double:null,ignore:null},damageReduction:null,truePvpDamage:null,weaponMin:0,weaponMax:0,speedBonus:0,speedCap:null,defenseBonus:0,scenario:false,targetDefense:null,targetReduction:null,excellentMultiplier:1.2,doubleMultiplier:2,criticalBonus:0,excellentBonus:0,hitsPerSecond:null,bonusSources:[]});return {focus:'pve',classId:'auto',profiles:{pve:profile('damage'),pvp:profile('hp')}};}
  static validate(value){const keys=['strength','agility','vitality','energy','command'],number=(x,max)=>Number.isFinite(x)&&x>=0&&x<=max;
    if(!value||!['pve','pvp'].includes(value.focus)||(value.classId!=='auto'&&![0,1,2,3,4].includes(value.classId))||!value.profiles)throw Error('Invalid build profiles.');
    for(const purpose of ['pve','pvp']){const p=value.profiles[purpose];if(p){p.bonusSources??=[];p.useEquipment??=true;p.autoBuffs??=true;BonusLedger.validate(p.bonusSources);}if(!p||typeof p.useObserved!=='boolean'||typeof p.useEquipment!=='boolean'||typeof p.autoBuffs!=='boolean'||typeof p.useSkill!=='boolean'||typeof p.requirementsChecked!=='boolean'||!['physical','magic'].includes(p.mode)||!['damage','defense','hp'].includes(p.goal))throw Error('Invalid build profile.');
      for(const group of ['baseline','bonuses','minimums'])if(!p[group]||keys.some(key=>!number(p[group][key],group==='minimums'?32767:65535)||!Number.isInteger(p[group][key])))throw Error('Invalid profile stats.');
      for(const key of ['maxHp','maxMana','maxAg','freePoints'])if(!number(p[key],4294967295))throw Error('Invalid profile resource.');
      if(p.comboAg!==null&&!number(p.comboAg,4294967295))throw Error('Invalid DL combo AG term.');
      if(!number(p.manaPerEnergy,1000)||!number(p.hpBonus,1000)||(p.defenseRate!==null&&!number(p.defenseRate,1000000))||!p.rates||['excellent','critical','double','ignore'].some(key=>p.rates[key]!==null&&!number(p.rates[key],100))||(p.damageReduction!==null&&!number(p.damageReduction,100))||(p.truePvpDamage!==null&&!number(p.truePvpDamage,4294967295)))throw Error('Invalid gear or proc settings.');
      for(const key of ['weaponMin','weaponMax','defenseBonus','criticalBonus','excellentBonus'])if(!number(p[key],4294967295))throw Error('Invalid damage scenario.');
      if(typeof p.scenario!=='boolean'||!number(p.speedBonus,10000)||(p.speedCap!==null&&!number(p.speedCap,10000))||(p.targetDefense!==null&&!number(p.targetDefense,4294967295))||(p.targetReduction!==null&&!number(p.targetReduction,100))||!number(p.excellentMultiplier,10)||!number(p.doubleMultiplier,10)||(p.hitsPerSecond!==null&&!number(p.hitsPerSecond,1000)))throw Error('Invalid scenario assumptions.');
    }return value;
  }
  constructor(catalogue){this.classes=catalogue.classes;this.keys=['strength','agility','vitality','energy','command'];}
  calculate(classId,mode,stats,reference,options){
    const cls=this.classes.find(item=>item.id===classId);if(!cls)return null;
    const effective=Object.fromEntries(this.keys.map(key=>[key,stats[key]+options.bonuses[key]]));
    const allMax=classId===3&&this.keys.slice(0,4).every(key=>stats[key]===32767);
    const wasMax=classId===3&&this.keys.slice(0,4).every(key=>reference[key]===32767);
    const spent=this.keys.filter(k=>k!=='command'||classId===4).reduce((n,k)=>n+stats[k]-reference[k],0);
    const unused=Math.max(0,options.freePoints-spent);
    const specialHp=(allMax?unused:0)-(wasMax?options.freePoints:0);
    const hp=options.maxHp>0?Math.max(0,options.maxHp+(stats.vitality-reference.vitality)*cls.hp_per_vit*(1+options.hpBonus/100)+specialHp):null;
    const mana=options.maxMana>0?Math.max(0,options.maxMana+(stats.energy-reference.energy)*options.manaPerEnergy):null;
    const vars={...effective,hp,mana,ag:options.comboAg,defense_rate:options.defenseRate??null};
    const dot=terms=>Object.entries(terms).some(([key])=>vars[key]===null)?null:Object.entries(terms).reduce((sum,[key,coefficient])=>sum+(vars[key]??0)*coefficient,0);
    const damage=cls.damage[mode]||Object.values(cls.damage)[0], physical=(cls.damage[mode]?mode:Object.keys(cls.damage)[0])==='physical';
    let min=dot(damage.min),max=dot(damage.max);if(min!==null&&allMax&&physical)min+=unused/8;if(max!==null&&allMax&&physical)max+=unused/4;
    const skill=cls.skill?cls.skill.base+effective.energy*cls.skill.energy:100;
    const average=min===null||max===null?null:(min+max)/2, multiplier=options.useSkill?skill/100:1;
    const damageFactor=1+(options.damagePercent||0)/100;
    const baseDamage=average===null?null:(average+(options.weaponMin+options.weaponMax)/2)*multiplier*damageFactor,maximum=max===null?null:(max+options.weaponMax)*multiplier*damageFactor;
    let expected=null;
    if(baseDamage!==null&&options.targetDefense!==null&&options.targetReduction!==null&&Object.values(options.rates).every(value=>value!==null)&&options.rates.excellent+options.rates.critical<=100){
      const c=options.rates.critical/100,e=options.rates.excellent/100,d=options.rates.double/100,i=options.rates.ignore/100,armor=value=>(1-i)*Math.max(0,value-options.targetDefense)+i*value;
      expected=((1-c-e)*armor(baseDamage)+c*armor(maximum+options.criticalBonus)+e*armor(maximum*options.excellentMultiplier+options.excellentBonus))*(1+d*(options.doubleMultiplier-1))*(1-options.targetReduction/100);
    }
    const result={min,max,average,baseDamage,expected,doubleChance:options.rates.double,ignoreChance:options.rates.ignore,damage:options.scenario?expected:baseDamage,expectedDps:expected===null||options.hitsPerSecond===null?null:expected*options.hitsPerSecond,skill,defense:(dot(cls.defense)+options.defenseBonus+(allMax?unused/2:0))*(1+(options.defensePercent||0)/100),hp,mana,
      speed:Math.max(0,Math.min(options.speedCap??Infinity,options.speedAnchor===undefined?Math.floor(effective.agility/cls.speed_divisor)+options.speedBonus:options.speedAnchor+Math.floor(effective.agility/cls.speed_divisor)-Math.floor((reference.agility+options.bonuses.agility)/cls.speed_divisor))),combo:dot(cls.combo),special:Object.fromEntries(Object.entries(cls.special).map(([key,value])=>[key,dot(value)])),allMax,
      ehp:hp===null||options.damageReduction===null||options.damageReduction>=100?null:hp/(1-options.damageReduction/100)};
    if(classId===0)result.nova=mana===null?null:[1,4,8,20].map(factor=>(effective.strength+mana)/10*factor);
    if(classId===4)result.electricSpike=hp===null?null:hp*.04; // Party mana contribution remains unavailable.
    return result;
  }
  priorities(classId,mode,stats,options,points=100){
    const base=this.calculate(classId,mode,stats,stats,options);if(!base)return [];
    return this.keys.filter(key=>key!=='command'||classId===4).map(key=>{
      const amount=Math.min(points,Math.max(0,32767-stats[key]));const next={...stats,[key]:stats[key]+amount},value=this.calculate(classId,mode,next,stats,options);
      return {key,amount,damage:base.damage===null||value.damage===null?null:value.damage-base.damage,defense:value.defense-base.defense,hp:base.hp===null||value.hp===null?null:value.hp-base.hp,speed:value.speed-base.speed,combo:base.combo===null||value.combo===null?null:value.combo-base.combo};
    });
  }
  redistribute(classId,mode,stats,options,goal){
    const cls=this.classes.find(item=>item.id===classId);if(!cls||!options.requirementsChecked)throw Error('Enter and confirm your gear requirements before suggesting a reset.');
    const keys=this.keys.filter(key=>key!=='command'||classId===4),budget=keys.reduce((sum,key)=>sum+stats[key],0)+(options.availablePoints||0),next=Object.fromEntries(this.keys.map((key,i)=>[key,keys.includes(key)?Math.max(cls.base[i],options.minimums[key]):0]));
    if(keys.some(key=>stats[key]>32767||next[key]>32767))throw Error('A stat exceeds this tool’s 32,767 comparison cap. No reset suggestion can be made.');
    let left=budget-keys.reduce((sum,key)=>sum+next[key],0);if(left<0)throw Error('The entered requirements exceed your current stat budget.');
    if(!['damage','defense','hp'].includes(goal))throw Error('Choose a comparison objective.');
    if(this.calculate(classId,mode,stats,stats,options)[goal]===null)throw Error('Fill all resources and scenario assumptions required by this objective.');
    while(left>0){const amount=Math.min(100,left),before=this.calculate(classId,mode,next,stats,options);let choice=null,best=-Infinity;
      for(const key of keys){const add=Math.min(amount,32767-next[key]);if(!add)continue;const value=this.calculate(classId,mode,{...next,[key]:next[key]+add},stats,options)[goal];if(value===null)continue;const score=(value-before[goal])/add;if(score>best){best=score;choice={key,add};}}
      if(!choice)break;next[choice.key]+=choice.add;left-=choice.add;
    }
    return next; // Formula objective only, using 100-point steps; not a server combat optimizer.
  }
}
window.BuildAdvisor=BuildAdvisor;

class EquipmentModel {
 static keys=['strength','agility','vitality','energy','command'];
 static ancientLabels=['Strength','Agility','Energy','Vitality','Command','Minimum attack','Maximum attack','Magic power','Damage','Attack rating','Defense','Maximum HP','Maximum mana','Maximum AG','AG recovery','Critical chance','Critical damage','Excellent chance','Excellent damage','Skill attack','Double damage chance','Ignore defense chance','Shield defense','Two-handed damage'];
 static valid(e){return !!e&&Array.isArray(e.items)&&e.items.length<=12&&new Set(e.items.map(i=>i.slot)).size===e.items.length&&e.items.every(i=>Number.isInteger(i.slot)&&i.slot>=0&&i.slot<12&&Number.isInteger(i.type)&&i.type>=0&&i.type<=8191&&['level','durability','damage_min','damage_max','defense','magic_defense','speed','magic_power','required_level'].every(k=>Number.isInteger(i[k])&&i[k]>=0&&i[k]<=65535)&&this.keys.every(k=>Number.isInteger(i.requirements?.[k])&&i.requirements[k]>=0&&i.requirements[k]<=65535))&&this.keys.every(k=>Number.isInteger(e.added_stats?.[k])&&e.added_stats[k]>=0&&e.added_stats[k]<=65535)&&Number.isSafeInteger(e.available_points)&&e.available_points>=0&&e.available_points<=4294967295&&['attack_speed','magic_speed'].every(k=>Number.isInteger(e[k])&&e[k]>=0&&e[k]<=65535)&&Array.isArray(e.ancient_sets)&&e.ancient_sets.every(s=>Number.isInteger(s.id)&&s.id>=0&&s.id<=63&&typeof s.name==='string'&&s.name.length<=64&&Number.isInteger(s.equipped_pieces)&&s.equipped_pieces>=0&&s.equipped_pieces<=12&&Number.isInteger(s.full_at)&&s.full_at>=2&&s.full_at<=12)&&Array.isArray(e.ancient_options)&&e.ancient_options.every(o=>Number.isInteger(o.code)&&o.code>=0&&o.code<=255&&Number.isInteger(o.value)&&o.value>=0&&o.value<=1000000);}
 static minimums(e){return Object.fromEntries(this.keys.map(k=>[k,Math.max(0,...e.items.map(i=>i.requirements[k]))]));}
 static ancient(e,code){return e.ancient_readable?e.ancient_options.filter(o=>o.code===code).reduce((n,o)=>n+o.value,0):0;}
 static apply(e,p,mode,level){
  const floors=this.minimums(e),weapons=e.items.filter(i=>i.slot<2&&i.type<3072&&i.durability>0),base={...p,bonuses:{...e.added_stats},minimums:Object.fromEntries(this.keys.map(k=>[k,Math.max(p.minimums[k],floors[k])])),requirementsChecked:level>=Math.max(0,...e.items.map(i=>i.required_level)),availablePoints:e.available_points,freePoints:e.available_points,speedAnchor:mode==='magic'?e.magic_speed:e.attack_speed};
  base.defenseBonus=e.items.filter(i=>i.durability>0).reduce((n,i)=>n+i.defense,0)+this.ancient(e,10);
  if(mode==='physical'&&weapons.length<2){base.weaponMin=(weapons[0]?.damage_min||0)+this.ancient(e,5);base.weaponMax=(weapons[0]?.damage_max||0)+this.ancient(e,6);}
  return base;
 }
}
window.EquipmentModel=EquipmentModel;
