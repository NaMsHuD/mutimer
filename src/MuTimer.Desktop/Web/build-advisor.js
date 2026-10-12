'use strict';
class BuildAdvisor {
  static defaults(){const profile=goal=>({useObserved:true,mode:'physical',goal,useSkill:false,baseline:{strength:0,agility:0,vitality:0,energy:0,command:0},bonuses:{strength:0,agility:0,vitality:0,energy:0,command:0},minimums:{strength:0,agility:0,vitality:0,energy:0,command:0},requirementsChecked:false,maxHp:0,maxMana:0,maxAg:0,comboAg:null,manaPerEnergy:0,hpBonus:0,freePoints:0,defenseRate:null,rates:{excellent:null,critical:null,double:null,ignore:null},damageReduction:null,truePvpDamage:null,weaponMin:0,weaponMax:0,speedBonus:0,speedCap:null,defenseBonus:0,scenario:false,targetDefense:null,targetReduction:null,excellentMultiplier:1.2,doubleMultiplier:2,criticalBonus:0,excellentBonus:0,hitsPerSecond:null});return {focus:'pve',classId:'auto',profiles:{pve:profile('damage'),pvp:profile('hp')}};}
  static validate(value){const keys=['strength','agility','vitality','energy','command'],number=(x,max)=>Number.isFinite(x)&&x>=0&&x<=max;
    if(!value||!['pve','pvp'].includes(value.focus)||(value.classId!=='auto'&&![0,1,2,3,4].includes(value.classId))||!value.profiles)throw Error('Invalid build profiles.');
    for(const purpose of ['pve','pvp']){const p=value.profiles[purpose];if(!p||typeof p.useObserved!=='boolean'||typeof p.useSkill!=='boolean'||typeof p.requirementsChecked!=='boolean'||!['physical','magic'].includes(p.mode)||!['damage','defense','hp'].includes(p.goal))throw Error('Invalid build profile.');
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
    const specialHp=options.freePoints*((allMax?1:0)-(wasMax?1:0));
    const hp=options.maxHp>0?Math.max(0,options.maxHp+(stats.vitality-reference.vitality)*cls.hp_per_vit*(1+options.hpBonus/100)+specialHp):null;
    const mana=options.maxMana>0?Math.max(0,options.maxMana+(stats.energy-reference.energy)*options.manaPerEnergy):null;
    const vars={...effective,hp,mana,ag:options.comboAg,defense_rate:options.defenseRate??null};
    const dot=terms=>Object.entries(terms).some(([key])=>vars[key]===null)?null:Object.entries(terms).reduce((sum,[key,coefficient])=>sum+(vars[key]??0)*coefficient,0);
    const damage=cls.damage[mode]||Object.values(cls.damage)[0], physical=(cls.damage[mode]?mode:Object.keys(cls.damage)[0])==='physical';
    let min=dot(damage.min),max=dot(damage.max);if(min!==null&&allMax&&physical)min+=options.freePoints/8;if(max!==null&&allMax&&physical)max+=options.freePoints/4;
    const skill=cls.skill?cls.skill.base+effective.energy*cls.skill.energy:100;
    const average=min===null||max===null?null:(min+max)/2, multiplier=options.useSkill?skill/100:1;
    const baseDamage=average===null?null:(average+(options.weaponMin+options.weaponMax)/2)*multiplier,maximum=max===null?null:(max+options.weaponMax)*multiplier;
    let expected=null;
    if(baseDamage!==null&&options.targetDefense!==null&&options.targetReduction!==null&&Object.values(options.rates).every(value=>value!==null)&&options.rates.excellent+options.rates.critical<=100){
      const c=options.rates.critical/100,e=options.rates.excellent/100,d=options.rates.double/100,i=options.rates.ignore/100,armor=value=>(1-i)*Math.max(0,value-options.targetDefense)+i*value;
      expected=((1-c-e)*armor(baseDamage)+c*armor(maximum+options.criticalBonus)+e*armor(maximum*options.excellentMultiplier+options.excellentBonus))*(1+d*(options.doubleMultiplier-1))*(1-options.targetReduction/100);
    }
    const result={min,max,average,baseDamage,expected,damage:options.scenario?expected:baseDamage,expectedDps:expected===null||options.hitsPerSecond===null?null:expected*options.hitsPerSecond,skill,defense:dot(cls.defense)+options.defenseBonus+(allMax?options.freePoints/2:0),hp,mana,
      speed:Math.min(options.speedCap??Infinity,Math.floor(effective.agility/cls.speed_divisor)+options.speedBonus),combo:dot(cls.combo),special:Object.fromEntries(Object.entries(cls.special).map(([key,value])=>[key,dot(value)])),allMax,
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
    const keys=this.keys.filter(key=>key!=='command'||classId===4),budget=keys.reduce((sum,key)=>sum+stats[key],0),next=Object.fromEntries(this.keys.map((key,i)=>[key,keys.includes(key)?Math.max(cls.base[i],options.minimums[key]):0]));
    if(keys.some(key=>stats[key]>32767||next[key]>32767))throw Error('A stat exceeds this tool’s 32,767 comparison cap. No reset suggestion can be made.');
    let left=budget-keys.reduce((sum,key)=>sum+next[key],0);if(left<0)throw Error('The entered requirements exceed your current stat budget.');
    if(!['damage','defense','hp'].includes(goal))throw Error('Choose a comparison objective.');
    if(this.calculate(classId,mode,stats,stats,options)[goal]===null)throw Error('Fill all resources and scenario assumptions required by this objective.');
    while(left>0){const amount=Math.min(100,left),before=this.calculate(classId,mode,next,stats,options);let choice=null,best=-Infinity;
      for(const key of keys){const add=Math.min(amount,32767-next[key]);if(!add)continue;const value=this.calculate(classId,mode,{...next,[key]:next[key]+add},stats,options)[goal];if(value===null)continue;const score=(value-before[goal])/add;if(score>best){best=score;choice={key,add};}}
      if(!choice)throw Error('The budget cannot fit within the comparison caps.');next[choice.key]+=choice.add;left-=choice.add;
    }
    return next; // Formula objective only, using 100-point steps; not a server combat optimizer.
  }
}
window.BuildAdvisor=BuildAdvisor;
