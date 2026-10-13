'use strict';
class CharacterAssetMapping {
 static validate(pack){
  if(!pack||pack.version!==1)throw Error('Unsupported character asset manifest.');
  const file=v=>typeof v==='string'&&/^[A-Za-z0-9_-][A-Za-z0-9_.-]{0,100}\.glb$/.test(v);
  for(const group of ['classes','items','avatars']){
   if(pack[group]===undefined)pack[group]=[];
   if(!Array.isArray(pack[group])||pack[group].length>256)throw Error('Invalid '+group+' asset mappings.');
   for(const m of pack[group]){
    if(!m||!file(m.file))throw Error('Invalid mapped GLB file.');
    if(group==='classes'||group==='avatars'){if(!Number.isInteger(m.class_id)||m.class_id<0||m.class_id>15)throw Error('Invalid class mapping.');}
    if(group==='items'&&(!Number.isInteger(m.type)||m.type<0||m.type>8191))throw Error('Invalid equipment mapping.');
    for(const [k,max] of [['slot',11],['level',15],['excellent_flags',63],['ancient_version',3]])if(m[k]!==undefined&&(!Number.isInteger(m[k])||m[k]<0||m[k]>max))throw Error('Invalid '+k+' mapping.');
    if(m.class_id!==undefined&&(!Number.isInteger(m.class_id)||m.class_id<0||m.class_id>15))throw Error('Invalid class mapping.');
    for(const k of ['position','rotation','scale'])if(m[k]!==undefined&&(!Array.isArray(m[k])||m[k].length!==3||m[k].some(v=>!Number.isFinite(v)||Math.abs(v)>10000||(k==='scale'&&v<=0))))throw Error('Invalid asset transform.');
    for(const k of ['bone','idle'])if(m[k]!==undefined&&(typeof m[k]!=='string'||m[k].length>100))throw Error('Invalid asset '+k+'.');
    if(m.hide!==undefined&&(!Array.isArray(m.hide)||m.hide.length>30||m.hide.some(v=>typeof v!=='string'||v.length>100)))throw Error('Invalid hidden model nodes.');
    if(group==='avatars'&&(!Array.isArray(m.equipment)||m.equipment.length>12||new Set(m.equipment.map(i=>i.slot)).size!==m.equipment.length||m.equipment.some(i=>!Number.isInteger(i.slot)||i.slot<0||i.slot>11||!Number.isInteger(i.type)||i.type<0||i.type>8191||['level','excellent_flags','ancient_version'].some(k=>!Number.isInteger(i[k])||i[k]<0||i[k]>(k==='level'?15:k==='excellent_flags'?63:3)))))throw Error('Exact avatars require complete equipment identifiers and options.');
   }
  }return pack;
 }
 static plan(pack,player){
  if(!player)return {models:[],missing:['Waiting for a live character.']};
  if(!player.equipment?.items)return {models:[],missing:['Current equipment is unavailable; previous visuals were cleared.']};
  const items=player.equipment.items;
  if(!pack)return {models:[],missing:['Import authorized character assets to render your appearance.']};
  const match=(a,b)=>['slot','type','level','excellent_flags','ancient_version'].every(k=>a[k]===b[k]);
  const exact=pack.avatars.find(m=>m.class_id===player.class_id&&m.equipment.length===items.length&&m.equipment.every(i=>items.some(p=>match(i,p))));
  if(exact)return {models:[{...exact,kind:'avatar'}],missing:[],exact:true};
  const body=pack.classes.find(m=>m.class_id===player.class_id),models=body?[{...body,kind:'body'}]:[],missing=body?[]:['Class body model unavailable.'];
  if(!body)return {models,missing};
  for(const item of items){
   const choices=pack.items.filter(m=>m.type===item.type&&(m.slot===undefined||m.slot===item.slot)&&(m.class_id===undefined||m.class_id===player.class_id)&&['level','excellent_flags','ancient_version'].every(k=>m[k]===undefined||m[k]===item[k])).sort((a,b)=>Object.keys(b).length-Object.keys(a).length);
   const m=choices[0];if(!m){missing.push((item.name||'Item #'+item.type)+' · model unavailable');continue;}
   models.push({...m,kind:'item',item});
   if(item.level>0&&m.level===undefined)missing.push((item.name||'Item #'+item.type)+' · +'+item.level+' upgrade visuals unavailable');
   if((item.excellent_flags||item.ancient_version)&&(m.excellent_flags===undefined||m.ancient_version===undefined))missing.push((item.name||'Item #'+item.type)+' · option-specific visuals unavailable');
  }
  return {models,missing,exact:false};
 }
 static validateGlb(buffer){
  const view=new DataView(buffer);if(buffer.byteLength<20||view.getUint32(0,true)!==0x46546c67||view.getUint32(4,true)!==2||view.getUint32(8,true)!==buffer.byteLength)throw Error('Invalid GLB.');
  const length=view.getUint32(12,true);if(length>buffer.byteLength-20||view.getUint32(16,true)!==0x4e4f534a)throw Error('Missing GLB JSON.');
  const json=JSON.parse(new TextDecoder().decode(new Uint8Array(buffer,20,length)));
  const visit=v=>{if(v&&typeof v==='object')for(const [k,x]of Object.entries(v)){if(k==='uri')throw Error('Embed textures and buffers; external asset URLs are disabled.');visit(x);}};visit(json);return json;
 }
}
window.CharacterAssetMapping=CharacterAssetMapping;
