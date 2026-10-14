'use strict';
(()=>{
 const T=window.MuThree,panel=$('character-panel'),canvas=$('character-canvas');let renderer,scene,camera,controls,root,body,particles,mixers=[],pack=null,gameFilesAvailable=false,gameAssets=null,gameIdentity=null,models={},generation=0,signature='',scheduled=false,lastFrame=0,renderedFrames=0,imported=false,triangles=0,drag=null,livePose=false,homeDistance=6,pendingPose=null;
 const colors={steel:[155,160,186]},sub=(a,b)=>a.map((v,i)=>v-b[i]),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]],length=a=>Math.hypot(...a);
 const identity=p=>JSON.stringify([p?.session,p?.class_id,p?.render_model?.parts,p?.equipment?.items?.map(i=>[i.slot,i.type,i.name,i.level,i.excellent_flags,i.ancient_version])]);
 const reduced=()=>state.settings.reducedMotion||matchMedia('(prefers-reduced-motion: reduce)').matches;
 function error(e){$('character-error').textContent=e.message;$('character-error').hidden=false;}
 function init(){
  if(renderer)return true;
  try{
   renderer=new T.WebGLRenderer({canvas,antialias:true,alpha:false,powerPreference:'high-performance'});renderer.setPixelRatio(Math.min(1.25,devicePixelRatio||1));renderer.outputColorSpace=T.SRGBColorSpace;renderer.toneMapping=T.ACESFilmicToneMapping;renderer.toneMappingExposure=1.15;
   scene=new T.Scene();camera=new T.PerspectiveCamera(35,1,.01,1000);camera.position.set(0,1.6,6);root=new T.Group();scene.add(root);
   const geometry=new T.BufferGeometry(),points=new Float32Array(144);for(let i=0;i<48;i++){points[i*3]=(Math.random()-.5)*3;points[i*3+1]=Math.random()*3;points[i*3+2]=(Math.random()-.5)*2;}geometry.setAttribute('position',new T.BufferAttribute(points,3));particles=new T.Points(geometry,new T.PointsMaterial({size:.025,color:0x9e8bea,transparent:true,opacity:.35}));particles.visible=false;scene.add(particles);
   const hemi=new T.HemisphereLight(0xbad6ff,0x30273c,2);hemi.name='ambient';scene.add(hemi);const key=new T.DirectionalLight(0xfff1e1,3);key.position.set(3,5,4);key.name='key';scene.add(key);const rim=new T.DirectionalLight(0x8888ff,2);rim.position.set(-3,2,-3);scene.add(rim);
   controls=new T.OrbitControls(camera,canvas);controls.target.set(0,1.4,0);controls.enablePan=false;controls.minDistance=.4;controls.maxDistance=20;controls.addEventListener('change',schedule);
   new ResizeObserver(schedule).observe(canvas);canvas.addEventListener('webglcontextlost',e=>{e.preventDefault();error(Error('The 3D graphics context was lost. Reopen MuTimer to restore the renderer.'));});
   return true;
  }catch(e){error(Error('WebGL renderer unavailable: '+e.message));return false;}
 }
 function dispose(object){object.traverse(n=>{n.geometry?.dispose();for(const m of Array.isArray(n.material)?n.material:n.material?[n.material]:[]){for(const v of Object.values(m))if(v?.isTexture)v.dispose();m.dispose();}});}
 function clear(){mixers.forEach(m=>m.stopAllAction());mixers=[];if(root)for(const child of [...root.children]){root.remove(child);dispose(child);}body=null;triangles=0;livePose=false;$('character-nameplate').hidden=true;}
 function missing(messages){const box=$('character-missing'),relevant=messages.filter(text=>!/native (enhancement|glow|cloth|particle)|shaders unavailable/i.test(text)),fallback=gameAssets?.source?.includes('base-body fallback');box.textContent=fallback&&relevant.length?`Showing class body · ${relevant.length} gear ${relevant.length===1?'model':'models'} unavailable`:relevant.length===1?(/^Rendered slot |^Data\//.test(relevant[0])?'Some equipped gear could not be shown.':relevant[0]):relevant.length?`${relevant.length} visual parts unavailable`:'';box.hidden=!relevant.length;box.title=relevant.join('\n');}
 function applyPendingPose(){if(!pendingPose||!body?.userData.applyPose||pendingPose.pose.session!==playerState?.session||Math.abs(Date.now()-pendingPose.pose.at)>3000)return;pendingPose.receivedAt=performance.now();livePose=body.userData.applyPose(pendingPose.skeleton,pendingPose.pose.frame);if(livePose)schedule();}
 function fit(){root.updateMatrixWorld(true);root.traverse(n=>{if(n.isSkinnedMesh)n.computeBoundingBox();});const bounds=new T.Box3().setFromObject(root,true),size=bounds.getSize(new T.Vector3()),center=bounds.getCenter(new T.Vector3());if(bounds.isEmpty()||!Number.isFinite(size.length())||size.length()<1e-8)throw Error('The imported model has no usable bounds.');const factor=2.8/Math.max(size.x,size.y,size.z);root.scale.setScalar(factor);root.position.copy(center.multiplyScalar(-factor));root.position.y+=1.4;controls.target.set(0,1.4,0);const rect=canvas.getBoundingClientRect(),aspect=rect.width/Math.max(1,rect.height),tan=Math.tan(camera.fov*Math.PI/360);homeDistance=Math.max(3,1.15*Math.max(size.y*factor/2/tan,size.x*factor/2/(tan*Math.max(.2,aspect)))+size.z*factor/2);camera.position.set(0,1.4,homeDistance);controls.update();}
 function decode(value){const raw=atob(value),bytes=new Uint8Array(raw.length);for(let i=0;i<raw.length;i++)bytes[i]=raw.charCodeAt(i);return bytes.buffer;}
 async function load(mapping){
  const data=models[mapping.file];if(typeof data!=='string')throw Error('Missing GLB: '+mapping.file);const buffer=decode(data);CharacterAssetMapping.validateGlb(buffer);
  const manager=new T.LoadingManager();manager.setURLModifier(url=>{if(url.startsWith('blob:'))return url;throw Error('External assets are disabled.');});
  const result=await new T.GLTFLoader(manager).parseAsync(buffer,'');
  let count=0;result.scene.traverse(n=>{if(n.geometry)count+=(n.geometry.index?.count??n.geometry.attributes.position?.count??0)/3;});
  if(count>200000){dispose(result.scene);throw Error('Use at most 200,000 triangles per GLB.');}
  const object=result.scene;if(mapping.position)object.position.fromArray(mapping.position);if(mapping.rotation)object.rotation.fromArray(mapping.rotation);if(mapping.scale)object.scale.fromArray(mapping.scale);
  return {object,animations:result.animations,count};
 }
 async function sync(force=false){
  if(panel.hidden)return;if(!init())return;const next=JSON.stringify([playerState?.session,playerState?.nickname,playerState?.class_id,playerState?.render_model?.parts,playerState?.equipment?.items?.map(i=>[i.slot,i.type,i.level,i.excellent_flags,i.ancient_version]),pack]);
  if(!force&&signature===next){schedule();return;}signature=next;imported=false;const id=++generation;const gameMode=!pack&&gameAssets&&gameIdentity===identity(playerState)&&playerState?.equipment?.items;
  if(!gameMode){clear();root.scale.setScalar(1);root.position.set(0,0,0);}$('character-error').hidden=true;
  if(gameMode){
   try{const model=await MuBmdViewer.build(gameAssets);if(id!==generation){dispose(model.object);return;}clear();root.scale.setScalar(1);root.position.set(0,0,0);root.add(model.object);body=model.object;triangles=model.count;if(model.mixer)mixers.push(model.mixer);fit();missing(model.missing);$('character-model-name').textContent=gameAssets.source;applyPendingPose();schedule();return;}catch(e){if(id===generation)error(e);return;}
  }
  const plan=CharacterAssetMapping.plan(pack,playerState);if(!pack&&gameFilesAvailable&&playerState?.equipment?.items)plan.missing=['Loading current installed character assets…'];missing(plan.missing);$('character-model-name').textContent=plan.exact?'Matched complete character asset':'Live equipment asset mapping';$('character-model-note').textContent='Supplied geometry, embedded textures and animations. Drag to rotate; wheel to zoom. Game orientation and particle telemetry are unavailable.';
  const absent=[...plan.missing];
  try{
   for(const mapping of plan.models){
    const loaded=await load(mapping);if(id!==generation){dispose(loaded.object);return;}
    let parent=root;if(mapping.kind==='body'||mapping.kind==='avatar')body=loaded.object;
    if(mapping.bone){const bone=body?.getObjectByName(mapping.bone);if(!bone){absent.push(mapping.file+' · attachment bone unavailable');dispose(loaded.object);continue;}parent=bone;}
    for(const name of mapping.hide||[]){const node=body?.getObjectByName(name);if(node)node.visible=false;else absent.push(name+' · replacement node unavailable');}
    parent.add(loaded.object);triangles+=loaded.count;
    if(loaded.animations.length){const mixer=new T.AnimationMixer(loaded.object),idle=loaded.animations.find(a=>a.name===(mapping.idle||'Idle'));if(idle){mixer.clipAction(idle).play();mixers.push(mixer);}else if(state.character?.idle)absent.push(mapping.file+' · idle animation unavailable');}
   }
   if(root.children.length)fit();missing(absent);schedule();
  }catch(e){if(id===generation){clear();error(e);}}
 }
 function draw(at){
  const rect=canvas.getBoundingClientRect();if(!rect.width||!rect.height||!renderer)return;const width=Math.round(rect.width),height=Math.round(rect.height),ratio=renderer.getPixelRatio();if(canvas.width!==Math.round(width*ratio)||canvas.height!==Math.round(height*ratio)){renderer.setSize(width,height,false);camera.aspect=width/height;camera.updateProjectionMatrix();}scene.background=new T.Color(state.character?.background||'#101017');scene.getObjectByName('key').intensity=(state.character?.lighting??.85)*3;
  const delta=lastFrame?Math.min(.1,(at-lastFrame)/1000):0;lastFrame=at;if(!reduced()){if(livePose&&pendingPose&&at-pendingPose.receivedAt<500)body.userData.applyPose(pendingPose.skeleton,pendingPose.pose.frame+(at-pendingPose.receivedAt)*.01);if(state.character?.idle&&!livePose)mixers.forEach(m=>m.update(delta));if(state.character?.spin){const v=camera.position.clone().sub(controls.target);v.applyAxisAngle(new T.Vector3(0,1,0),delta*.35);camera.position.copy(v.add(controls.target));controls.update();}}
  particles.visible=Boolean(body&&state.character?.particles&&!reduced());if(particles.visible)particles.rotation.y+=delta*.08;renderer.render(scene,camera);renderedFrames++;
  const plate=$('character-nameplate');plate.hidden=!playerState?.nickname||imported;if(!plate.hidden)plate.textContent=playerState.nickname;
 }
 function frame(at){scheduled=false;if(panel.hidden||document.hidden)return;draw(at);if((state.character?.spin||state.character?.idle&&!livePose&&mixers.length||state.character?.particles&&body||livePose&&pendingPose&&at-pendingPose.receivedAt<500)&&!reduced())schedule();}
 function schedule(){if(!scheduled&&!panel.hidden&&!document.hidden&&renderer){scheduled=true;requestAnimationFrame(frame);}}
 function open(){panel.hidden=false;sync();schedule();}function close(){panel.hidden=true;drag=null;}
 function reset(){if(controls){camera.position.set(0,1.4,homeDistance);controls.target.set(0,1.4,0);controls.update();}schedule();}
 $('reset-character').onclick=reset;$('close-character').onclick=()=>{close();window.chrome?.webview?.postMessage({type:'hideCharacter'});};
 document.querySelectorAll('[data-view]').forEach(b=>b.onclick=()=>{if(!controls)return;const yaw={front:0,back:Math.PI,side:Math.PI/2}[b.dataset.view],distance=camera.position.distanceTo(controls.target);camera.position.set(Math.sin(yaw)*distance,1.5,Math.cos(yaw)*distance);controls.update();schedule();});
 canvas.onkeydown=e=>{if(controls&&['ArrowLeft','ArrowRight'].includes(e.key)){e.preventDefault();const v=camera.position.clone().sub(controls.target);v.applyAxisAngle(new T.Vector3(0,1,0),e.key==='ArrowRight'?.12:-.12);camera.position.copy(v.add(controls.target));controls.update();schedule();}if(e.key==='Home')reset();if(e.key==='Escape'){close();window.chrome?.webview?.postMessage({type:'hideCharacter'});}};
 $('character-handle').onpointerdown=e=>{if(e.target.closest('button'))return;window.chrome?.webview?.postMessage({type:'dragCharacter'});};
 document.addEventListener('visibilitychange',()=>{lastFrame=0;if(!document.hidden)schedule();});window.addEventListener('pagehide',()=>{close();clear();if(particles)dispose(particles);controls?.dispose();renderer?.dispose();});
 window.MuCharacter={pose:(pose,skeleton)=>{pendingPose={pose,skeleton};applyPendingPose();},open,close,sync,redraw:schedule,setGameFilesAvailable:value=>{gameFilesAvailable=Boolean(value);},clearGameAssets:()=>{gameAssets=null;gameIdentity=null;pendingPose=null;signature="";sync(true);},importGameAssets:async(data,observed)=>{gameAssets=data;gameIdentity=identity(observed);signature='';await sync(true);},useGameFiles:()=>{pack=null;signature='';sync(true);},importAssets:async(manifest,files)=>{pack=CharacterAssetMapping.validate(manifest);models=files;signature='';await sync(true);},state:()=>({livePose,triangles,renderedFrames,imported,classId:playerState?.class_id??null,models:root?.children.length??0,animations:mixers.length,animationTime:mixers[0]?.time??0,yaw:controls?Math.atan2(camera.position.x-controls.target.x,camera.position.z-controls.target.z):0})};
 function parseObj(text){if(typeof text!=='string'||text.length>5*1024*1024)throw Error('Choose an OBJ no larger than 5 MB.');const vertices=[],faces=[];
  for(const line of text.split(/\r?\n/)){const values=line.trim().split(/\s+/),tag=values.shift();if(tag==='v'){const p=values.slice(0,3).map(Number);if(p.length!==3||p.some(v=>!Number.isFinite(v)||Math.abs(v)>1e7)||vertices.length>=50000)throw Error('OBJ vertices are invalid or exceed 50,000.');vertices.push(p);}else if(tag==='f'){if(values.length<3||values.length>32||faces.length>=50000)throw Error('OBJ faces are invalid or exceed 50,000.');const ids=values.map(token=>{const first=token.split('/')[0];if(!/^-?\d+$/.test(first))throw Error('Invalid OBJ face index.');let id=Number(first);return id<0?vertices.length+id:id-1;});faces.push(ids);}}
  if(vertices.length<3||!faces.length)throw Error('The OBJ has no usable surface geometry.');const min=[Infinity,Infinity,Infinity],max=[-Infinity,-Infinity,-Infinity];for(const v of vertices)for(let k=0;k<3;k++){min[k]=Math.min(min[k],v[k]);max[k]=Math.max(max[k],v[k]);}const span=Math.max(...max.map((v,k)=>v-min[k]));if(span<1e-9)throw Error('The model has no size.');const scaled=vertices.map(v=>v.map((p,k)=>(p-(min[k]+max[k])/2)*2.9/span+(k===1?1.5:0)));const result=[];
  for(const face of faces){if(face.some(i=>!Number.isSafeInteger(i)||i<0||i>=scaled.length))throw Error('An OBJ face references a missing vertex.');for(let i=1;i<face.length-1;i++){if(result.length>=50000)throw Error('Use a model with at most 50,000 triangles.');const p=[scaled[face[0]],scaled[face[i]],scaled[face[i+1]]];if(length(cross(sub(p[1],p[0]),sub(p[2],p[0]))))result.push({p,color:colors.steel});}}
  if(!result.length)throw Error('The OBJ contains only degenerate faces.');return result;
 }
 MuCharacter.parseObj=parseObj;
 MuCharacter.importMesh=(text,name)=>{if(!init())return;const faces=parseObj(text);++generation;clear();root.scale.setScalar(1);root.position.set(0,0,0);const positions=new Float32Array(faces.flatMap(f=>f.p.flat())),geometry=new T.BufferGeometry();geometry.setAttribute('position',new T.BufferAttribute(positions,3));geometry.computeVertexNormals();root.add(new T.Mesh(geometry,new T.MeshStandardMaterial({color:0xb8bacb,roughness:.5,metalness:.3,side:T.DoubleSide})));triangles=faces.length;imported=true;body=null;fit();missing(['Manual OBJ preview: equipment, textures and game appearance are not applied.']);$('character-model-name').textContent=name;$('character-model-note').textContent='Manual mesh preview. Live character updates restore mapped assets.';schedule();};
})();
