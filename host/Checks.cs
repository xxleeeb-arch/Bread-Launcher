using Microsoft.Web.WebView2.Core;
static class Checks {
 public static async Task Run(){
    var temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
    foreach(var bad in new[]{"../bad","C:/root","x\\y","a/../b","x:y","aux","a//b","a./b"}){
       try{Safe(temp,bad);throw new Exception("Path accepted");}catch(InvalidDataException){}
    }
    var preferences=Preferences.Normalize(new JsonObject{["dark"]=false,["animations"]=false,["parallel"]=100,["color"]="file:///local",["token"]="test"});
    Check(preferences.S("theme")=="light"&&preferences.S("motion")=="off"&&preferences.S("parallel")=="8"&&
          preferences["color"]==null&&preferences["token"]==null);
    var b=new Build(Guid.NewGuid().ToString("N"),"Тест","1.21.1","vanilla","",2048,960,640,"","");
    var library=await Core<Library>("change",new{action="create",item=b,library=new Library([],""),available=4096});
    Check(library.items.Single()==b&&library.selected==b.id);
    var plan=await Core<string[]>("plan",b,"21");Check(plan.SequenceEqual(new[]{"1.21.1","21"}));
    Check(!Bread.Clean("accessToken: sample-test-key").Contains("sample-test-key"));
    var removed=await Core<Library>("change",new{action="delete",item=b,library,available=4096});Check(removed.items.Length==0);
    using var signing=RSA.Create(2048);
    var key=signing.ExportSubjectPublicKeyInfoPem();
    var payload=Encoding.UTF8.GetBytes("Bread Launcher update test");
    var sig=signing.SignData(payload,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
    Check(Bread.ValidSignature(new MemoryStream(payload),sig,key),"signature");
    Check(!Bread.ValidSignature(new MemoryStream(payload),sig,null),"signature");
    payload[0]^=1;
    Check(!Bread.ValidSignature(new MemoryStream(payload),sig,key),"signature");
    Bread.TestStableSelection();
    Bread.CheckOfficial(temp,b);
    Directory.Delete(temp);
 }
}
partial class Bread {
 internal static void TestStableSelection(){
    var releases=JsonNode.Parse("""
    [
      {"id":"older","version_type":"release","status":"listed","date_published":"2025-01-01","files":[{}]},
      {"id":"beta","version_type":"beta","status":"listed","date_published":"2026-05-01","files":[{}]},
      {"id":"preview","version_type":"release","status":"listed","version_number":"1.8.14-beta.1+1.21.1","date_published":"2026-05-02","files":[{}]},
      {"id":"newer","version_type":"release","status":"listed","version_number":"1.8.8+1.21.1","date_published":"2026-02-01","files":[{}]},
      {"id":"hidden","version_type":"release","status":"archived","date_published":"2026-06-01","files":[{}]}
    ]
    """).AsArray();
    Check(NewestStable(releases,false).S("id")=="newer","stable");
    Check(NewestStable(releases.Skip(1).Take(2),false)==null,"preview");
    var curse=JsonNode.Parse("""
    [
      {"id":1,"releaseType":1,"fileDate":"2025-02-02","isAvailable":true},
      {"id":2,"releaseType":2,"fileDate":"2026-01-02","isAvailable":true},
      {"id":3,"releaseType":1,"fileDate":"2026-02-01","isAvailable":false},
      {"id":4,"releaseType":1,"fileDate":"2026-02-02","isAvailable":true,"displayName":"Test RC2"}
    ]
    """).AsArray();
    Check(NewestStable(curse,true).S("id")=="1","stable");
 }
 async Task SelfTest(){
    if(!Environment.GetCommandLineArgs().Contains("--smoke")){Presence(null);return;}
    var report=new List<string>{"Ready "+clock.ElapsedMilliseconds+" ms",web.CoreWebView2.Environment.BrowserVersionString};
    async Task<string> Js(string js)=>await web.CoreWebView2.ExecuteScriptAsync(js);
    async Task Capture(string name){
       await Task.Delay(750);
       report.Add(name+" "+await Js("JSON.stringify([innerWidth,innerHeight,document.body.innerText.slice(0,200),document.querySelector('main').scrollWidth,document.querySelector('main').clientWidth])"));
       using var f=new MemoryStream();
       await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
       var image=Path.Combine(Environment.CurrentDirectory,name+".png");
       for(int i=0;;i++){
          try{File.WriteAllBytes(image,f.ToArray());break;}
          catch(IOException)when(i<4){await Task.Delay(180);}
       }
    }
    try{
       if(Environment.GetCommandLineArgs().Contains("--quick")){
          try{
             if(lib.items.Length==0){
                var build=new Build("","Fabric 1.21.1","1.21.1","fabric","0.20.1",2048,1024,640,"","");
                await Change("create",new JsonObject{["item"]=JsonSerializer.SerializeToNode(build)});
                web.CoreWebView2.Reload();return;
             }
             async Task Until(string js,int ticks=150){
                for(int i=0;i<ticks;i++){if(await Js(js)=="true")return;await Task.Delay(200);}
                throw new Exception("Timed out "+js+" "+await Js("document.querySelector('main').innerText.slice(0,450)"));
             }
             await Js("document.querySelector('[data-route=\"2\"]').click()");
             await Until("!!document.querySelector('.quickInstall')");
             for(int i=0;i<50&&await Js("[...document.querySelectorAll('.projectHeading img')].slice(0,6).every(i=>i.complete&&i.naturalWidth>0)")!="true";i++)await Task.Delay(200);
             await Capture("catalog");
             Check(await Js("document.querySelector('[data-project=P7dR8mSH]').closest('.projectCard').querySelector('p').textContent.includes('Библиотека')")=="true","catalogTranslation");
             if(Environment.GetCommandLineArgs().Contains("--translate")){
                await Js("const tr=document.querySelector('main input[type=search]');tr.value='sophisticated backpacks';tr.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter'}))");
                await Until("!!document.querySelector('.projectDescription[data-language]')",200);
                await Until("!!document.querySelector('.projectDescription[data-language=ru],.projectDescription[data-language=unavailable]')",1800);
                await Capture("translated");
                Check(await Js("!!document.querySelector('.projectDescription[data-language=ru]')")=="true","automaticTranslation");
                report.Add("local translation passed");
             }
             await Js("const search=document.querySelector('main input[type=search]');search.value='LambDynamicLights';search.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter'}))");
             await Until("!!document.querySelector('[data-project=yBW8D80W]')");
             await Js("document.querySelector('[data-project=yBW8D80W]').click()");
             await Until("!!document.querySelector('.installedBadge,.projectCard small:not([hidden])')",1800);
             await Capture("quick-installed");
             var index=JsonNode.Parse(File.ReadAllText(Path.Combine(Folder(Current),".bread-content.json")));
             foreach(var id in new[]{"yBW8D80W","P7dR8mSH"}){
                var path=index[id].S("path");Check(path.StartsWith("mods/")&&File.Exists(Safe(Folder(Current),path)),id);
                report.Add("installed "+path);
             }
             Check(await Js("!!document.querySelector('.installedBadge')")=="true","badge");
             report.Add("quick install and required dependency passed");
             await Js("document.querySelector('[data-route=\"8\"]').click()");
             await Task.Delay(1500);
             await Capture("account-link");
          }catch(Exception ex){report.Add(ex.ToString());Environment.ExitCode=1;}
          File.WriteAllLines("catalog-check.log",report);Close();return;
       }
       if(Environment.GetCommandLineArgs().Contains("--rail-check")){
         var w=await Js("document.querySelector('aside').offsetWidth");
         Check(w=="246"&&Preferences.Load().S("sidebar")==w,"reload");
         report.Add("rail restored at "+w);
         await Js("document.querySelector('#divider').dispatchEvent(new MouseEvent('dblclick'))");
         await Task.Delay(350);
         Check(Preferences.Load().S("sidebar")=="","reset");
         report.Add("rail restored + reset");
         File.WriteAllLines("rail.log",report);
         Close();return;
       }
       foreach(var scale in new[]{1.0,1.25,1.5}){
         web.ZoomFactor=scale;await Capture("home"+(int)(scale*100));
       }
       web.ZoomFactor=1;
       await Task.Delay(450);
       await Js("window.railEvents=[];for(let ev of ['pointerdown','pointermove','pointerup','pointercancel','lostpointercapture'])document.addEventListener(ev,e=>railEvents.push([e.type,e.clientX,e.target.id,e.buttons]),true)");
       async Task Mouse(string type,int x,int pressed){
          var body=JsonSerializer.Serialize(new{type,x,y=208,button="left",buttons=pressed,clickCount=1});
          await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",body);
       }
       async Task Drag(int to){
          var from=int.Parse(await Js("document.querySelector('aside').offsetWidth"));
          await Mouse("mouseMoved",from,0);
          await Mouse("mousePressed",from,1);
          await Mouse("mouseMoved",(from+to)/2,1);await Mouse("mouseMoved",to,1);
          await Mouse("mouseReleased",to,0);
          await Task.Delay(320);
          var actual=await Js("document.querySelector('aside').offsetWidth");
          var restored=Preferences.Load().S("sidebar");
          report.Add($"rail target={to} actual={actual} disk={restored}");
          if(actual!=to.ToString())report.Add("rail events "+await Js("JSON.stringify([railEvents,document.elementFromPoint(194,208).id,document.querySelector('#divider').getBoundingClientRect()])"));
          Check(actual==to.ToString()&&restored==actual,"sidebar");
       }
       await Drag(276);await Capture("wide");
       await Drag(72);await Capture("compact");
       await Js("document.querySelector('#divider').focus()");
       await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"ArrowRight\",\"code\":\"ArrowRight\",\"windowsVirtualKeyCode\":39}");
       await Task.Delay(240);
       Check(Preferences.Load().S("sidebar")=="80","keyboard");
       await Js("document.querySelector('#divider').dispatchEvent(new MouseEvent('dblclick'))");
       await Task.Delay(300);
       Check(Preferences.Load().S("sidebar")=="","reset");
       report.Add("rail keyboard + reset passed");
       await Js("document.querySelector('.launch').click()");
       for(int i=0;i<32&&await Js("!!document.querySelector('main input')")!="true";i++)await Task.Delay(250);
       report.Add("launch form "+await Js("document.querySelector('main input')?.value"));
       await Capture("create");
       Check(await Js("""
         (()=>{
           const r=document.querySelector('.ramBox input[type=range]'),n=document.querySelector('.ramExact input')
           if(!r||!n)return false
           r.value=2;r.dispatchEvent(new Event('input'))
           if(n.value!=='2048')return false
           document.querySelectorAll('.ramTicks button')[1].click()
           if(n.value!=='1024'||r.value!=='1')return false
           n.value=1536;n.dispatchEvent(new Event('input'))
           return n.value==='1536'&&document.querySelector('.ramBox output').value.includes('1')
         })()
         """)=="true","memory");
       report.Add("RAM slider, presets and custom input passed");
       await Mouse("mouseMoved",505,0);
       foreach(var route in new[]{10,3,1,2,7,8,6,0}){
         await Js($"document.querySelector('[data-route=\"{route}\"]').click()");
         if(route==3)await Task.Delay(1300);
         if(route==10){
           await Js("document.querySelector('[data-theme=light]').click();document.querySelector('[data-material=off]').click()");
           await Capture("light");
           report.Add("light + solid "+await Js("document.body.className"));
           await Js("document.querySelector('[data-theme=dark]').click();document.querySelector('[data-material=basic]').click()");
           await Task.Delay(350);
           Check(await Js("document.body.matches('.glass:not(.liquid)')&&!document.querySelector('.glass__warp')")=="true","basic");
           await Js("document.querySelector('[data-material=liquid]').click()");
           await Task.Delay(420);
           Check(await Js("!!document.querySelector('.material .glass__warp')")=="true","liquid");
           Check(await Js("Math.abs(document.querySelector('.activeMarker').getBoundingClientRect().top-document.querySelector('aside .on').getBoundingClientRect().top)<2")=="true","marker");
           report.Add("glass off, basic, liquid and moving marker passed");
         }
         if(route==10){
           await Js("document.querySelectorAll('.settingsTabs button')[1].click()");
           await Capture("background");
           await Js("document.querySelectorAll('.settingsTabs button')[0].click()");
         }
         if(route==8){
            await Js("if(document.querySelector('main details'))document.querySelector('main details').open=true");
            await Task.Delay(1800);
         }
         if(route==7){
            var fixture=new Job("smoke","Vanilla","running");
            Send(new{queue=new[]{fixture}});
            Send(new{progress=new{id=fixture.id,stage="assets",files=1476,count=5489,bytes=59220481,speed=1308500,retries=0}});
            await Capture("downloading");
            Check(await Js("document.querySelector('#progress').value===1476&&document.querySelector('#progress').max===5489&&document.querySelector('#speed').textContent.includes('1476 / 5489')&&document.querySelector('#percent').textContent==='26%'")=="true","progress");
            Send(new{queue=new[]{fixture with{status="error"}}});
            Send(new{jobError=new{id=fixture.id,reason="timeout"}});
            await Task.Delay(250);
            Check(await Js("!document.querySelector('#progress')&&document.querySelector('main').innerText.includes('Время ожидания')")=="true","timeout");
            Send(new{queue=Jobs});
            report.Add("download counts, percent and timeout passed");
         }
         if(route==6)await Task.Delay(1100);
         await Capture("page"+route);
         if(route==3){
           report.Add(await Js("JSON.stringify([...document.querySelectorAll('canvas')].map(c=>[c.width,c.height]))"));
           await Js("document.querySelector('.viewer')?.parentElement.querySelectorAll('select')[1] && (()=>{let s=document.querySelector('.viewer').parentElement.querySelectorAll('select')[1];s.value='2';s.dispatchEvent(new Event('change'))})()");
           await Capture("walking");
           await Js("""
           (async()=>{
              const canv=document.querySelector(".board canvas"),view=document.querySelector(".viewer")
              const b=document.querySelector(".tools").querySelectorAll("button")
              const pick=(s,v)=>{s.value=v;s.dispatchEvent(new Event('change'))}
              const button=n=>[...document.querySelectorAll("main button")].find(b=>b.innerText.includes(n))
              const sleep=()=>new Promise(r=>setTimeout(r,140))
              const test=(cond,key)=>{if(!cond)throw Error(key)}
              const send=window.chrome.webview.postMessage.bind(window.chrome.webview)
              let png
              window.chrome.webview.postMessage=m=>{
                if(m.op==='png'){png=m.value;window.chrome.webview.dispatchEvent(new MessageEvent('message',{data:{seq:m.seq,value:true}}));return}
                send(m)
              }
              async function imp(url){
                const click=HTMLInputElement.prototype.click
                const data=new DataTransfer()
                data.items.add(new File([await (await fetch(url)).blob()],'test.png',{type:'image/png'}))
                HTMLInputElement.prototype.click=function(){this.files=data.files;this.onchange()}
                button('Импорт').click();HTMLInputElement.prototype.click=click;await sleep()
              }
              const src=document.createElement('canvas');src.width=64;src.height=32;src.getContext('2d').fillRect(8,8,2,2)
              const read=async()=>{button('Экспорт').click();await sleep();return png}
              const url=src.toDataURL();await imp(url);test(await read()===url,'legacy')
              const selectors=document.querySelectorAll('.editor select')
              pick(selectors[2],'slim')
              const rect=canv.getBoundingClientRect()
              const point=(x,y)=>{const a={clientX:rect.left+(x+.5)*rect.width/64,clientY:rect.top+(y+.5)*rect.height/64,pointerId:100}
                 canv.setPointerCapture=()=>{};canv.onpointerdown(a);canv.onlostpointercapture()}
              point(10,10);const first=await read();test(first!==url,'paint')
              b[4].click();await sleep();test(await read()===url,'undo')
              b[5].click();await sleep();test(await read()===first,'redo')
              pick(selectors[0],"outer");point(41,9)
              const final=await read();test(final!==first,'outer')
              await imp(final);test(await read()===final,'roundtrip')
              const im=new Image();im.src=final;await im.decode();src.height=64
              const ctx=src.getContext('2d');ctx.drawImage(im,0,0)
              test(ctx.getImageData(41,9,1,1).data[3]===255&&ctx.getImageData(40,8,1,1).data[3]===0,'alpha')
              test(JSON.parse(localStorage.draft).skin===final,'draft')
              button('Сохранить').click()
              for(let i=0;i<20&&!JSON.parse(localStorage.draft).id;i++)await sleep()
              const id=JSON.parse(localStorage.draft).id
              const readSaved=await new Promise((ok,no)=>{
                const req=indexedDB.open('BreadSkins')
                req.onsuccess=()=>{const r=req.result.transaction('skins').objectStore('skins').get(id);r.onsuccess=()=>ok(r.result);r.onerror=no}
                req.onerror=no
              })
              test(readSaved.skin===final&&readSaved.model==='slim','save')
              pick(selectors[0],"base");pick(selectors[2],"default");pick(selectors[3],"0")
              await sleep()
              const paint3d=document.querySelectorAll('.editor .card')[1].querySelector('input[type=checkbox]')
              paint3d.click()
              const surface=view.querySelector('canvas'),vrect=surface.getBoundingClientRect()
              const pos={clientX:vrect.left+vrect.width/2,clientY:vrect.top+vrect.height/2,pointerId:102,button:0,bubbles:true}
              surface.dispatchEvent(new PointerEvent("pointerdown",pos));surface.dispatchEvent(new PointerEvent("pointerup",pos))
              await sleep();const changed=await read();test(changed!==final,'raycast')
              im.src=changed;await im.decode();ctx.clearRect(0,0,64,64);ctx.drawImage(im,0,0)
              const chest=ctx.getImageData(20,20,8,12).data
              test(chest.some((v,i)=>i%4===3&&v===255),'chest UV')
              b[4].click();await sleep();test(await read()===final,'3d undo')
              window.confirm=()=>false
              document.querySelector('[data-route="0"]').click()
              test(canv.isConnected,'warn unsaved')
              window.confirm=()=>true
              window.skinTest='passed'
           })().catch(e=>window.skinTest=String(e))
           """.Replace("await (await fetch(url)).blob()","Uint8Array.from(atob(url.split(',')[1]),c=>c.charCodeAt(0))"));
           for(var trial=0;trial<40&&await Js("window.skinTest??null")=="null";trial++)await Task.Delay(200);
           var result=await Js("window.skinTest");report.Add("skins "+result);
           if(result!="\"passed\"")Environment.ExitCode=1;
           await Js("window.confirm=()=>true;localStorage.clear()");
         }
       }
       await Js("window.framesTest=[];requestAnimationFrame(function f(t){framesTest.push(t);if(framesTest.length<121){document.querySelector('.launch')?.classList.toggle('on');requestAnimationFrame(f)}})");
       await Task.Delay(3000);report.Add("frames "+await Js("[framesTest.length,framesTest.at(-1)-framesTest[0]]"));
       foreach(var p in web.CoreWebView2.Environment.GetProcessInfos()){
          try{report.Add(p.Kind+" KB "+Process.GetProcessById(p.ProcessId).WorkingSet64/1024);}catch{}
       }
       report.Add("host KB "+Process.GetCurrentProcess().WorkingSet64/1024);
       if(Environment.GetCommandLineArgs().Contains("--rail-save"))await Drag(246);
    }catch(Exception e){report.Add(e.ToString());Environment.ExitCode=1;}
    File.WriteAllLines("smoke.log",report);dirty=false;Close();
 }
}


partial class Bread {
 async Task Integration(){
    void Ok(string name)=>File.AppendAllText(Environment.GetCommandLineArgs().Contains("--packs")?"packs.log":"integration.log",DateTime.Now.ToString("T")+" "+name+"\n");
    settings["parallel"]=8;
    var game="1.21.1";
    if(Environment.GetCommandLineArgs().Contains("--progress")){
       var b=lib.items.FirstOrDefault(x=>x.game=="26.4"&&x.loader=="fabric");
       if(b==null){
          var item=new Build("","Progress","26.4","fabric","0.20.1",4096,1280,720,"","");
          await Change("create",new JsonObject{["item"]=JsonSerializer.SerializeToNode(item)});
          b=Current;
          var source=lib.items.FirstOrDefault(x=>x.game=="26.4.1"&&x.loader=="vanilla");
          if(source!=null)await CopyTree(Path.Combine(Folder(source),"assets"),Path.Combine(Folder(b),"assets"));
       }
       int done=0,total=0,samples=0;long received=0;
       AssetSample=(n,count,bytes)=>{
          Check(n>=done&&n<=count&&bytes>=received&&(total==0||total==count),"progress");
          done=n;total=count;received=bytes;samples++;
          if(samples<5||n==count)Ok($"files {done}/{total} network {bytes} bytes");
       };
       await Game(b,false,"");
       Check(samples>=2&&done>128&&done==total&&File.Exists(Path.Combine(Folder(b),".prepared.json")),"install");
       Ok($"progress passed {samples} samples {b.game} {b.loader} {b.build}");
       return;
    }
    if(Environment.GetCommandLineArgs().Contains("--versions")){
       var versions=(await Manifest()).A("versions");
       var sources=new Dictionary<string,Build>();
       foreach(var channel in new[]{"release","snapshot","old_alpha","old_beta"}){
          if(Environment.GetCommandLineArgs().Any(x=>x.StartsWith("--only-"))&&!Environment.GetCommandLineArgs().Contains("--only-"+channel))continue;
          var id=versions.First(x=>x.S("type")==channel).S("id");
          try{
             var b=lib.items.FirstOrDefault(x=>x.game==id&&x.loader=="vanilla");
             if(b==null){
                var item=new Build("",channel,id,"vanilla","",2048,1024,640,"","");
                await Change("create",new JsonObject{["item"]=JsonSerializer.SerializeToNode(item)});
                b=Current;
             }
             var era=channel.StartsWith("old_")?"legacy":"modern";
             var source=sources.GetValueOrDefault(era);
             if(source==null&&era=="modern")source=lib.items.FirstOrDefault(x=>x.game==game&&x.loader=="vanilla");
             if(source!=null&&source.id!=b.id)
                foreach(var sub in new[]{"libraries","assets"}){
                    var dir=Path.Combine(Folder(b),sub);
                    if(!Directory.Exists(dir))await CopyTree(Path.Combine(Folder(source),sub),dir);
                }
             Ok("install "+channel+" "+id);await Game(b,false,"");Check(File.Exists(Path.Combine(Folder(b),".prepared.json")));
             Ok(channel+" "+id+" installed");sources[era]=b;
          }catch(Exception e){Ok(id+" failed "+Clean(e.ToString()));Environment.ExitCode=1;}
       }
       return;
    }
    if(Environment.GetCommandLineArgs().Contains("--loaders")){
       var vanillaTest=lib.items.First(x=>x.loader=="vanilla"&&x.game==game);
       Check(File.Exists(Path.Combine(Folder(vanillaTest),".prepared.json")),"offline");
       foreach(var name in new[]{"fabric","neoforge","forge","java25"}){
          if(Environment.GetCommandLineArgs().Any(x=>x.StartsWith("--only-"))&&!Environment.GetCommandLineArgs().Contains("--only-"+name))continue;
          try{
             if(name=="java25"){
                Ok("install Java 25");await CheckJava(vanillaTest,25,default);Ok("Java 25 verified");continue;
             }
             var b=lib.items.First(x=>x.loader==name&&x.game==game&&x.name==name);
             foreach(var sub in new[]{"libraries","assets","versions"}){
               var to=Path.Combine(Folder(b),sub);
               if(!Directory.Exists(to))await CopyTree(Path.Combine(Folder(vanillaTest),sub),to);
             }
             Ok("install "+b.loader+" "+b.build);
             await Game(b,false,"");Check(File.Exists(Path.Combine(Folder(b),".prepared.json")));
             Ok(b.loader+" installed");
          }catch(Exception e){Ok(name+" failed "+Clean(e.ToString()));Environment.ExitCode=1;}
       }
       return;
    }
    if(Environment.GetCommandLineArgs().Contains("--packs")){
       var missing=new Job(Guid.NewGuid().ToString("N"),"interrupted","running");
       var before=Jobs;
       var entries=before.Append(missing).ToList();
       Save("queue.json",entries);
       using var restarted=new Bread();await restarted.RecoverJobs();
       Check(restarted.Jobs.Last().status=="paused");
       Save("queue.json",before);
       Ok("interrupted queue restored as paused");
    }
    foreach(string loader in new[]{"vanilla","forge","neoforge","fabric"}){
       var version=loader=="vanilla"?"":(await Loaders(game,loader)).First();
       var b=new Build("",loader,game,loader,version,2048,1024,640,"","");
       var existing=lib.items.FirstOrDefault(x=>x.loader==loader);
       if(existing==null)await Change("create",new JsonObject{["item"]=JsonSerializer.SerializeToNode(b)});
       else Commit(await Mutate("select",existing));
       Ok(loader+" "+version);
    }
    await Backup(Current);
    var test=Path.Combine(Folder(Current),"test.txt");File.WriteAllText(test,"test");await Restore(Current);Check(!File.Exists(test));
    Ok("backup + restore");
    if(Environment.GetCommandLineArgs().Contains("--packs")){
       var task=Game(Current,false,"");
       await Task.Delay(150);
       await QueueControl("paused",Current.id);
       try{await task;throw new Exception("pause missed");}catch(OperationCanceledException){}
       Check(Jobs.Any(j=>j.id==Current.id&&j.status=="paused"));
       await QueueControl("cancel",Current.id);
       Check(!Jobs.Any(j=>j.id==Current.id));Ok("pause and cancel");
    }
    var q=JsonNode.Parse("""{"value":"fabric-api","source":"mod","type":"mod","sort":"downloads","page":0}""");
    var results=JsonSerializer.SerializeToNode(await Catalog("search",q));Check(results.AsArray().Count>0);
    q["value"]="P7dR8mSH";q["project"]="P7dR8mSH";
    var files=JsonSerializer.SerializeToNode(await Catalog("files",q));q["value"]=files["files"][0].S("id");
    await Catalog("content",q);Ok("Modrinth "+q.S("value"));
    var fabric=Current;
    var exportPath=FileAt("export.mrpack");
    var index=JsonNode.Parse(File.ReadAllText(Path.Combine(Folder(fabric),".bread-content.json"))).AsObject();
    await ExportPack(fabric,index,exportPath);
    using(var z=ZipFile.Open(exportPath,ZipArchiveMode.Update)){
       Check(z.Entries.Count==1);
       using var stream=z.CreateEntry("overrides/config/bread-test.txt").Open();stream.Write("test"u8);
    }
    await Preview(exportPath);await ImportPack();
    Check(Current.loader=="fabric"&&Current.build==fabric.build&&Directory.GetFiles(Path.Combine(Folder(Current),"mods"),"*.jar").Length==1);
    Check(File.ReadAllText(Path.Combine(Folder(Current),"config","bread-test.txt"))=="test");
    Ok("mrpack export/preview/reimport + overrides");
    using(var z=ZipFile.Open(exportPath,ZipArchiveMode.Update)){z.CreateEntry("overrides/../../evil.txt");}
    try{await Preview(exportPath);throw new Exception("accepted traversal");}catch(InvalidDataException){}
    Check(!File.Exists(FileAt("evil.txt")));Ok("unsafe archive refused");
    if(Environment.GetCommandLineArgs().Contains("--packs"))return;
    var vanilla=lib.items.First(x=>x.loader=="vanilla");Commit(await Mutate("select",vanilla));
    Ok("install "+game);await Game(vanilla,false,"");Ok("vanilla installed");
 }
}
