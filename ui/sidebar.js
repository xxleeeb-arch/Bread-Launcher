import L from "./locales.json"

// Keep the user's width even when the window temporarily becomes too narrow.
export function sidebar(rail,preferences,persist,t){
  const grip=document.createElement("div")
  grip.id="divider"
  grip.tabIndex=0
  grip.setAttribute("role","separator")
  grip.setAttribute("aria-orientation","vertical")
  rail.id="navigation"
  grip.setAttribute("aria-controls",rail.id)
  rail.after(grip)
  let drag=null
  const minimum=64
  const maximum=()=>Math.min(360,Math.max(minimum,innerWidth-470))
  const defaultWidth=()=>innerWidth<840?minimum:innerWidth<1000?174:194
  const clamp=n=>Math.round(Math.min(maximum(),Math.max(minimum,n)))
  function render(value=preferences().sidebar??defaultWidth()){
    const width=clamp(value)
    const compact=width<158
    document.documentElement.style.setProperty("--rail",width+"px")
    rail.classList.toggle("compact",compact)
    grip.setAttribute("aria-label",t(L.sidebar))
    grip.title=t(L.sidebarHint)
    grip.setAttribute("aria-valuemin",minimum)
    grip.setAttribute("aria-valuemax",maximum())
    grip.setAttribute("aria-valuenow",width)
    grip.setAttribute("aria-valuetext",width+" px"+(compact?" · "+t(L.iconsOnly):""))
  }
  function commit(width){
    if(width==null)delete preferences().sidebar
    else preferences().sidebar=clamp(width)
    render()
    persist()
  }
  function finish(cancel=false){
    if(!drag)return
    const {id,origin}=drag
    drag=null
    document.body.classList.remove("resizing")
    if(grip.hasPointerCapture(id))grip.releasePointerCapture(id)
    if(cancel||rail.offsetWidth===origin)render()
    else commit(rail.offsetWidth)
  }
  grip.onpointerdown=e=>{
    if(!e.isPrimary||e.button!==0||drag)return
    drag={x:e.clientX,id:e.pointerId,origin:rail.offsetWidth}
    grip.setPointerCapture(e.pointerId)
    document.body.classList.add("resizing")
  }
  grip.onpointermove=e=>{
    if(e.pointerId===drag?.id)render(drag.origin+e.clientX-drag.x)
  }
  grip.onpointerup=e=>{if(e.pointerId===drag?.id)finish()}
  grip.onlostpointercapture=grip.onpointercancel=()=>finish(true)
  grip.ondblclick=()=>commit(null)
  grip.onkeydown=e=>{
    if(drag)return
    if(e.key==="Home")commit(minimum)
    else if(e.key==="End")commit(maximum())
    else if(e.key==="Enter")commit(null)
    else if(["ArrowLeft","ArrowRight"].includes(e.key))commit(rail.offsetWidth+(e.key==="ArrowRight"?1:-1)*(e.shiftKey?32:8))
    else return
    e.preventDefault()
  }
  document.addEventListener("keydown",e=>{if(e.key==="Escape")finish(true)})
  window.addEventListener("resize",()=>{finish(true);render()})
  window.addEventListener("blur",()=>finish(true))
  return ()=>{if(!drag)render()}
}
