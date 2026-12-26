const by = id => document.getElementById(id);
const data=JSON.parse(by("data").textContent);
const families={
  "Farm buildings":"#d4aa78","Placeables":"#d9bd81","Furniture":"#b5a5e0","Town & interiors":"#dca295",
  "Transport & bridges":"#94b6db","Wilds & island":"#95b879","Festivals":"#d39cbd",
  "Vegetation & resources":"#9fcfa1","Characters & creatures":"#dfaf8b","Terrain & water":"#86bcca"
};
const categoryOrder=Object.keys(families);
const alphabet=new Intl.Collator("en",{numeric:true});
const items=data.models.slice().sort((a,b)=>categoryOrder.indexOf(a.category)-categoryOrder.indexOf(b.category)||alphabet.compare(a.name,b.name));
const select=by("family"), filter=by("search"), list=by("results"), canvas=by("world");
by("total").textContent=`${items.length} entries · ${data.designs} designs`;
by("revision").textContent="Preview "+data.revision.split("-")[0];
by("revision").title="Built from shared main "+data.shared+" · "+data.revision;
for(const [name] of Object.entries(families)){
  const option=document.createElement("option");option.value=name;option.textContent=name;select.append(option);
}
let renderer,active,visible=items,loaded,currentCanvas=canvas;
let scheduled=false,drag=null,moved=false;
const modeButtons=[...document.querySelectorAll("[data-mode]")];
const cameraButtons=[...document.querySelectorAll("[data-camera]")];
const view={yaw:31,elev:27,zoom:1,preset:"orbit",mode:0,lightDir:-36,lightElev:42,lightDistance:1.35,shadow:true,grid:true,paint:true};
const presets={game:[0,45],orbit:[31,27],front:[0,0],side:[90,0],top:[0,90]};
const norm=x=>x.normalize("NFKD").toLowerCase().replace(/[^\p{L}\p{N}]+/gu," ").trim();
const tokens=new Map(items.map(item=>[item.id,norm(item.name+" "+item.code+" "+item.category)]));
const cache=new Map();
// Review notes are keyed by stable catalog identifiers, so a downloaded review
// can be imported in another browser or applied to the source later.
const noteKey="stardew-pbr-proxy-review-notes-v1";
const notes=new Map();
let storageOK=true;
function parseNotes(rows) {
  const result=new Map();
  if(!Array.isArray(rows))throw Error("Invalid comment list.");
  for(const row of rows){
    if(!row||typeof row.id!=="string"||typeof row.text!=="string")continue;
    if(!row.text.trim())continue;
    result.set(row.id,{id:row.id,name:String(row.name||row.id),code:String(row.code||""),category:String(row.category||""),source:String(row.source||""),text:row.text,updatedAt:String(row.updatedAt||"")});
  }
  return result;
}
try {
  const saved=localStorage.getItem(noteKey);
  if(saved)for(const [id,n] of parseNotes(JSON.parse(saved)))notes.set(id,n);
} catch {storageOK=false;}
function persistNotes(){
  try{localStorage.setItem(noteKey,JSON.stringify([...notes.values()]));storageOK=true;}
  catch{storageOK=false;}
}
function noteSummary(){
  by("note-count").textContent=notes.size+" comment"+(notes.size===1?"":"s");
  by("note-state").textContent=storageOK?(notes.has(active?.id)?"Saved locally":"No comment"):"Browser storage unavailable · export to keep notes";
  by("clear-note").disabled=!notes.has(active?.id);
}
function syncNote(item){
  by("note").value=notes.get(item.id)?.text||"";
  noteSummary();
}
function markNote(id){
  const row=[...list.querySelectorAll(".row")].find(x=>x.dataset.id===id);
  if(!row)return;
  let mark=row.querySelector(".has-note");
  if(notes.has(id)&&!mark){mark=document.createElement("span");mark.className="has-note";mark.textContent="●";mark.title="Has a review comment";row.append(mark);}
  if(!notes.has(id)&&mark)mark.remove();
}

function rgb(hex){return [1,3,5].map(i=>parseInt(hex.slice(i,i+2),16)/255);}
function pressed(buttons, value, key) {
  for(const button of buttons){
    const on=button.dataset[key]===String(value);
    button.classList.toggle("active",on);button.setAttribute("aria-pressed",String(on));
  }
}
function resize() {
  const rect=currentCanvas.getBoundingClientRect(), dpr=Math.min(devicePixelRatio||1,2);
  const w=Math.max(1,Math.round(rect.width*dpr)),h=Math.max(1,Math.round(rect.height*dpr));
  if(currentCanvas.width!==w||currentCanvas.height!==h){currentCanvas.width=w;currentCanvas.height=h;}
}
function axis(){
  const ctx=by("axis").getContext("2d"), f=basis(view.yaw,view.elev);
  ctx.clearRect(0,0,116,116);
  const points=[[1,0,0,"X","#e3a483"],[0,1,0,"Y","#b4d697"],[0,0,1,"Z","#9ec7ed"]];
  ctx.font="17px system-ui";ctx.lineWidth=2.4;
  const origin=[53,70];
  for(const [x,y,z,label,ink] of points){
    const axis=[x,y,z], u=dot(axis,f.right)*29,v=-dot(axis,f.up)*29;
    if(Math.abs(u)+Math.abs(v)<5)continue;
    ctx.strokeStyle=ink;ctx.fillStyle=ink;
    ctx.beginPath();ctx.moveTo(...origin);ctx.lineTo(origin[0]+u,origin[1]+v);ctx.stroke();
    ctx.fillText(label,origin[0]+u*1.18-4,origin[1]+v*1.19+5);
  }
  ctx.fillStyle="#f0f1e9";ctx.beginPath();ctx.arc(...origin,3,0,Math.PI*2);ctx.fill();
}
function redraw() {
  if(scheduled||!renderer)return;
  scheduled=true;requestAnimationFrame(()=>{
    scheduled=false;resize();renderer.draw(view);axis();
    by("view-label").textContent=view.preset==="game"?"GAME VIEW · 45°":"ORTHOGRAPHIC";
    by("camera-readout").textContent=`Yaw ${Math.round(view.yaw)}°  /  Pitch ${Math.round(view.elev)}°  /  ${Math.round(view.zoom*100)}%`;
  });
}
function attachCanvas(element) {
  element.addEventListener("wheel",e=>{e.preventDefault();zoom(Math.exp(-bound(e.deltaY,-240,240)*.002));},{passive:false});
  element.addEventListener("pointerdown",e=>{
    if(e.button!==0&&e.pointerType==="mouse")return;
    drag={id:e.pointerId,x:e.clientX,y:e.clientY};moved=false;
    element.setPointerCapture(e.pointerId);
  });
  element.addEventListener("pointermove",e=>{
    if(!drag||drag.id!==e.pointerId)return;
    const dx=e.clientX-drag.x,dy=e.clientY-drag.y;
    if(!moved&&Math.abs(dx)+Math.abs(dy)<2)return;
    moved=true;drag.x=e.clientX;drag.y=e.clientY;
    element.setAttribute("data-drag","");rotate(dx*.52,dy*.48);
  });
  const release=e=>{
    if(!drag||drag.id!==e.pointerId)return;
    drag=null;element.removeAttribute("data-drag");
  };
  element.addEventListener("lostpointercapture",release);
  element.addEventListener("pointerup",release);
  element.addEventListener("pointercancel",release);
  element.addEventListener("keydown",e=>{
    const dirs={ArrowLeft:[-9,0],ArrowRight:[9,0],ArrowUp:[0,7],ArrowDown:[0,-7]};
    if(dirs[e.key]) {e.preventDefault();rotate(...dirs[e.key]);}
    else if(["+","=","-"].includes(e.key)){e.preventDefault();zoom(e.key==="-"?1/1.14:1.14);}
  });
}
function setup() {
  try { renderer=makeRenderer(currentCanvas); }
  catch(error){
    console.warn("3D hardware mode unavailable:",error.message);
    const replacement=canvas.cloneNode(true);
    canvas.replaceWith(replacement);
    currentCanvas=replacement;
    renderer=canvasRenderer(replacement);
  }
  if(renderer.name==="Canvas")by("render-error").dataset.fallback="canvas";
  attachCanvas(currentCanvas);
  new ResizeObserver(redraw).observe(by("stage"));
}
function rotate(yaw, pitch) {
  view.yaw=(view.yaw+yaw+540)%360-180;
  view.elev=bound(view.elev+pitch,-75,90);
  view.preset="custom";pressed(cameraButtons,"custom","camera");
  redraw();
}
function zoom(scale) {view.zoom=bound(view.zoom*scale,.34,3.8);redraw();}
function camera(choice) {
  [view.yaw,view.elev]=presets[choice];view.preset=choice;view.zoom=1;
  pressed(cameraButtons,choice,"camera");redraw();
}
function formatSize(n){return n.toLocaleString("en-US",{maximumFractionDigits:1});}
function showItem(item,updateHash=true){
  active=item;
  if(!cache.has(item.mesh)){
    if(cache.size>=8)cache.delete(cache.keys().next().value);
    cache.set(item.mesh,decodeMesh(data.meshes[item.mesh]));
  }
  loaded=cache.get(item.mesh);
  renderer.load(loaded,rgb(families[item.category]));
  by("category-label").textContent=item.category;
  by("model-name").textContent=item.name;
  by("definition").textContent=item.sample;
  by("model-code").textContent=item.code;
  by("bounds").textContent=loaded.size.map(formatSize).join(" × ")+" px";
  by("triangles").textContent=loaded.triangleCount.toLocaleString("en-US");
  syncNote(item);
  updateReference(item);
  for(const button of list.querySelectorAll(".row")){
    if(button.dataset.id===item.id)button.setAttribute("aria-current","true");
    else button.removeAttribute("aria-current");
  }
  const i=visible.indexOf(item);
  by("prev").disabled=i<=0;by("next").disabled=i<0||i>=visible.length-1;
  if(updateHash&&decodeURIComponent(location.hash.slice(1))!==item.id) history.replaceState(null,"","#"+encodeURIComponent(item.id));
  redraw();
}
function renderList(){
  const input=norm(filter.value).split(" ").filter(Boolean), cat=select.value;
  visible=items.filter(item=>(!by("noted-only").checked||notes.has(item.id))&&(!cat||item.category===cat)&&input.every(t=>tokens.get(item.id).includes(t)));
  by("count").textContent=`${visible.length} of ${items.length}`;
  const content=document.createDocumentFragment();
  let group="";
  for(const item of visible){
    if(group!==item.category) {
      group=item.category;
      const label=document.createElement("h3");label.className="group-title";label.textContent=group;content.append(label);
    }
    const row=document.createElement("button");row.type="button";row.className="row";row.dataset.id=item.id;
    if(item===active)row.setAttribute("aria-current","true");
    const dot=document.createElement("span");dot.className="family-dot";dot.style.setProperty("--swatch",families[item.category]);dot.setAttribute("aria-hidden","true");
    const name=document.createElement("span");name.textContent=item.name;row.append(dot,name);if(notes.has(item.id)){const mark=document.createElement("span");mark.className="has-note";mark.textContent="●";mark.title="Has a review comment";row.append(mark);}content.append(row);
  }
  if(visible.length===0){
    const empty=document.createElement("p");empty.className="empty";empty.textContent="No matching proxies.";content.append(empty);
  }
  list.replaceChildren(content);
  if(visible.length&&!visible.includes(active))showItem(visible[0]);
  else if(active) {
    const i=visible.indexOf(active);
    by("prev").disabled=i<=0;by("next").disabled=i<0||i>=visible.length-1;
  }
}
function step(direction,moveFocus=false){
  const item=visible[visible.indexOf(active)+direction];if(!item)return;
  showItem(item);
  const row=list.querySelector(".row[aria-current=true]");
  if(row){row.scrollIntoView({block:"nearest",inline:"nearest"});if(moveFocus)row.focus();}
}
function selectedHash(){
  try { return items.find(item=>item.id===decodeURIComponent(location.hash.slice(1))); }
  catch { return undefined; }
}
try{
  setup();
  pressed(cameraButtons,view.preset,"camera");pressed(modeButtons,view.mode,"mode");
  active=selectedHash()||items.find(item=>item.id==="design-Barn")||items[0];
  renderList();showItem(active,false);
  by("note").addEventListener("input",()=>{
    if(!active)return;
    const value=by("note").value;
    if(value.trim())notes.set(active.id,{id:active.id,name:active.name,code:active.code,category:active.category,source:active.sample||"",text:value,updatedAt:new Date().toISOString()});
    else notes.delete(active.id);
    persistNotes();markNote(active.id);noteSummary();
  });
  by("note").addEventListener("blur",()=>{if(by("noted-only").checked&&!notes.has(active?.id))renderList();});
  by("clear-note").onclick=()=>{
    if(!active)return;
    notes.delete(active.id);persistNotes();syncNote(active);markNote(active.id);
    if(by("noted-only").checked)renderList();
  };
  by("noted-only").onchange=()=>{list.scrollTop=0;renderList();};
  by("export-notes").onclick=()=>{
    const payload={format:"stardew-pbr-proxy-review",version:1,revision:data.revision,shared:data.shared,exportedAt:new Date().toISOString(),comments:[...notes.values()]};
    const url=URL.createObjectURL(new Blob([JSON.stringify(payload,null,2)],{type:"application/json"}));
    const a=document.createElement("a");a.href=url;a.download="stardew-pbr-proxy-comments.json";a.click();setTimeout(()=>URL.revokeObjectURL(url),3000);
  };
  by("import-notes").onclick=()=>by("notes-file").click();
  by("notes-file").onchange=async e=>{
    const file=e.target.files[0];if(!file)return;
    try{
      const payload=JSON.parse(await file.text());
      if(payload.format!=="stardew-pbr-proxy-review"||payload.version!==1)throw Error("Choose a proxy review comments JSON file.");
      const incoming=parseNotes(payload.comments);
      const conflicts=[...incoming].filter(([id,n])=>notes.has(id)&&notes.get(id).text!==n.text).length;
      const overwrite=!conflicts||confirm("Replace "+conflicts+" existing comments with the imported versions? Cancel keeps existing comments and imports the rest.");
      for(const [id,n] of incoming)if(!notes.has(id)||overwrite)notes.set(id,n);
      persistNotes();syncNote(active);renderList();
      by("note-state").textContent="Imported "+incoming.size+" comments";
    }catch(error){by("note-state").textContent="Import failed: "+error.message;}
    e.target.value="";
  };
  filter.addEventListener("input",()=>{list.scrollTop=0;renderList();});
  select.addEventListener("change",()=>{list.scrollTop=0;renderList();});
  list.addEventListener("click",e=>{
    const row=e.target.closest(".row");if(row)showItem(visible.find(x=>x.id===row.dataset.id));
  });
  list.addEventListener("keydown",e=>{
    if(e.key==="ArrowDown"||e.key==="ArrowUp"){e.preventDefault();step(e.key==="ArrowDown"?1:-1,true);}
  });
  filter.addEventListener("keydown",e=>{
    if(e.key==="Enter"&&visible.length){showItem(visible[0]);list.querySelector(".row")?.focus();}
  });
  addEventListener("hashchange",()=>{const next=selectedHash();if(next){select.value="";filter.value="";showItem(next,false);renderList();}});
  by("prev").onclick=()=>step(-1);by("next").onclick=()=>step(1);
  by("out").onclick=()=>zoom(1/1.16);by("in").onclick=()=>zoom(1.16);
  by("reset").onclick=()=>{view.zoom=1;redraw();};
  for(const button of cameraButtons)button.onclick=()=>camera(button.dataset.camera);
  for(const button of modeButtons)button.onclick=()=>{
    view.mode=Number(button.dataset.mode);pressed(modeButtons,view.mode,"mode");redraw();
  };
  for(const [id,field] of [["light-dir","lightDir"],["light-height","lightElev"]]){
    const input=by(id), value=by(id+"-value");
    const change=()=>{view[field]=+input.value;value.textContent=input.value+"°";redraw();};
    input.addEventListener("input",change);change();
  }
  const pad=by("light-pad"),handle=by("light-handle");
  function placeLight(){
    const a=radians(view.lightDir),radius=(90-view.lightElev)/85*44;
    handle.style.left=(50+Math.sin(a)*radius)+"%";
    handle.style.top=(50+Math.cos(a)*radius)+"%";
    pad.setAttribute("aria-valuenow",String(view.lightDir));
    pad.setAttribute("aria-valuetext",view.lightDir+" degrees azimuth, "+view.lightElev+" degrees elevation");
  }
  function setLight(dir,elev){
    by("light-dir").value=Math.round(bound(dir,-180,180));
    by("light-height").value=Math.round(bound(elev,5,89));
    by("light-dir").dispatchEvent(new Event("input"));
    by("light-height").dispatchEvent(new Event("input"));
    placeLight();
  }
  for(const id of ["light-dir","light-height"])by(id).addEventListener("input",placeLight);
  function fromPad(e){
    const box=pad.getBoundingClientRect(),dx=e.clientX-box.left-box.width/2,dy=e.clientY-box.top-box.height/2;
    const radius=bound(Math.hypot(dx,dy)/(box.width*.44),0,1);
    setLight(Math.atan2(dx,dy)*180/Math.PI,90-radius*85);
  }
  let lightPointer=null;
  pad.addEventListener("pointerdown",e=>{lightPointer=e.pointerId;pad.setPointerCapture(e.pointerId);fromPad(e);});
  pad.addEventListener("pointermove",e=>{if(lightPointer===e.pointerId)fromPad(e);});
  for(const event of ["pointerup","pointercancel","lostpointercapture"])pad.addEventListener(event,()=>{lightPointer=null;});
  pad.addEventListener("keydown",e=>{
    const delta={ArrowLeft:[-5,0],ArrowRight:[5,0],ArrowUp:[0,5],ArrowDown:[0,-5]}[e.key];
    if(delta){e.preventDefault();setLight(((view.lightDir+delta[0]+540)%360)-180,view.lightElev+delta[1]);}
  });
  const distance=by("light-distance");
  const distanceChange=()=>{view.lightDistance=+distance.value;by("light-distance-value").textContent=(+distance.value).toFixed(2)+"×";redraw();};
  distance.addEventListener("input",distanceChange);distanceChange();
  placeLight();noteSummary();
  for(const [id,field] of [["shadows","shadow"],["grid","grid"],["paint","paint"]])
    by(id).addEventListener("change",e=>{view[field]=e.target.checked;redraw();});
  by("open-note").onclick=()=>{
    by("note-panel").open=true;
    by("note-panel").scrollIntoView({block:"nearest",behavior:"smooth"});
    by("note").focus({preventScroll:true});
  };
  by("show-art").onclick=()=>{
    by("large-art").src=active.reference.fullImage||active.reference.image;by("large-art").alt=by("art").alt;
    by("art-heading").textContent=active.name+" · "+(active.reference.fullLocation||active.reference.location);
    by("art-dialog").showModal();
  };
}catch(error){
  console.error(error);
  const message=by("render-error");message.hidden=false;message.textContent="The browser could not start the 3D viewer. "+error.message;
}
