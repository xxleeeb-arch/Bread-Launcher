import React from "react"
import {createRoot} from "react-dom/client"
import LiquidGlass from "liquid-glass-react"

// The lens is decorative. Controls, keyboard focus and hit testing stay native.
const mounted=new Map()
const still={x:0,y:0}
const reduced=matchMedia("(prefers-reduced-motion:reduce)")
let frame
function draw(node){
 const entry=mounted.get(node)
 if(!entry)return
 const {root,slot,container}=entry
 const w=slot.clientWidth,h=slot.clientHeight
 if(!w||!h)return
 const k=Number(document.body.style.getPropertyValue("--lens-strength"))
 const pause=reduced.matches||document.body.matches(".still,.reduce")
 const radius=parseFloat(getComputedStyle(node).borderRadius)||14
 const key=[w,h,k,pause,radius].join("/")
 if(key===entry.key)return
 entry.key=key
 root.render(<LiquidGlass key={w+"x"+h} className="optics" mode="standard"
   padding="0" cornerRadius={radius} style={{position:"absolute",width:w,height:h}}
   displacementScale={k*125} saturation={100+85*k} blurAmount={k*.035}
   aberrationIntensity={k*2.4} elasticity={pause?0:.18} mouseContainer={container}
   globalMousePos={pause?still:undefined} mouseOffset={pause?still:undefined}>
   <div style={{width:w,height:h}}/>
 </LiquidGlass>)
}
const resize=new ResizeObserver(entries=>entries.forEach(e=>draw(e.target)))
export function refreshGlass(){
 cancelAnimationFrame(frame)
 frame=requestAnimationFrame(()=>{
   const targets=document.body.matches(".liquid:not(.low)")?
      [...document.querySelectorAll(".activeMarker,.instanceChoice,.identity,.wallButton,.material,.ramBox,.queueCard,main:not([data-view='10']) > .card:not(.form):first-of-type")].filter(n=>n.offsetWidth).slice(0,4):[]
   for(const [node,{root,slot}] of mounted){
     if(targets.includes(node)&&slot.isConnected)continue
     resize.unobserve(node);root.unmount();slot.remove();node.classList.remove("lensHost");mounted.delete(node)
   }
   for(const node of targets){
     if(!mounted.has(node)){
       const slot=document.createElement("div")
       slot.className="lensSlot";slot.setAttribute("aria-hidden","true")
       node.classList.add("lensHost");node.prepend(slot)
       mounted.set(node,{root:createRoot(slot),slot,container:{current:node}})
       resize.observe(node)
     }
     draw(node)
   }
 })
}
reduced.addEventListener("change",refreshGlass)
new MutationObserver(refreshGlass).observe(document.querySelector("main"),{childList:true})
