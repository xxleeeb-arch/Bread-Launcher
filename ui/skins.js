import {SkinViewer,IdleAnimation,WalkingAnimation,RunningAnimation,FunctionAnimation,WaveAnimation,CrouchAnimation} from "skinview3d"
import {loadSkinToCanvas} from "skinview-utils"
import {Pencil,Eraser,PaintBucket,Pipette,Undo2,Redo2,Save,Upload,Download,RotateCcw} from "lucide"
export function editor({main,el,row,bar,stack,card,grid,btn,input,select,check,label,txt,small,h,t,toast,call,fail,me,go,refresh}){
 const cn=()=>{let c=el("canvas","pixels");c.width=c.height=64;return c}
 let canvas=cn(),ctx=canvas.getContext("2d",{willReadFrequently:true}),display=cn(),board=el("div","board",display),view=el("div","viewer"),viewer,observer
 display.width=display.height=1024;display.tabIndex=0;display.setAttribute("aria-label",t("Развёртка|Texture"))
 const g=display.getContext("2d");g.imageSmoothingEnabled=false
 let dirty=false,tool=0,mirror=false,lines=true,show=true,part="all",outer=false,painting=false,previous=null,undo=[],redo=[],last="",loading=false,dead=false
 let color=input("#ec983b","color"),alpha=input(255,"range"),scale=input(100,"range"),model=select([["default","Classic"],["slim","Slim"]],"default",()=>{change();render()}),title=input("","text","Название|Name"),shelf=row()
 scale.min=70;scale.max=450;scale.oninput=()=>display.style.width=scale.value+"%"
 alpha.min=0;alpha.max=255;alpha.value=255;alpha.disabled=true
 let cape="",raw="",rawPixels="",parts=["head","body","rightArm","leftArm","rightLeg","leftLeg"],names=["Голова|Head","Корпус|Body","Правая рука|Right arm","Левая рука|Left arm","Правая нога|Right leg","Левая нога|Left leg"],hidden=new Set()
 const rects=[[[0,0],[32,0]],[[16,16],[16,32]],[[40,16],[40,32]],[[32,48],[48,48]],[[0,16],[0,32]],[[16,48],[0,48]]]
 function hit(x,y,layer=outer){
   for(let i=0;i<6;i++){
     let [a,b]=rects[i][+layer],d=i===0?8:4,w=i<2?8:i<4&&model.value==="slim"?3:4
     if(y>=b&&y<b+16&&x>=a&&x<a+2*(w+d)&&(y>=b+d||x>=a+d&&x<a+d+2*w))return i
   }return -1
 }
 function allowed(x,y){let i=hit(x,y);return i>=0&&(part==="all"||parts[i]===part)}
 function fresh(){
   ctx.clearRect(0,0,64,64);ctx.fillStyle="#ece0be"
   for(let y=0;y<64;y++)for(let x=0;x<64;x++)if(hit(x,y,false)!==-1)ctx.fillRect(x,y,1,1)
   raw=rawPixels="";undo=[];redo=[];render()
 }
 function sample(){
   const block=(x,y,w,h,c)=>{ctx.fillStyle=c;ctx.fillRect(x,y,w,h)}
   const b="#432a29",honey="#efa64a",gold="#ffcd69",body="#277574",teal="#49a89c",sole="#442b30",pant="#37405b"
   block(0,0,32,16,honey);block(8,8,8,8,gold);block(8,8,8,1,"#fff0ae")
   for(let x of [9,14])block(x,11,1,2,b)
   block(11,14,2,1,b);block(0,15,32,1,"#ac5b2b")
   block(32,8,32,2,"#b9622f");block(40,8,8,1,"#ffd989")
   for(let x of [41,44,47])block(x,8,1,2,"#ffefb0")
   block(16,16,24,16,body);block(16,20,24,2,"#a64431");block(20,21,8,2,"#db5837")
   block(21,22,6,9,teal);block(22,25,4,4,"#ffe4a3");block(23,26,2,2,honey)
   for(let [x,y] of [[40,16],[32,48]]){
     block(x,y,16,16,body);block(x,y+10,16,2,teal);block(x,y+12,16,4,honey);block(x,y+14,16,2,"#c26934")
   }
   for(let [x,y] of [[0,16],[16,48]]){
     block(x,y,16,16,pant);block(x,y+12,16,3,"#925339");block(x,y+15,16,1,sole)
   }
   render()
 }
 function render(){
    g.clearRect(0,0,1024,1024);g.drawImage(canvas,0,0,1024,1024)
    g.fillStyle="#1c17195c";for(let y=0;y<64;y++)for(let x=0;x<64;x++)if(!allowed(x,y))g.fillRect(x*16,y*16,16,16)
    if(lines){for(let i=0;i<64;i++){g.fillStyle=i%8?"#16161832":"#1d171a77";g.fillRect(i*16,0,2,1024);g.fillRect(0,i*16,1024,2)}}
    if(viewer){
      viewer.loadSkin(canvas,{model:model.value})
      viewer.playerObject.skin.setOuterLayerVisible(show)
      for(let key of parts)viewer.playerObject.skin[key].visible=!hidden.has(key)
    }
 }
 function imageData(){return ctx.getImageData(0,0,64,64)}
 function mark(v){dirty=v;call("dirty",v).catch(fail)}
 function value(){const data=canvas.toDataURL();return {skin:raw&&data===rawPixels?raw:data,model:model.value,cape,name:title.value}}
 function change(){mark(true);localStorage.setItem("draft",JSON.stringify(value()))}
 function before(){undo.push(imageData());if(undo.length>80)undo.shift();redo=[]}
 function history(a,b){if(!a.length)return;b.push(imageData());ctx.putImageData(a.pop(),0,0);change();render()}
 function paint(x,y){
   if(!allowed(x,y))return
   const frame=imageData(),bytes=frame.data,offset=(x,y)=>(y*64+x)*4
   const old=[...bytes.slice(offset(x,y),offset(x,y)+4)]
   if(tool===3){color.value="#"+old.slice(0,3).map(n=>n.toString(16).padStart(2,"0")).join("");alpha.value=old[3];return}
   const rgba=tool===1?(outer?[0,0,0,0]:[236,224,190,255]):[...color.value.slice(1).match(/../g).map(s=>parseInt(s,16)),outer?+alpha.value:255]
   function set(a,b){
     bytes.set(rgba,offset(a,b))
     if(mirror){
       let i=hit(a,b),j=[0,1,3,2,5,4][i],p=+outer,[left,top]=rects[i][p],[l,u]=rects[j][p],depth=i===0?8:4,w=i<2?8:i<4&&model.value==="slim"?3:4
       let pos=a-left,base=pos<depth?0:pos<depth+w?depth:pos<2*depth+w?depth+w:2*depth+w
       if(b-top<depth)base=pos<depth+w?depth:depth+w
       let side=b-top>=depth&&(base===0||base===depth+w)
       let next=l+(side?(base===0?depth+w:0):base)+(side?depth:w)-1-(pos-base)
       bytes.set(rgba,offset(next,u+b-top))
     }
   }
   if(tool===2){
      let todo=[[x,y]],seen=new Set(),target=hit(x,y)
      while(todo.length){let [a,b]=todo.pop(),n=offset(a,b)
        if(a<0||b<0||a>=64||b>=64||seen.has(n)||hit(a,b)!==target||!old.every((v,i)=>bytes[n+i]===v))continue
        seen.add(n);set(a,b);todo.push([a+1,b],[a-1,b],[a,b+1],[a,b-1])
      }
   }else set(x,y)
   ctx.putImageData(frame,0,0);render()
 }
 function draw(e){
   let r=display.getBoundingClientRect(),x=Math.floor((e.clientX-r.left)*64/r.width),y=Math.floor((e.clientY-r.top)*64/r.height)
   if(previous&&tool<2){let [a,b]=previous,steps=Math.max(Math.abs(x-a),Math.abs(y-b));for(let i=1;i<steps;i++)paint(Math.round(a+(x-a)*i/steps),Math.round(b+(y-b)*i/steps))}
   paint(x,y);previous=[x,y]
 }
 display.onpointerdown=e=>{if(loading||painting)return;display.setPointerCapture(e.pointerId);if(tool!==3)before();painting=true;draw(e)}
 display.onpointermove=e=>{if(painting&&tool<2)draw(e)}
 display.onlostpointercapture=()=>{if(painting&&tool!==3)change();painting=false;previous=null}
 const toolRow=row();toolRow.classList.add("tools")
 ;[[Pencil,"Карандаш|Pencil"],[Eraser,"Ластик|Eraser"],[PaintBucket,"Заливка|Fill"],[Pipette,"Пипетка|Pick"],[Undo2,"Отмена|Undo"],[Redo2,"Повтор|Redo"]].forEach(([icon,name],i)=>{
    let a=btn("",()=>{if(i>3)return i===4?history(undo,redo):history(redo,undo);tool=i;[...toolRow.children].forEach((b,j)=>b.classList.toggle("on",i===j))},icon,i===0?"on":"")
    a.title=t(name);a.setAttribute("aria-label",a.title);toolRow.append(a)
 })
 function key(e){if(e.ctrlKey&&["z","y"].includes(e.key.toLowerCase())&&!["INPUT","TEXTAREA"].includes(e.target.tagName)){e.preventDefault();e.key.toLowerCase()==="z"?history(undo,redo):history(redo,undo)}}
 document.addEventListener("keydown",key)
 async function decode(data,isCape=false){
   if(!data.startsWith("data:image/png;base64,iVBOR")||data.length>1500000)throw "format"
   let image=new Image();image.src=data;await image.decode()
   if(image.width!==64||!(image.height===32||!isCape&&image.height===64))throw "format"
   return image
 }
 async function load(data,isCape=false,initial=false){
   loading=true
   try{
    let image=await decode(data,isCape)
    if(dead)return
    if(isCape){cape=data;viewer?.loadCape(image)}
    else{
      if(!initial)before()
      if(image.height===32){model.value="default";loadSkinToCanvas(canvas,image)}else{ctx.clearRect(0,0,64,64);ctx.drawImage(image,0,0)}
      raw=data;rawPixels=canvas.toDataURL();render()
    }
    if(!initial)change()
   }finally{loading=false}
 }
 function choose(isCape){
   let file=input("","file");file.accept="image/png";file.onchange=()=>{
     let f=file.files[0];if(!f)return;if(f.size>1000000||f.type!=="image/png")return fail("format")
     let reader=new FileReader();reader.onload=()=>load(reader.result,isCape).catch(fail);reader.readAsDataURL(f)
   };file.click()
 }
 function discard(){return !dirty||confirm(t("Оставить несохранённый рисунок в черновике?|Leave the unsaved drawing as a draft?"))}
 async function restore(v){
   if(!v)return;title.value=v.name;model.value=v.model;await load(v.skin,false,true);cape="";viewer?.loadCape(null);if(v.cape)await load(v.cape,true,true)
   undo=[];redo=[];mark(false);localStorage.setItem("draft",JSON.stringify(v))
 }
 const list=()=>JSON.parse(localStorage.getItem("library")||"[]")
 function library(){
   shelf.replaceChildren(...list().map((v,i)=>btn(v.name||"PNG "+(i+1),async()=>{if(discard())await restore(v)})))
 }
 function save(){let all=list();all.unshift(value());localStorage.setItem("library",JSON.stringify(all));localStorage.setItem("draft",JSON.stringify(value()));mark(false);library();toast(t("Сохранено локально|Saved locally"))}
 let speed=input(100,"range");speed.min=10;speed.max=250;speed.oninput=()=>{if(viewer?.animation)viewer.animation.speed=speed.value/100}
 let pose=select(["Поза|Still","Ожидание|Idle","Ходьба|Walk","Бег|Run","Прыжок|Jump","Приседание|Crouch","Взмах|Wave"].map((x,i)=>[i,t(x)]),0,i=>{
   if(!viewer)return
   viewer.animation=[null,new IdleAnimation(),new WalkingAnimation(),new RunningAnimation(),new FunctionAnimation((p,t)=>{let y=Math.max(0,Math.sin(t*4));p.position.y=y*5;p.skin.leftArm.rotation.z=y;p.skin.rightArm.rotation.z=-y;p.cape.rotation.x=.2+y*.52}),new CrouchAnimation(),new WaveAnimation()][i]
   if(+i!==4)viewer.playerObject.position.y=0;speed.oninput()
 })
 let palettes=row(...["#ec983b","#743e24","#fff0c8","#30202b","#6ebd97","#6088db","#e65a5b","#ffffff"].map(c=>{let b=btn("",()=>color.value=c,null,"palette");b.style.background=c;b.title=c;b.setAttribute("aria-label",c);return b}))
 let session=me()
 const actions=row(btn("Новый|New",()=>{if(discard()){fresh();change()}}),btn("Импорт PNG|Import PNG",()=>choose(false),Upload),btn("Сохранить|Save",save,Save,"primary"),btn("Экспорт PNG|Export PNG",()=>call("png",value().skin),Download))
 const visible=parts.map((p,i)=>check(names[i],true,v=>{v?hidden.delete(p):hidden.add(p);render()}))
 main.append(actions,el("div","editor",
  card(toolRow,board,row(color,palettes),row(check("Сетка|Grid",true,v=>{lines=v;render()}),check("Зеркало|Mirror",false,v=>mirror=v)),
    select([["base",t("Основа|Base layer")],["outer",t("Внешний слой|Outer layer")]],"base",v=>{outer=v==="outer";alpha.disabled=!outer;render()}),
    select([["all",t("Все части|All parts")],...parts.map((p,i)=>[p,t(names[i])])],"all",v=>{part=v;render()}),label("Масштаб|Zoom",scale),label("Непрозрачность|Opacity",alpha)),
  card(row(model,btn("Камера|Camera",()=>{viewer.controls.reset();viewer.zoom=.88},RotateCcw)),view,row(pose,btn("Пауза|Pause",()=>{if(viewer?.animation)viewer.animation.paused=!viewer.animation.paused})),label("Скорость|Speed",speed),
   row(check("Внешний слой|Outer layer",true,v=>{show=v;render()}),check("Тёмный фон|Dark backdrop",false,v=>view.style.background=v?"#202023":"")),row(...visible))),
  card(h(t("Библиотека|Library")),title,shelf),
  card(h(t("Локальный плащ|Local cape")),txt(t("Виден только в этом редакторе. Сохраните вместе со скином.|Only visible in this editor. Saved with the skin.")),row(btn("PNG 64×32",()=>choose(true),Upload),btn("Экспорт плаща|Export cape",()=>{if(!cape)throw "format";return call("png",cape)},Download),btn("Снять|Remove",()=>{cape="";viewer?.loadCape(null);change()}))))
 if(session){
   let profile=session.profile,skin=profile.skins?.find(s=>s.state==="ACTIVE")
   const apply=async(op,v)=>{if(!confirm(t("Применить к аккаунту|Apply to account")+" "+session.name+"?"))return;await call(op,v,{model:model.value==="slim"?"slim":"classic"});await refresh();toast(t("Применено|Applied"))}
   main.append(card(h(session.name),row(skin&&btn("Текущий скин|Current skin",async()=>{let data=await call("texture",skin.id);model.value=skin.variant==="SLIM"?"slim":"default";await load(data)}),btn("Применить скин|Apply skin",()=>apply("skin",value().skin),"","primary")),
    ...(profile.capes||[]).map(c=>row(btn(c.alias,async()=>load(await call("texture",c.id),true)),btn("Применить плащ|Apply cape",()=>apply("cape",c.id)))),btn("Снять официальный плащ|Hide official cape",()=>apply("cape",""))))
 }else main.append(btn("Войти для применения|Sign in to apply",()=>go(8)))
 try{
    viewer=new SkinViewer({width:Math.max(view.clientWidth,200),height:view.clientHeight,zoom:.88,background:null})
    view.append(viewer.canvas);viewer.controls.enablePan=true;viewer.controls.minDistance=15;viewer.controls.maxDistance=160
    viewer.playerObject.rotation.y=-.32;viewer.camera.position.y=7;viewer.controls.update();viewer.controls.saveState()
    observer=new ResizeObserver(()=>{if(view.clientWidth&&view.clientHeight)viewer.setSize(view.clientWidth,view.clientHeight)});observer.observe(view)
 }catch(e){view.replaceChildren(String(e));viewer=null}
 const visibility=e=>{if(viewer)viewer.paused=e.detail};document.addEventListener("breadvisibility",visibility)
 fresh();sample();library();restore(JSON.parse(localStorage.getItem("draft")||"null")).catch(fail)
 return ()=>{if(!discard())return false;dead=true;mark(false);observer?.disconnect();viewer?.dispose();document.removeEventListener("keydown",key);document.removeEventListener("breadvisibility",visibility)}
}
