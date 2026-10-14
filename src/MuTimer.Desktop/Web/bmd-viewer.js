'use strict';
class MuBmdViewer {
 static async build(data){
  const T=MuThree,group=new T.Group(),missing=[...(data.missing||[])],source=data.skeleton;
  if(!source)throw Error('The installed client skeleton is unavailable.');
  const makeSkeleton=model=>{
   const container=new T.Group(),bones=model.bones.map((b,i)=>{const bone=new T.Bone();bone.name=b.name;bone.position.fromArray(b.positions[0]||[0,0,0]);bone.quaternion.setFromEuler(new T.Euler(...(b.rotations[0]||[0,0,0]),'ZYX'));return bone;});
   for(let i=0;i<bones.length;i++){const p=model.bones[i].parent;if(p>=0)bones[p].add(bones[i]);else container.add(bones[i]);}container.updateMatrixWorld(true);return {container,bones,skeleton:new T.Skeleton(bones)};
  };
  const shared=makeSkeleton(source);group.add(shared.container);let triangles=0;
  const textures=new Map();
  async function texture(payload){
   const key=payload.format+payload.content;if(textures.has(key))return textures.get(key);let result;
   if(payload.format==='jpeg')result=await new T.TextureLoader().loadAsync('data:image/jpeg;base64,'+payload.content);
   else if(payload.format==='tga'){const bytes=Uint8Array.from(atob(payload.content),c=>c.charCodeAt(0));if(bytes.length<18)throw Error('Invalid game texture.');const view=new DataView(bytes.buffer);if(view.getUint16(12,true)>2048||view.getUint16(14,true)>2048)throw Error('Game texture exceeds 2048 pixels.');const parsed=new T.TGALoader().parse(bytes.buffer);result=new T.DataTexture(parsed.data,parsed.width,parsed.height,T.RGBAFormat);result.flipY=true;result.needsUpdate=true;}
   else throw Error('Unsupported game texture format.');result.colorSpace=T.SRGBColorSpace;result.wrapS=result.wrapT=T.RepeatWrapping;result.minFilter=T.LinearMipmapLinearFilter;result.magFilter=T.LinearFilter;result.generateMipmaps=true;textures.set(key,result);return result;
  }
  for(const part of data.parts||[]){
   let rig=shared,parent=shared.container;
   if(part.attachment!==null&&part.attachment!==undefined){if(!shared.bones[part.attachment]){missing.push(part.file+' · attachment bone unavailable');continue;}rig=makeSkeleton(part.model);parent=shared.bones[part.attachment];}
   else if(part.model.meshes.some(m=>[...m.vertices.map(v=>v.node),...m.normals.map(n=>n.node)].some(i=>{let checked=new Set();while(i>=0){if(checked.has(i))return true;checked.add(i);const b=part.model.bones[i],shared=source.bones[i];if(!b||!shared||b.dummy||shared.dummy||b.parent!==shared.parent)return true;i=b.parent;}return false;}))){missing.push(part.file+' · incompatible character skeleton');continue;}
   const local=part.attachment!==null&&part.attachment!==undefined;
   for(const mesh of part.model.meshes){
    if(mesh.texture.toLowerCase().startsWith('hid'))continue;
    const payload=part.textures[mesh.texture];if(!payload){missing.push(part.file+' · '+mesh.texture+' is unavailable; mesh not substituted');continue;}
    const positions=[],normals=[],uv=[],indices=[],weights=[];
    for(const f of mesh.faces)for(let k=1;k<f.v.length-1;k++)for(const n of [0,k,k+1]){
     const vertex=mesh.vertices[f.v[n]],normal=mesh.normals[f.n[n]],bone=rig.bones[vertex.node],nb=rig.bones[normal.node];if(!bone||!nb)throw Error('Game mesh references a missing bone.');
     const p=new T.Vector3().fromArray(vertex.p).applyMatrix4(bone.matrixWorld),v=new T.Vector3().fromArray(normal.n).applyMatrix3(new T.Matrix3().getNormalMatrix(nb.matrixWorld)).normalize();positions.push(p.x,p.y,p.z);normals.push(v.x,v.y,v.z);uv.push(mesh.uv[f.uv[n]][0],1-mesh.uv[f.uv[n]][1]);indices.push(vertex.node,0,0,0);weights.push(1,0,0,0);
    }
    const geometry=new T.BufferGeometry();geometry.setAttribute('position',new T.Float32BufferAttribute(positions,3));geometry.setAttribute('normal',new T.Float32BufferAttribute(normals,3));geometry.setAttribute('uv',new T.Float32BufferAttribute(uv,2));geometry.setAttribute('skinIndex',new T.Uint16BufferAttribute(indices,4));geometry.setAttribute('skinWeight',new T.Float32BufferAttribute(weights,4));
    const material=new T.MeshStandardMaterial({map:await texture(payload),roughness:.75,metalness:.15,side:T.DoubleSide,alphaTest:.35});const object=new T.SkinnedMesh(geometry,material);rig.container.add(object);object.bind(rig.skeleton);object.frustumCulled=false;triangles+=positions.length/9;
   }
   if(local)parent.add(rig.container);
  }
  const tracks=[],rate=10;
  for(let i=0;i<source.bones.length;i++){const b=source.bones[i],bone=shared.bones[i];if(b.dummy||b.positions.length<2)continue;const times=b.positions.map((_,i)=>i/rate),rotations=b.rotations.flatMap(r=>new T.Quaternion().setFromEuler(new T.Euler(...r,'ZYX')).toArray());tracks.push(new T.VectorKeyframeTrack(bone.uuid+'.position',times,b.positions.flat()),new T.QuaternionKeyframeTrack(bone.uuid+'.quaternion',times,rotations));}
  const validPoses=new WeakSet(),nextPosition=new T.Vector3(),nextRotation=new T.Quaternion(),euler=new T.Euler();
  group.userData.applyPose=(pose,frame)=>{if(!pose||pose.bones.length!==source.bones.length||!Number.isFinite(frame)||frame<0)return false;const last=pose.keys-1;if(last<0)return false;if(!validPoses.has(pose)){for(let i=0;i<pose.bones.length;i++){const bone=pose.bones[i],original=source.bones[i];if(bone.name!==original.name||bone.parent!==original.parent)return false;}validPoses.add(pose);}const current=Math.min(frame,last),a=Math.floor(current),b=Math.min(a+1,last),t=current-a;for(let i=0;i<pose.bones.length;i++){const bone=pose.bones[i];if(bone.dummy)continue;const first=bone.rotations[a],second=bone.rotations[b];shared.bones[i].position.fromArray(bone.positions[a]).lerp(nextPosition.fromArray(bone.positions[b]),t);shared.bones[i].quaternion.setFromEuler(euler.set(first[0],first[1],first[2],'ZYX')).slerp(nextRotation.setFromEuler(euler.set(second[0],second[1],second[2],'ZYX')),t);}return true;};
  group.userData.nameplateNode=shared.bones[20];group.rotation.x=-Math.PI/2;const mixer=tracks.length?new T.AnimationMixer(group):null;if(mixer)mixer.clipAction(new T.AnimationClip('Game asset idle',-1,tracks)).play();
  if(triangles===0)throw Error('No matched textured character meshes could be loaded. '+missing.slice(0,3).join('; '));
  return {object:group,count:triangles,mixer,missing};
 }
}
window.MuBmdViewer=MuBmdViewer;
