import React from "react"
import {createRoot} from "react-dom/client"
import Glass from "liquid-glass-react"
const root=createRoot(document.querySelector("main")),next=()=>new Promise(requestAnimationFrame)
window.onerror=e=>chrome.webview.postMessage("Error: "+e)
async function bench(){
 const report=[]
 for(const mode of ["solid","css","react"]){
   let child=<div style={{width:710,padding:12}}>Bread Launcher · Java Edition</div>
   root.render(mode==="react"?<Glass displacementScale={38} blurAmount={.1}>{child}</Glass>:<div style={{...mode==="css"?{backdropFilter:"blur(18px) saturate(1.28)",background:"#251f1bc2"}:{background:"#251f1b"},padding:20,borderRadius:24}}>{child}</div>)
   for(let i=0;i<35;i++)await next()
   let t=await next(),times=[]
   for(let i=0;i<180;i++){
     const x=innerWidth/2+310*Math.sin(i/15)
     document.elementFromPoint(x,innerHeight/2)?.dispatchEvent(new MouseEvent("mousemove",{clientX:x,clientY:innerHeight/2,bubbles:true}))
     document.body.style.backgroundPosition=(i/1.8)+"% 50%"
     let n=await next();times.push(n-t);t=n
   }
   report.push({mode,raf:Math.round(180000/times.reduce((a,b)=>a+b)),p95:times.sort((a,b)=>a-b)[170].toFixed(2),nodes:document.querySelectorAll("*").length})
 }
 chrome.webview.postMessage("Glass: "+JSON.stringify(report))
}
bench().catch(e=>chrome.webview.postMessage(String(e)))
