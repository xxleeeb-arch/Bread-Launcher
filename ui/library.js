// Store each PNG separately so saving one item does not rewrite the entire library.
let opened
async function database(){
  if(!opened)opened=new Promise((resolve,reject)=>{
    const req=indexedDB.open("BreadSkins",1)
    req.onupgradeneeded=()=>req.result.createObjectStore("skins",{keyPath:"id",autoIncrement:true})
    req.onerror=()=>reject(req.error)
    req.onsuccess=()=>resolve(req.result)
  })
  return opened
}
async function run(mode,action){
  const db=await database()
  return new Promise((resolve,reject)=>{
    const tx=db.transaction("skins",mode)
    const result=action(tx.objectStore("skins"))
    tx.oncomplete=()=>resolve(result?.result)
    tx.onabort=()=>reject(tx.error)
    tx.onerror=()=>reject(tx.error)
  })
}
export async function savedSkins(){
  const old=localStorage.getItem("library")
  if(old){
    const records=JSON.parse(old)
    await run("readwrite",store=>{for(const r of records.reverse())store.add(r)})
    localStorage.removeItem("library")
  }
  return (await run("readonly",store=>store.getAll())).reverse()
}
export const saveSkin=v=>run("readwrite",store=>store.add(v))
export const deleteSkin=id=>run("readwrite",store=>store.delete(id))
