import {sidebar} from "./sidebar"
import L from "./locales.json"
import {createElement,House,Boxes,Compass,Shirt,Server,Users,Newspaper,Download,Settings,Terminal,UserRound,Play,Plus,ChevronRight,Folder,Box,ArrowLeft,Search,SlidersHorizontal,CloudDownload,Monitor,Sun,Moon,Copy,Star,Trash2,ArrowUpRight,RefreshCw,ChevronDown,Image as ImageIcon,Palette,PackageOpen,Layers,HardDrive,Shield,Ellipsis} from "lucide"
import {editor} from "./skins"
const $=q=>document.querySelector(q),main=$("main"),aside=$("aside")
let state,opts={},route=0,tick=0,toastTimer,dispose,seq=0,live=[],active,hidden=false
const waiting=new Map(),api=window.chrome.webview,cur=()=>state.lib.items.find(x=>x.id===state.lib.selected),me=()=>state.accounts.find(x=>x.id===opts.account)
function call(op,value="",extra={}){
 return new Promise((ok,no)=>{const id=String(++seq);waiting.set(id,{ok,no});api.postMessage({...extra,op,value,seq:id})})
}
function t(s){return s&&typeof s.ru==="string"?s[opts.lang==="en"?"en":"ru"]:s}
const errors={size:L.sizeMismatch,http:L.transport,"http ":L.transport,"http Forbidden":L.notApproved,"http TooManyRequests":L.tooMany,"http Unauthorized":L.accountAction,MsalUiRequiredException:L.accountAction,login:L.signInWithMicrosoftFirst,client:L.signingInThroughBreadRequiresARegistered,clientId:L.enterAValidApplicationClientId,signedIn:L.signOutOfAllAccountsFirst,select:L.chooseAnInstance,game:L.gameVersionUnavailable,loader:L.loaderInstallationFailed,build:L.noCompatibleVersion,memory:L.checkRamAndWindowSize,flags:L.invalidJvmArguments,backup:L.noBackup,busy:L.anOperationIsInProgress,java:L.compatibleJavaNotFound,license:L.javaEditionEntitlementMissing,hash:L.checksumMismatch,signature:L.signatureNotVerified,subscribe:L.subscribeInSteamAndWaitForDownload,scene:L.useWallpaperEngineWindowForScenes,conflict:L.knownIncompatibility,source:L.noSupportedFileSource,dependencies:L.reviewDependenciesManually,offline:L.installOnlineFirst,expired:L.reconnectToRefreshLogin,path:L.unsupportedArchivePath,io:L.readOrWriteFailed,space:L.notEnoughSpace,format:L.unsupportedFormat,address:L.checkAddress,exists:L.folderAlreadyExists,invalid:L.checkInput,name:L.checkName,cancelled:L.stopped}
function toast(text,bad=false){let n=$("#toast");n.textContent=text;n.hidden=false;n.classList.toggle("bad",bad);clearTimeout(toastTimer);toastTimer=setTimeout(()=>n.hidden=true,4700)}
function fail(e){let s=String(e);toast(t(errors[s]||L.operationFailed)+(errors[s]?"":" · "+s),true)}
api.addEventListener("message",({data:d})=>{
 if(d.seq){let p=waiting.get(d.seq);waiting.delete(d.seq);if(p)d.error?p.no(d.error):p.ok(d.value)}
 if(d.message)fail(d.message)
 if(d.queue){if(!state)return;let next=d.queue.find(j=>j.status==="running")?.id;if(next!==state.queue.find(j=>j.status==="running")?.id)active=null;state.queue=d.queue;if(route===7)downloads();counts()}
 if(d.progress){active=d.progress;showProgress()}
 if(d.line){live.push(d.line);if(live.length>300)live.shift();let log=$("#live");if(log)log.textContent=live.join("\n")}
 if(d.offline)toast(t(L.offlineCached))
 if(d.hidden!=null){hidden=d.hidden;motion()}
})
function el(tag,cls,...kids){let a=document.createElement(tag);a.className=cls||"";a.append(...kids.filter(x=>x!=null&&x!==false));return a}
const row=(...k)=>el("div","row",...k),bar=(...k)=>el("div","bar",...k),stack=(...k)=>el("div","stack",...k),card=(...k)=>el("section","card stack",...k),grid=(...k)=>el("div","grid",...k),txt=x=>el("p","",x),h=x=>el("h2","",x),small=x=>el("small","",x),label=(x,node)=>el("label","",t(x),node)
function btn(s,f,icon,cls=""){
 const a=el("button",cls,icon&&createElement(icon),s&&el("span","",t(s)))
 a.onclick=async()=>{if(a.disabled)return;a.disabled=true;a.setAttribute("aria-busy","true");try{await f()}catch(e){fail(e)}finally{a.disabled=false;a.removeAttribute("aria-busy")}}
 return a
}
function input(value="",type="text",placeholder=""){let a=el("input");a.type=type;a.value=value;a.placeholder=t(placeholder);return a}
function select(items,value,change){
 let a=el("select");for(let x of items){let [key,name]=Array.isArray(x)?x:[x,x];a.add(new Option(name,key))}
 if(value!=null)a.value=value
 if(change)a.onchange=()=>Promise.resolve(change(a.value)).catch(fail)
 return a
}
function check(s,v,f){let a=input("","checkbox");a.checked=v;a.onchange=()=>Promise.resolve(f(a.checked)).catch(fail);return el("label","row",a,t(s))}
function img(src){let a=el("img","thumb");a.src=src;a.alt="";a.loading="lazy";return a}
function set(s){state=s;opts=s.settings}
async function refresh(){set(await call("state"))}
async function save(){await call("settings",opts);apply()}
function motion(){let stop=hidden||document.hidden||route!==0;let video=$("video");if(stop)video.pause();else if(video.src)video.play().catch(()=>{});document.body.classList.toggle("still",opts.motion==="off"||hidden||document.hidden);document.dispatchEvent(new CustomEvent("breadvisibility",{detail:hidden||document.hidden}))}
document.addEventListener("visibilitychange",motion)
document.addEventListener("keydown",e=>{if(e.repeat&&["Enter"," "].includes(e.key)&&e.target.closest("button"))e.preventDefault()})
document.addEventListener("pointermove",e=>{if(opts.glass===false||opts.low)return;let a=e.target.closest("button");if(a){let r=a.getBoundingClientRect();a.style.setProperty("--x",e.clientX-r.left+"px");a.style.setProperty("--y",e.clientY-r.top+"px")}})
function lens(){
 const c=document.createElement("canvas");c.width=512;c.height=100
 const g=c.getContext("2d"),buf=g.createImageData(512,100)
 for(let y=0;y<100;y++)for(let x=0;x<512;x++){
   const k=(y*512+x)*4
   const warp=(p,size)=>Math.round(128+118*(Math.exp(-p/4)-Math.exp(-(size-1-p)/4)))
   buf.data.set([warp(x,512),warp(y,100),128,255],k)
 }
 g.putImageData(buf,0,0);$("#lens").setAttribute("href",c.toDataURL())
}
lens()
const resizeSidebar=sidebar(aside,()=>opts,()=>save().catch(fail),t)
function apply(){
 resizeSidebar()
 const b=document.body,light=opts.theme==="light"||opts.theme==="system"&&matchMedia("(prefers-color-scheme:light)").matches
 document.documentElement.lang=opts.lang||"ru"
 b.classList.toggle("light",!!light);b.classList.toggle("glass",opts.glass!==false);b.classList.toggle("reduce",opts.motion==="reduce")
 const prop=(k,v)=>b.style.setProperty("--"+k,v),g=Number(opts.strength??65)
 b.classList.toggle("low",!!opts.low)
 $("#bend").setAttribute("scale",g*.38)
 const accent=opts.color||"#ffbd57"
 const rgb=accent.slice(1).match(/../g).map(c=>parseInt(c,16)/255).map(n=>n<=.04045?n/12.92:((n+.055)/1.055)**2.4)
 prop("gold",accent);prop("ink",rgb[0]*.2126+rgb[1]*.7152+rgb[2]*.0722>.18?"#16120e":"#fff")
 prop("opacity",(98-g*.36)+"%");prop("blur",(opts.low?0:g*.3)+"px");prop("dim",(opts.dim??8)/100)
 const w=$("#wall"),v=$("video")
 const builtIn=state.swamp&&!["mill","dusk"].includes(opts.wall)?"swamp.jpg":"mill.png"
 let file=opts.wall&&/^[a-f0-9]{32}\.(webp|jpg|jpeg|png)$/.test(opts.wall)?"https://media.invalid/"+opts.wall:builtIn
 w.style.backgroundImage="url("+file+")";w.style.backgroundPosition=v.style.objectPosition=(opts.x??50)+"% "+(opts.y??50)+"%"
 w.style.transform=v.style.transform="scale("+((opts.zoom??100)/100)+")"
 w.style.filter=opts.wall==="dusk"?"hue-rotate(210deg) saturate(.72)":""
 if(!opts.video){v.pause();v.removeAttribute("src");v.load()}
 if(opts.font&&/^[a-f0-9]{32}\.(ttf|otf|woff2)$/.test(opts.font)){
  const font=new FontFace("Custom","url(https://media.invalid/"+opts.font+")");font.load().then(f=>{document.fonts.add(f);prop("font","Custom")}).catch(fail)
 }else prop("font","Bread")
 motion()
}
matchMedia("(prefers-color-scheme:light)").onchange=apply
const nav=[[L.home,House],[L.instances,Boxes],[L.discover,Compass],[L.skins,Shirt],[L.servers,Server],[L.friends,Users],[L.news,Newspaper],[L.downloads,Download],[L.accounts,UserRound],[L.diagnostics,Terminal],[L.settings,Settings]]
function counts(){
 for(const [n,count] of [[7,state.queue.filter(j=>["running","waiting","paused"].includes(j.status)).length],[5,state.friends.length]]){
  const target=aside.querySelector('[data-route="'+n+'"]')
  if(!target)continue
  target.querySelector("small")?.remove()
  if(count)target.append(small(String(count)))
 }
}
function menu(){
 const focus=aside.contains(document.activeElement)
 const logo=img("bread.svg");logo.className=""
 const word=el("b","wordmark","Bread")
 const brand=el("div","brand row",el("div","loaf",logo),word)
 brand.title="Bread Launcher"
 aside.replaceChildren(brand)
 nav.forEach(([s,i],n)=>{
   if(n===4)aside.append(el("div","break"))
   if(n===7)aside.append(el("div","spacer"))
   const a=btn(s,()=>go(n),i,n===route?"on":"")
   if(n===route)a.setAttribute("aria-current","page")
   a.title=t(s);a.setAttribute("aria-label",t(s));a.dataset.route=n;aside.append(a)
 })
 counts()
 if(focus)aside.querySelector(".on")?.focus({preventScroll:true})
}
function page(title){main.replaceChildren(el("h1","",t(title)));main.scrollTop=0}
async function go(n){
 if(dispose&&dispose()===false)return
 dispose=null;route=n;let id=++tick;menu();motion();main.className=n===0?"home":"stack";main.dataset.view=n;page(nav[n][0])
 try{await [home,builds,catalog,skins,()=>contacts(true),()=>contacts(false),news,downloads,accounts,logs,settings][n]()}
 catch(e){if(id===tick){fail(e);main.append(card(txt(t(errors[e]||L.dataUnavailable)),btn(L.retry,()=>go(n),RefreshCw)))}}
}

function picker(){
 let a=select(state.lib.items.map(b=>[b.id,b.name]),state.lib.selected,async id=>{set(await call("change","select",{id}));go(route)})
 a.setAttribute("aria-label",t(L.instance));return a
}
let preferredVersion=""
let settingsGroup=0
function home(){
 const b=cur(),account=me()
 const profile=btn(account?.name||L.loginLabel,()=>go(8),UserRound,"identity")
 profile.append(createElement(ChevronDown))
 const wallpaper=btn("",()=>{settingsGroup=1;return go(10)},ImageIcon,"wallButton")
 wallpaper.title=t(L.customize);wallpaper.setAttribute("aria-label",wallpaper.title)
 const tools=row(wallpaper,profile)
 const article=btn(L.minecraftNews,()=>go(6),Newspaper,"headline")
 article.append(createElement(ArrowUpRight))
 const top=bar(article,tools);top.classList.add("top")
 const title=el("h1","",...(b?[b.name]:[t(L.freshBuild),el("br"),t(L.yourMinecraft)]))
 const hero=el("section","hero",title)
 if(b){
    const context=btn("Minecraft "+b.game+"   /   "+b.loader+" "+b.build,()=>go(1),null,"context")
    context.append(createElement(ChevronRight));hero.append(context)
 }
 const action=btn(b?L.enterGame:L.createInstance,async()=>{
   if(b)return start(true)
   await go(1);if(route===1)return edit(null,preferredVersion)
 },b?Play:Plus,"launch primary")
 const picture=img("valley.svg");picture.className="world"
 const description=small(b?b.game+"  ·  "+b.loader:t(L.chooseVersion))
 const choice=b?picker():select([["",t(L.latestRelease)]],"",v=>{preferredVersion=v;description.textContent="Minecraft · Java Edition"})
 choice.setAttribute("aria-label",t(b?L.selectInstance:L.chooseVersion))
 const control=el("div","instanceChoice",picture,el("div","grow",choice,description),createElement(ChevronDown))
 if(!b){
   call("versions").then(({versions,latest})=>{
     if(!choice.isConnected)return
     const versionsList=versions.filter(v=>v.type==="release")
     choice.replaceChildren(...versionsList.map(v=>new Option(v.id===latest.release?t(L.latestRelease):"Minecraft "+v.id,v.id)))
     if(versionsList.some(v=>v.id===preferredVersion))choice.value=preferredVersion
     preferredVersion=choice.value
     const update=()=>{preferredVersion=choice.value;description.textContent="Java Edition  ·  "+choice.value}
     update();choice.onchange=update
   }).catch(()=>{choice.disabled=true;description.textContent=t(L.dataUnavailable)})
 }
 const dock=el("section","playbar surface",control,action)
 main.replaceChildren(top,hero,dock)
 call("news").then(rows=>{
   if(!rows[0]||!article.isConnected)return
   article.querySelector("span").textContent=rows[0].title
   article.title=t(L.newsMore)+" · "+rows[0].date.slice(0,10)
 }).catch(()=>{})
}
async function start(play,server=""){
 if(play&&!me()){await go(8);return}
 if(!play){set(await call("enqueue","",{id:cur().id}));return go(7)}
 let task=call("play",server);await go(7)
 try{await task;toast(t(L.done))}finally{await refresh();if(route===7)downloads()}
}
async function modsPage(){
 let mods=await call("mods")
 page(L.mods);main.append(btn(L.back,()=>go(1),ArrowLeft))
 if(!mods.length)main.append(txt(t(L.noModsYet)))
 for(let {name,project,version} of mods){
   let controls=row(btn(name.endsWith(".disabled")?L.enable:L.disable,async()=>{await call("toggle",name);await modsPage()}))
   const detail=stack()
   if(project&&version)controls.append(btn(L.updateOrRollBack,async()=>{
     const r=await call("files",project,{source:"mod",type:"mod"})
     const choose=select(r.files.map(x=>[x.id,(x.id===version?"✓ ":"")+x.name]),version)
     if(!choose.value&&r.files.length)choose.selectedIndex=0
     detail.replaceChildren(txt(t(L.aBackupWillBeMadeCompatibilityWith)),row(choose,btn(L.apply,async()=>{
       if(!choose.value||choose.value===version)return
       await call("content",choose.value,{project,source:"mod",type:"mod",optional:[]});await modsPage()
     },Download,"primary")))
   },RefreshCw))
   main.append(card(el("strong","",name),controls,detail))
 }
}
function builds(){
 let b=cur()
 main.append(row(btn(L.create,()=>edit(),Plus,b?"":"primary"),btn(L.importMrpack,async()=>preview(await call("preview")),Download)))
 if(b){
 const art=img("valley.svg");art.className="world"
 const actions=el("details","advanced",el("summary","",t(L.showActions)))
 const current=card(bar(row(art,el("div","",h(b.name),txt(b.game+" · "+b.loader+" "+b.build))),row(btn(L.install,()=>start(false),CloudDownload),btn(L.play,()=>start(true),Play,"primary"))),
 row(btn(L.edit,()=>edit(b),SlidersHorizontal),btn(L.mods,modsPage,Layers),btn(L.folder,()=>call("folder"),Folder)),actions)
 main.append(current)
 actions.append(stack(
 row(btn(L.duplicate,async()=>{let name=prompt(t(L.copyName),b.name+" 2");if(name){set(await call("change","copy",{name}));go(1)}},Copy),
 btn(L.exportMrpack,async()=>{if(confirm(t(L.onlyVerifiedModrinthLinksNoWorldsOptions)))await call("export")}),
 btn(L.delete,async()=>{if(confirm(t(L.moveThisInstanceAndItsWorldsTo))){set(await call("change","delete",{id:b.id}));go(1)}},Trash2,"danger")),
 row(btn(L.backUp,async()=>{await call("backup");toast(t(L.backupCreated))}),btn(L.restore,async()=>{if(confirm(t(L.replaceInstanceWithLatestBackup))){set(await call("restore"));go(1)}}))))
 if(state.lib.items.length>1)main.append(h(t(L.otherInstances)),grid(...state.lib.items.filter(v=>v!==b).map(v=>btn(v.name+" · "+v.game,async()=>{set(await call("change","select",{id:v.id}));go(1)},Box))))
 }else {
   const actions=main.children[1]
   const picture=img("valley.svg");picture.className="worldLarge"
   main.append(el("section","libraryStart",picture,stack(h(t(L.startLibrary)),txt(t(L.firstDescription)),actions)))
 }
 main.append(h(t(L.otherEditions)))
 for(let id of ["bedrock","dungeons"]){
   let a=bar(row(createElement(id==="bedrock"?Box:Layers),el("strong","",id==="bedrock"?"Minecraft for Windows":"Minecraft Dungeons")));a.classList.add("edition");main.append(a)
   call("store",id).then(ok=>a.append(btn(ok?L.launch:L.officialStore,()=>call("store",id,{open:true}),ArrowUpRight))).catch(fail)
 }
}
async function edit(b,requested=""){
 page(b?L.editInstance:L.newInstance)
 let container=card(txt(t(L.loadingVersions)));main.append(container)
 const {versions,latest}=await call("versions")
 if(!container.isConnected)return
 let name=input(b?.name||"Vanilla "+(requested||latest.release)),games=select([],null,load),loader=select([["vanilla","Vanilla"],["fabric","Fabric"],["forge","Forge"],["neoforge","NeoForge"]],b?.loader||"vanilla",load),build=select([]),submit
 let type=select([["release",t(L.release)],["snapshot",t(L.snapshot)],["old_alpha","Alpha"],["old_beta","Beta"]],versions.find(v=>v.id===b?.game)?.type||"release",fill)
 let ram=input(b?.ram||Math.min(4096,state.limit),"number"),width=input(b?.width||1280,"number"),height=input(b?.height||720,"number"),java=input(b?.java,"text",L.auto),flags=input(b?.flags,"text",L.jvmFlags)
 let token=0,autoName=!b
 name.oninput=()=>autoName=false
 async function load(){
   if(autoName)name.value=loader.selectedOptions[0].text+" "+games.value
   let id=++token;submit.disabled=true;build.replaceChildren();let v=loader.value
   build.disabled=v==="vanilla"
   if(build.disabled){build.add(new Option(t(L.notNeeded),""));submit.disabled=false;return}
   let rows=await call("loaders",v,{game:games.value});if(id!==token)return
   for(let r of rows)build.add(new Option(r,r));if(rows.includes(b?.build))build.value=b.build
   submit.disabled=!rows.length;if(!rows.length)fail("build")
 }
 function fill(){games.replaceChildren();for(let v of versions.filter(x=>x.type===type.value))games.add(new Option(v.id,v.id));if(b&&versions.find(v=>v.id===b.game)?.type===type.value)games.value=b.game;if(!b&&requested&&type.value==="release"){games.value=requested;requested=""}return load()}
 submit=btn(L.save,async()=>{
    let item={id:b?.id||"",name:name.value,game:games.value,loader:loader.value,build:build.value,ram:+ram.value,width:+width.value,height:+height.value,java:java.value,flags:flags.value}
    set(await call("change",b?"edit":"create",{item}));go(1)
 },Plus,"primary")
 const extra=el("details","advanced",el("summary","",t(L.advanced)),stack(
   grid(label("RAM · MB ≤ "+state.limit,ram),label(L.width,width),label(L.height,height)),
   row(java,btn(L.selectJava,async()=>{const path=await call("javaFile");if(path)java.value=path})),flags))
 extra.open=!!b
 container.classList.add("form")
 const art=img("valley.svg");art.className="world"
 container.replaceChildren(el("div","naming",art,label(L.name,name)),grid(label(L.channel,type),label("Minecraft",games)),grid(label(L.loader,loader),label(L.loaderVersion,build)),
 extra,row(submit,btn(L.cancel,()=>go(1))))
 await fill()
}

async function preview(result){
 if(!result)return
 let {build:b,files,overrides}=result
 if(confirm([b.name,b.game+" · "+b.loader+" "+b.build,files+" "+t(L.files)+" · "+overrides+" overrides",t(L.modsExecuteCodeInstallThisTrustedPack)].join("\n"))){set(await call("import"));go(1)}
}
function catalog(){
 if(!cur()){main.append(el("div","empty",createElement(PackageOpen),h(t(L.getStarted)),btn(L.createInstance,()=>go(1),Plus,"primary")));return}
 let query=input("","search",L.projectName),source=select([["mod","Modrinth"],["cf","CurseForge"]],"mod",()=>find(0)),type=select([["mod",t(L.mods)],["shader",t(L.shaders)],["resourcepack",t(L.resourcePacks)],["modpack",t(L.modpacks)]],"mod",()=>find(0))
 let sort=select([["downloads",t(L.downloads)],["updated",t(L.updated)],["relevance",t(L.relevance)]],"downloads",()=>find(0)),results=stack(),compatible=false,ver=0
 main.append(bar(row(source,type,sort),picker()),row(query,btn(L.search,()=>find(0),Search,"primary")),check(L.filterByInstance,false,x=>{compatible=x;return find(0)}),results)
 query.onkeydown=e=>{if(e.key==="Enter"&&!e.repeat)find(0).catch(fail)}
 async function find(pageNo){
   let id=++ver,params={source:source.value,type:type.value,sort:sort.value,page:pageNo,compatible}
   if(source.value==="cf"&&!state.cf){results.replaceChildren(txt(t(L.curseforgeRequiresBreadCurseforgeKeyNoKey)));return}
   results.replaceChildren(txt(t(L.loading)))
   let rows
   try{rows=await call("search",query.value,params)}catch(e){results.replaceChildren(btn(L.retry,()=>find(pageNo)));throw e}
   if(id!==ver)return
   async function project(r){
    let data=await call("files",r.id,params);let body=el("pre","",data.body.slice(0,3500));body.style.maxHeight="170px"
    results.replaceChildren(btn(L.back,()=>find(pageNo),ArrowLeft),h(r.name),body,txt(t(L.modCompatibilityIsNotGuaranteedInstallTrusted)))
    if(!data.files.length)results.append(txt(t(L.noMatchingVersions)))
    for(let file of data.files){
     let optional=new Set()
     results.append(card(bar(el("strong","",file.name),btn(file.manual?L.selectManually:L.install,async()=>{
        let result=await call("content",file.id,{...params,project:r.id,optional:[...optional]})
        if(result?.build)await preview(result);else if(result)toast(t(L.installed)+" · "+result.count)
     },Download,"primary")),...file.optional.map(dep=>check(t(L.optional)+" · "+dep,false,x=>x?optional.add(dep):optional.delete(dep)))))
    }
   }
   results.replaceChildren(grid(...rows.map(r=>card(row(r.image&&img(r.image),el("strong","grow",r.name)),txt(r.description),btn(L.versions,()=>project(r),ChevronRight)))))
   if(!rows.length)results.append(txt(t(L.noResults)))
   results.append(bar(pageNo>0&&btn(L.back,()=>find(pageNo-1)),String(pageNo+1),rows.length===12&&btn(L.next,()=>find(pageNo+1))))
 }
 return find(0)
}
async function contacts(server){
 let key=server?"servers":"friends",arr=state[key],name=input("","text",server?L.name:L.nickname),detail=input("","text",server?L.hostPort:L.note),uuid=input("","text","UUID")
 async function sync(){set(await call(key,arr));go(route)}
 main.append(card(row(name,detail,!server&&uuid,btn(L.add,async()=>{
    if(!name.value.trim()||server&&!detail.value.trim())throw "invalid"
    arr.push({name:name.value,address:detail.value,uuid:uuid.value});await sync()
 },Plus,"primary"))),txt(t(server?L.checkStatusOnDemandJoiningDependsOn:L.localContactsWithoutPresence)))
 if(server&&cur())main.append(picker())
 for(let x of [...arr].sort((a,b)=>+!!b.star- +!!a.star)){
  let info=small(x.uuid||"")
  main.append(card(bar(h(x.name),row(btn(x.star?"★":"☆",()=>{x.star=!x.star;return sync()}),btn(L.remove,()=>{arr.splice(arr.indexOf(x),1);return sync()},Trash2))),txt(x.address),info,server&&row(
   btn(L.status,async()=>{let p=await call("ping",x.address);info.textContent=[p.motd,p.version,p.online+"/"+p.max,p.ping+" ms"].join("  ·  ")}),
   btn(L.invite,async()=>{await navigator.clipboard.writeText(x.address);toast(t(L.addressCopied))},Copy),
   cur()&&btn(L.join,()=>start(true,x.address),Play))))
 }
}
async function news(){
 const rows=el("div","feed",txt(t(L.loading)));main.append(rows)
 const items=await call("news")
 rows.replaceChildren()
 for(let r of items){
   const body=txt(""),photo=img(r.image)
   photo.onerror=()=>photo.hidden=true
   body.hidden=true
   const read=btn(L.read,async()=>{
     if(!body.textContent)body.textContent=await call("article",r.url)
     body.hidden=!body.hidden
     read.querySelector("span").textContent=t(body.hidden?L.read:L.showLess)
     read.setAttribute("aria-expanded",String(!body.hidden))
   })
   const open=btn(L.source,()=>call("article",r.url,{open:true}),ArrowUpRight)
   rows.append(el("article","",bar(row(photo,el("div","",h(r.title),small(new Date(r.date).toLocaleDateString(opts.lang||"ru",{day:"numeric",month:"long",year:"numeric"})))),row(read,open)),body))
 }
}
function showProgress(){if(!active||!$("#progress"))return;let p=$("#progress");p.max=Math.max(1,active.total);p.value=active.bytes;$("#speed").textContent=[active.bytes,active.total].map(n=>(n/1048576).toFixed(1)).join(" / ")+" MB · "+(active.speed/1048576).toFixed(2)+" MB/s"}
function downloads(){
 page(nav[7][0]);let progress=el("progress"),speed=small("");progress.id="progress";speed.id="speed"
 if(state.lib.items.length){
  let pick=select(state.lib.items.map(b=>[b.id,b.name]),state.lib.selected)
  main.append(row(pick,btn(L.queueInstall,async()=>{set(await call("enqueue","",{id:pick.value}));downloads()},Plus)))
 }
 if(!state.queue.length)main.append(el("div","empty",createElement(Download),h(t(L.noDownloads)),btn(L.instances,()=>go(1),Boxes)))
 for(let j of state.queue){
   const run=j.status==="running",control=async action=>{set(await call("queue",action,{id:j.id}));downloads()}
   main.append(card(bar(h(j.name),t(({waiting:L.waiting,running:L.installing,paused:L.paused,done:L.done,error:L.error})[j.status])),run&&progress,run&&speed,row(
   run||j.status==="waiting"?btn(L.pause,()=>control("paused")):j.status!=="done"&&btn(L.resume,()=>control("resume")),btn(L.remove137,()=>control("cancel")))))
 }
 showProgress();let a=el("pre","",live.join("\n"));a.id="live";main.append(a)
}
function accounts(){
 const panel=card(h(t(state.client?L.breadLogin:L.loginDisabled)))
 if(state.client)panel.append(txt(t(L.signInThroughMicrosoftInYourBrowser)),row(btn(L.signInWithMicrosoft,async()=>{set(await call("login"));go(8)},UserRound,"primary")))
 else panel.append(txt(t(L.whyBlocked)),small(t(L.guestAccess)),row(btn(L.myInstances,()=>go(1),Boxes),btn(L.skinEditor,()=>go(3),Shirt)))
 main.append(panel)
 const official=card(h(t(L.officialHeading)),txt(t(L.officialIntro)))
 main.append(official)
 call("store","launcher").then(found=>{if(official.isConnected)official.append(row(btn(found?L.openMinecraftLauncher:L.downloadAtMinecraftNet,()=>call("store","launcher",{open:true}),ArrowUpRight,"external")))}).catch(fail)
 if(!state.managedClient&&!state.accounts.length){
   const id=input(state.clientId||"","text","Application (client) ID")
   const disclosure=el("details","card",el("summary","",t(L.developerAppRegistration)),
     stack(txt(t(L.accountHelp)),el("p","instructions",t(L.regSteps)),
       row(btn(L.openEntra,()=>call("help","entra"),ArrowUpRight),btn(L.registrationGuide,()=>call("help","guide"),ArrowUpRight),btn(L.applyServices,()=>call("help","review"),ArrowUpRight)),
       txt(t(L.useYourOwnPublicAppIdApproved)),label("Microsoft Entra",id),
     row(btn(L.saveId,async()=>{set(await call("client",id.value));go(8)},null,"primary"))))
   main.append(disclosure)
 }
 for(let a of state.accounts){
   let chosen=opts.account===a.id
   main.append(card(h(a.name),small(a.id),row(chosen?btn(L.signOut,async()=>{set(await call("logout"));go(8)}):btn(L.select,async()=>{opts.account=a.id;await save();go(8)}),chosen&&btn(L.skins,()=>go(3),Shirt))))
 }
}
async function logs(){
 if(!cur()){main.append(el("div","empty",createElement(Terminal),h(t(L.getStarted)),btn(L.instances,()=>go(1),Boxes)));return}
 let view=el("pre"),search=input("","search",L.search),text="",holder=row();main.append(picker(),holder,search,view)
 function filter(){view.textContent=text.split("\n").filter(l=>l.toLowerCase().includes(search.value.toLowerCase())).join("\n")}
 async function read(v){
  let r=await call("logs",v);text=r.body||t(L.logIsEmpty);filter()
  holder.replaceChildren(select(r.files,v,read),btn(L.copy,()=>navigator.clipboard.writeText(view.textContent),Copy),btn(L.export,()=>call("report",v),Download))
 }
 search.oninput=filter;await read("logs/latest.log")
}
function range(k,min,max,v){
 let a=input("","range");a.min=min;a.max=max;a.value=opts[k]??v
 const value=el("output")
 const update=()=>value.value=a.value+(k==="parallel"?"":"%")
 update();a.oninput=()=>{opts[k]=+a.value;update();apply()};a.onchange=()=>save().catch(fail)
 return el("div","tune",a,value)
}
async function wallpaper(url){let src=await call("workshop",url);if(src){$("video").src=src;opts.video=url;await save()}}
function settings(){
 const prop=k=>async v=>{opts[k]=v;await save();if(k==="lang")go(10)}
 const toggle=(s,k,d=false)=>check(s,opts[k]??d,prop(k)),color=input(opts.color||"#ffbd57","color");color.oninput=()=>{opts.color=color.value;apply()};color.onchange=()=>save().catch(fail)
 const sample=el("div","sample"), preview=el("div","wallPreview",sample)
 function display(){sample.style.cssText=$("#wall").style.cssText;sample.style.filter="brightness("+(1-(opts.dim??8)/100)+")"}
 display()
 let wall=card(preview,state.swamp&&small("Swamp Nighttime · Mariana Salimena / Mojang Studios · Steam Workshop 2632049677"),row(state.swamp&&btn(L.swampNighttime,async()=>{opts.video="";opts.wall="swamp";await save();display()}),btn(L.mill,async()=>{opts.video="";opts.wall="mill";await save();display()}),btn("JPG / PNG / WebP",async()=>{let file=await call("wall");if(file){opts.wall=file;opts.video="";await save();display()}})),grid(label(L.zoom,range("zoom",100,200,100)),label(L.shade,range("dim",0,85,8)),label("X",range("x",0,100,50)),label("Y",range("y",0,100,50))))
 wall.oninput=display
 let url=input(opts.video||"","url","Steam Workshop URL"),urls=[["3120899076","Serene Snow"],["2632049677","Swamp Nighttime · Scene"],["2902939420","Cozy Snow"]]
 const status=stack()
 const update=btn(L.checkForUpdates,async()=>{
   let r=await call("updates")
   if(r.empty){status.replaceChildren(txt(t(L.thereAreNoStableReleasesYet)));return}
   status.replaceChildren(h(r.tag),el("pre","",r.notes))
   if(!r.newer){status.append(txt(t(L.youAreUpToDate)));return}
   if(!r.enabled){status.append(txt(t(L.updatesRequireAnInstalledBuildWithA)));return}
   status.append(btn(L.installUpdate,async()=>{
     if(!confirm(t(L.downloadAndVerifyUpdate)+" "+r.tag+"?"))return
     let p=el("progress"),s=small("");p.id="progress";s.id="speed";status.append(p,s)
     try{await call("update",r.tag)}finally{p.remove();s.remove()}
   },Download,"primary"))
 })
 const themes=el("div","themes")
 const renderTheme=()=>{for(let a of themes.children)a.setAttribute("aria-pressed",String((opts.theme||"dark")===a.dataset.theme))}
 for(let [id,name,icon] of [["dark",L.dark,Moon],["light",L.light,Sun],["system",L.system,Monitor]]){
    const a=btn(name,async()=>{await prop("theme")(id);renderTheme()},icon)
    a.dataset.theme=id
    themes.append(a)
 }
 renderTheme()
 const palette=row()
 palette.className+=" swatches"
 function swatches(){
    palette.querySelectorAll("button").forEach(s=>s.setAttribute("aria-pressed",String(s.title===color.value)))
 }
 for(const hex of ["#ffbd57","#f28963","#e885a0","#9d92ff","#70b7ff","#6cd7ad","#e6e1cf"]){
    const a=btn("",async()=>{color.value=hex;swatches();await prop("color")(hex)})
    a.style.backgroundColor=hex;a.title=hex;a.setAttribute("aria-label",hex);palette.append(a)
 }
 color.setAttribute("aria-label",t(L.themeColor));color.addEventListener("input",swatches)
 palette.append(color);swatches()
 const language=select([["ru","Русский"],["en","English"]],opts.lang||"ru",prop("lang"))
 const pair=(name,control)=>el("div","pref",el("span","",t(name)),control)
 const glass=toggle("Liquid Glass","glass",true)
 const intensity=range("strength",0,100,65)
 const adjust=()=>intensity.querySelector("input").disabled=opts.glass===false
 glass.addEventListener("change",adjust)
 adjust()
 const look=card(pair(L.theme,themes),pair(L.themeColor,palette),
   pair(L.language,language),
   pair(L.customFont,row(btn(L.chooseFont,async()=>{let f=await call("font");if(f)await prop("font")(f)}),btn("Roboto Flex",()=>prop("font")("")))),
   pair(L.motionGlass,row(glass,toggle(L.lowGpu,"low"))),
   pair(L.intensity,intensity),
   pair(L.motion,select([["full",t(L.full)],["reduce",t(L.reduced)],["off",t(L.off)]],opts.motion||"full",prop("motion"))))
 look.classList.add("look")
 main.append(look,
 wall,card(h("Wallpaper Engine"),txt(t(L.steamSubscriptionRequiredVideoPlaysInThe)),
 row(...urls.map(([id,n])=>btn(n,()=>url.value="https://steamcommunity.com/sharedfiles/filedetails/?id="+id))),url,row(btn("Steam",()=>call("workshop",url.value,{action:"open"})),btn(L.applyVideo,()=>wallpaper(url.value)),btn(L.sceneWindow,()=>call("workshop",url.value,{action:"window"})))),
 card(h("Java Edition"),txt(state.path),row(btn(L.copyToNewFolder,async()=>{set(await call("location"));go(10)}),...[8,17,21,25].map(v=>btn("Java "+v,async()=>{set(await call("java",String(v)));go(7)},Download))),txt(t(L.setRamJavaAndWindowSizePer)),
 row(toggle(L.offlineLaunch,"offline"),toggle(L.minimizeOnPlay,"minimize")),label(L.parallelDownloads,range("parallel",1,8,4))),
 card(h(t(L.privacyAndUpdates)),state.discord?row(toggle("Discord","discord"),toggle(L.shareInstanceName,"share")):txt(t(L.discordRequiresBreadDiscordId)),
 toggle(L.checkGithubReleasesOnStartup,"updates"),row(update,btn(L.clearCache,async()=>{if(confirm(t(L.clearVersionsNewsAndInstallerCache)))await call("cache")})),status,small("Bread Launcher · "+state.version)))
 const sections=[...main.querySelectorAll(":scope > section")]
 const tabs=el("div","settingsTabs")
 const groups=[[L.look,Palette],[L.wallpaper,ImageIcon],[L.gameSetup,HardDrive],[L.systemTab,Shield]]
 function activate(which){
   settingsGroup=which
   sections.forEach((section,i)=>section.hidden=[0,1,1,2,3][i]!==which)
   ;[...tabs.children].forEach((a,i)=>a.setAttribute("aria-pressed",String(which===i)))
   main.scrollTop=0
 }
 groups.forEach(([label,icon],i)=>tabs.append(btn(label,()=>activate(i),icon)))
 main.children[0].after(tabs)
 activate(settingsGroup)
}
function skins(){dispose=editor({main,el,row,bar,stack,card,grid,btn,input,select,check,label,txt,small,h,t,toast,call,fail,me,go,refresh})}
async function init(){
 await refresh();apply()
 if(opts.video&&!state.swamp)wallpaper(opts.video).catch(fail)
 await go(0);await call("ready")
 if(opts.updates)call("updates").then(r=>{if(r.newer)toast(t(L.newVersion)+" "+r.tag)}).catch(()=>{})
}
init().catch(fail)
