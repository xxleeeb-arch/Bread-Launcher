import summaries from "./descriptions.ru.json"
import L from "./locales.json"

const cache=new Map()
let engine,release,pending=0
async function start(call){
 await call("ruModel")
 const source="./translator.js"
 const {BatchTranslator}=await import(source)
 return new BatchTranslator({registryUrl:"./ru-model.json",workers:1,batchSize:4,cacheSize:64})
}

function short(text){
 const plain=text.replace(/\s+/g," ").trim()
 const sentence=plain.slice(0,126).match(/^.{30,}?[.!?](?=\s)/)
 if(sentence)return sentence[0]
 if(plain.length<=125)return plain
 return plain.slice(0,122).replace(/\s+\S*$/,"").replace(/[,;:.\s]+$/,"")+"…"
}
export async function russianDescription(node,project,call,t){
 const original=project.description.trim()
 node.lang="ru"
 const local=Object.hasOwn(summaries,project.slug)?summaries[project.slug]:cache.get(original)
 if(local){node.textContent=local;return}
 if(!original){node.textContent=t(L.descriptionMissing);return}
 if(/[а-яё]{3}/i.test(original)){node.textContent=short(original);return}
 node.textContent=t(L.translating)
 node.dataset.language="loading"
 clearTimeout(release)
 pending++
 try{
   engine??=start(call).catch(error=>{engine=null;throw error})
   const translator=await engine
   if(!node.isConnected)return
   const text=original.slice(0,450).replace(/\bFabric\b/g,"FabricMC").replace(/\bForge\b/g,"MinecraftForge")
   let timer,response
   try{
     response=await Promise.race([
       translator.translate({from:"en",to:"ru",text,html:false}),
       new Promise((_,reject)=>{timer=setTimeout(()=>reject(Error("timeout")),25000)})
     ])
   }finally{clearTimeout(timer)}
   const translated=short(response.target.text.replace(/\bFabricMC\b/g,"Fabric").replace(/\bMinecraftForge\b/g,"Forge"))
   if(!/[а-яё]/i.test(translated))throw Error("translation")
   if(cache.size>=400)cache.delete(cache.keys().next().value)
   cache.set(original,translated)
   node.textContent=translated;node.dataset.language="ru"
   node.title=t(L.localTranslation)
 }catch(e){
   node.dataset.language="unavailable"
   node.textContent=t(L.translationFailed)
   const originalButton=document.createElement("button")
   originalButton.className="originalText"
   originalButton.textContent=t(L.showOriginal)
   originalButton.onclick=()=>{node.lang="en";node.textContent=short(original)}
   node.append(" ",originalButton)
 }finally{
   if(!--pending)release=setTimeout(async()=>{
     const old=engine
     engine=null
     if(old)await (await old).delete()
   },30000)
 }
}
