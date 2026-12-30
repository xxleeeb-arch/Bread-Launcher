using Microsoft.Web.WebView2.Core;
static class Checks {
 public static async Task Run(){
    var temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
    foreach(var bad in new[]{"../bad","C:/root","x\\y","a/../b","x:y","aux","a//b","a./b"}){
       try{Safe(temp,bad);throw new Exception("Path accepted");}catch(InvalidDataException){}
    }
    var b=new Build(Guid.NewGuid().ToString("N"),"Тест","1.21.1","vanilla","",2048,960,640,"","");
    var library=await Core<Library>("change",new{action="create",item=b,library=new Library([],""),available=4096});
    Check(library.items.Single()==b&&library.selected==b.id);
    var plan=await Core<string[]>("plan",b,"21");Check(plan.SequenceEqual(new[]{"1.21.1","21"}));
    Check(!Bread.Clean("accessToken: sample-test-key").Contains("sample-test-key"));
    var removed=await Core<Library>("change",new{action="delete",item=b,library,available=4096});Check(removed.items.Length==0);
    File.WriteAllText(Path.Combine(Environment.CurrentDirectory,"checks.log"),"OK");
 }
}
partial class Bread {
 async Task SelfTest(){
    if(!Environment.GetCommandLineArgs().Contains("--smoke")){Presence(null);return;}
    var report=new List<string>{"Ready "+clock.ElapsedMilliseconds+" ms",web.CoreWebView2.Environment.BrowserVersionString};
    async Task<string> Js(string js)=>await web.CoreWebView2.ExecuteScriptAsync(js);
    async Task Capture(string name){
       await Task.Delay(750);
       report.Add(name+" "+await Js("JSON.stringify([innerWidth,innerHeight,document.body.innerText.slice(0,200),document.querySelector('main').scrollWidth,document.querySelector('main').clientWidth])"));
       using var f=File.Create(Path.Combine(Environment.CurrentDirectory,name+".png"));
       await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
    }
    try{
       foreach(var scale in new[]{1.0,1.25,1.5}){
         web.ZoomFactor=scale;await Capture("home"+(int)(scale*100));
       }
       web.ZoomFactor=1;
       foreach(var route in new[]{10,3,1,2,7,0}){
         await Js($"document.querySelector('[data-route=\"{route}\"]').click()");
         if(route==3)await Task.Delay(1300);
         await Capture("page"+route);
         if(route==3){
           report.Add(await Js("JSON.stringify([...document.querySelectorAll('canvas')].map(c=>[c.width,c.height]))"));
           await Js("document.querySelector('.viewer')?.parentElement.querySelectorAll('select')[1] && (()=>{let s=document.querySelector('.viewer').parentElement.querySelectorAll('select')[1];s.value='2';s.dispatchEvent(new Event('change'))})()");
           await Capture("walking");
         }
       }
       await Js("window.framesTest=[];requestAnimationFrame(function f(t){framesTest.push(t);if(framesTest.length<121){document.querySelector('.launch')?.classList.toggle('on');requestAnimationFrame(f)}})");
       await Task.Delay(3000);report.Add("frames "+await Js("[framesTest.length,framesTest.at(-1)-framesTest[0]]"));
       foreach(var p in web.CoreWebView2.Environment.GetProcessInfos()){
          try{report.Add(p.Kind+" KB "+Process.GetProcessById(p.ProcessId).WorkingSet64/1024);}catch{}
       }
       report.Add("host KB "+Process.GetCurrentProcess().WorkingSet64/1024);
    }catch(Exception e){report.Add(e.ToString());}
    File.WriteAllLines("smoke.log",report);dirty=false;Close();
 }
}


partial class Bread {
 async Task Integration(){
    void Ok(string name)=>File.AppendAllText("integration.log",DateTime.Now.ToString("T")+" "+name+"\n");
    settings["parallel"]=8;
    var game="1.21.1";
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
    var q=JsonNode.Parse("""{"value":"fabric-api","source":"mod","type":"mod","sort":"downloads","page":0}""");
    var results=JsonSerializer.SerializeToNode(await Catalog("search",q));Check(results.AsArray().Count>0);
    q["value"]="P7dR8mSH";q["project"]="P7dR8mSH";
    var files=JsonSerializer.SerializeToNode(await Catalog("files",q));q["value"]=files["files"][0].S("id");
    await Catalog("content",q);Ok("Modrinth "+q.S("value"));
    var vanilla=lib.items.First(x=>x.loader=="vanilla");Commit(await Mutate("select",vanilla));
    Ok("install "+game);await Game(vanilla,false,"");Ok("vanilla installed");
 }
}
