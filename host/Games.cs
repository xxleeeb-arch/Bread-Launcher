using CmlLib.Core;
using CmlLib.Core.Installers;
using CmlLib.Core.VersionLoader;
using CmlLib.Core.ProcessBuilder;
using CmlLib.Core.FileExtractors;
using System.Xml.Linq;
partial class Bread {
 static async Task CopyTree(string src,string dst){
   await Task.Run(()=>{
     Directory.CreateDirectory(dst);
     if(!Directory.Exists(src))return;
     var opts=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false};
     foreach(var dir in Directory.EnumerateDirectories(src,"*",opts)){
       Directory.CreateDirectory(Path.Combine(dst,Path.GetRelativePath(src,dir)));
     }
     foreach(var file in Directory.EnumerateFiles(src,"*",opts)){
       var target=Path.Combine(dst,Path.GetRelativePath(src,file));
       Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(file,target);
     }
   });
 }
 string Snapshot(Build b)=>Path.Combine(Data,"backups",Id(b.id));
 async Task Backup(Build b){
    var dst=Snapshot(b);var temp=dst+Guid.NewGuid();
    await CopyTree(Folder(b),temp);Atomic(Path.Combine(temp,".bread.json"),JsonSerializer.SerializeToUtf8Bytes(b));
    if(Directory.Exists(dst))Directory.Move(dst,dst+"-"+DateTime.UtcNow.Ticks);
    Directory.Move(temp,dst);
 }
 async Task Restore(Build b){
    var dst=Folder(b);var src=Snapshot(b);Check(Directory.Exists(src),"backup");
    var old=JsonSerializer.Deserialize<Build>(File.ReadAllText(Path.Combine(src,".bread.json")));
    Check(b.id==old.id);var next=await Mutate("edit",old);
    var stage=dst+Guid.NewGuid();await CopyTree(src,stage);File.Delete(Path.Combine(stage,".bread.json"));
    var previous=src+"-"+DateTime.UtcNow.Ticks;Directory.Move(dst,previous);
    try{Directory.Move(stage,dst);Commit(next);}
    catch{if(Directory.Exists(dst))Directory.Move(dst,stage);Directory.Move(previous,dst);throw;}
 }
 void Commit(Library l){Save("library.json",l);lib=l;}
 Task<Library> Mutate(string action,Build item)=>Core<Library>("change",new{action,item,available=Limit,library=lib});
 async Task Change(string action,JsonNode q){
    var copy=action=="copy";
    Build item=action switch{
      "create"=>q["item"].Deserialize<Build>() with{id=Guid.NewGuid().ToString("N")},
      "copy"=>Current with{id=Guid.NewGuid().ToString("N"),name=q.S("name")},
      "edit"=>q["item"].Deserialize<Build>() with{id=Current.id},
      _=>lib.items.Single(b=>b.id==q.S("id"))};
    var next=await Mutate(copy?"create":action,item);
    if(action is "create" or "edit"){
       if(!string.IsNullOrEmpty(item.java)){
          Check(Path.IsPathFullyQualified(item.java)&&File.Exists(item.java)&&Path.GetFileName(item.java).ToLowerInvariant() is "java.exe" or "javaw.exe","java");
       }
       await ValidateBuild(item);
       if(action=="edit"&&(Current.loader!=item.loader||Current.game!=item.game||Current.build!=item.build))await Backup(Current);
    }
    var folder=Folder(item);
    if(copy)await CopyTree(Folder(Current),folder);
    if(action=="delete"){
       var trash=Path.Combine(Data,"trash");Directory.CreateDirectory(trash);
       var dest=Path.Combine(trash,item.id+"-"+DateTime.UtcNow.Ticks);
       if(Directory.Exists(folder))Directory.Move(folder,dest);
       try{Commit(next);}catch{if(Directory.Exists(dest))Directory.Move(dest,folder);throw;}
    }else{
       foreach(var sub in new[]{"mods","saves","logs","resourcepacks","shaderpacks","config"})Directory.CreateDirectory(Path.Combine(folder,sub));
       Commit(next);
    }
 }
 async Task<JsonNode> Cached(string key,string url){
    string rel="cache/"+key;
    if(File.Exists(FileAt(rel))&&DateTime.UtcNow-File.GetLastWriteTimeUtc(FileAt(rel))<TimeSpan.FromMinutes(30))return Read<JsonNode>(rel,null);
    try{var data=await Get(url);Save(rel,data);return data;}
    catch(Exception e)when(e is HttpRequestException or TaskCanceledException){
       var cached=Read<JsonNode>(rel,null);if(cached==null)throw;
       Send(new{offline=true});return cached;
    }
 }
 Task<JsonNode> Manifest()=>Cached("manifest.json","https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");
 async Task<object> Versions(){
    var manifest=await Manifest();
    return new{latest=manifest["latest"],versions=manifest.A("versions").Select(v=>new{id=v.S("id"),type=v.S("type")})};
 }
 async Task<string[]> Loaders(string game,string loader){
    Key(game);
    switch(loader){
       case "fabric":return (await Cached("fabric-"+game,"https://meta.fabricmc.net/v2/versions/loader/"+U(game))).AsArray().Select(v=>v["loader"].S("version")).ToArray();
       case "forge":return (await Cached("forge","https://files.minecraftforge.net/net/minecraftforge/forge/maven-metadata.json")).A(game).Select(v=>v.ToString()).Reverse().ToArray();
       case "neoforge":
         var xml=await Http.GetStringAsync("https://maven.neoforged.net/releases/net/neoforged/neoforge/maven-metadata.xml");
         return await Core<string[]>("neo",XDocument.Parse(xml).Descendants("version").Select(v=>v.Value).Reverse(),game);
       default:return [];
    }
 }
 async Task<JsonNode> ValidateBuild(Build b){
    var m=(await Manifest()).A("versions").FirstOrDefault(v=>v.S("id")==b.game);
    Check(m!=null,"game");
    if(b.loader!="vanilla")Check((await Loaders(b.game,b.loader)).Contains(b.build),"build");
    return m;
 }
 record Job(string id,string name,string status);
 List<Job> Jobs=Read("queue.json",new List<Job>()).Select(j=>j with{status=j.status is "running" or "waiting"?"paused":j.status}).ToList();
 CancellationTokenSource active;
 string running;
 void SetJob(Build b,string status){
   Jobs.RemoveAll(x=>x.id==b.id);
   if(status!="cancel")Jobs.Insert(0,new(b.id,b.name,status));
   Save("queue.json",Jobs);Send(new{queue=Jobs});
 }
 async Task Pump(){
   if(busy||IsDisposed)return;
   busy=true;
   try{
      while(!IsDisposed&&Jobs.LastOrDefault(j=>j.status=="waiting") is Job job){
        var b=lib.items.FirstOrDefault(b=>b.id==job.id);
        if(b==null){Jobs.Remove(job);Save("queue.json",Jobs);continue;}
        try{await Game(b,false,"");}
        catch(Exception e){if(Jobs.Any(j=>j.id==b.id&&j.status=="waiting"))SetJob(b,"error");Send(new{message=Error(e)});}
      }
   }finally{busy=false;}
 }
 void QueueControl(string action,string id){
    var b=lib.items.Single(x=>x.id==id);
    if(action is "cancel" or "paused"){
       SetJob(b,action);if(running==id)active?.Cancel();
    }else if(action=="resume"){
       if(running!=id){SetJob(b,"waiting");_=Pump();}
    }
 }
 async Task<string> Java(int major,bool install,CancellationToken ct){
    Check(major is >=8 and <=30,"java");
    var dir=Path.Combine(Data,"java",major.ToString());
    string Find()=>Directory.Exists(dir)?Directory.EnumerateFiles(dir,"java.exe",SearchOption.AllDirectories).FirstOrDefault():null;
    if(Find() is string hit)return hit;
    Check(install,"java");
    var versions=await Get($"https://api.adoptium.net/v3/assets/latest/{major}/hotspot?architecture=x64&image_type=jre&os=windows&vendor=eclipse",ct);
    Check(versions.AsArray().Count>0,"java");
    var pack=versions[0]["binary"]["package"];var url=pack.S("link");Check(url.StartsWith("https://github.com/adoptium/"));
    var path=dir+"-"+Guid.NewGuid();var zip=dir+"-"+Key(pack.S("checksum"))+".zip";await Download(url,zip,pack.S("checksum"),ct);
    await Task.Run(()=>ZipFile.ExtractToDirectory(zip,path),ct);
    File.Delete(zip);Directory.Move(path,dir);
    return Find()??throw new InvalidDataException("java");
 }
 async Task<string> CheckJava(Build b,int major,CancellationToken ct){
    var java=string.IsNullOrEmpty(b.java)?await Java(major,true,ct):b.java;
    Check(Path.IsPathFullyQualified(java)&&Path.GetFileName(java).ToLowerInvariant() is "java.exe" or "javaw.exe"&&File.Exists(java),"java");
    var start=new ProcessStartInfo(java,"-version"){RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
    start.Environment.Remove("BREAD_CURSEFORGE_KEY");
    using var p=Process.Start(start);
    var output=await p.StandardError.ReadToEndAsync(ct);await p.WaitForExitAsync(ct);
    Check(Regex.IsMatch(output,"version \"(1\\.)?"+major+@"[\.""_-]"),"java");
    return java;
 }
 async Task Game(Build b,bool play,string server){
   var dir=Folder(b);Check(Directory.Exists(dir),"select");
   var info=Path.Combine(dir,".prepared.json");var offline=play&&settings.S("offline")=="true";
   var session=play?await Session(offline):null;
   var prm=MinecraftLauncherParameters.CreateDefault(new MinecraftPath(dir),Http);
   prm.VersionLoader=new LocalJsonVersionLoader(prm.MinecraftPath);
   var ext=DefaultFileExtractors.CreateDefault(Http,prm.RulesEvaluator,prm.JavaPathResolver);ext.Java=null;prm.FileExtractors=ext.ToExtractorCollection();
   prm.GameInstaller=new VerifiedInstaller(dir,Math.Clamp(int.TryParse(settings.S("parallel"),out int n)?n:4,1,8));
   var launch=new MinecraftLauncher(prm);
   var timer=Stopwatch.StartNew();
   launch.ByteProgressChanged+=(_,e)=>{if(timer.ElapsedMilliseconds>200)Progress(e.ProgressedBytes,e.TotalBytes,timer.ElapsedMilliseconds);};
   string profile,java;
   if(offline){
      Check(File.Exists(info),"offline");var r=JsonNode.Parse(File.ReadAllText(info));Check(r.S("game")==b.game&&r.S("loader")==b.loader&&r.S("build")==b.build,"offline");
      profile=r.S("profile");java=r.S("java");Check(File.Exists(java)&&Path.GetFileName(java).ToLowerInvariant() is "java.exe" or "javaw.exe","java");
   }else{
     active=new();running=b.id;var ct=active.Token;SetJob(b,"running");
     try{
       var m=await ValidateBuild(b);
       var meta=Safe(dir,$"versions/{b.game}/{b.game}.json");
       await Download(m.S("url"),meta,m.S("sha1"),ct);
       var v=JsonNode.Parse(File.ReadAllText(meta));Check(v["downloads"]?["client"]!=null,"game");
       if(v["assetIndex"] is JsonNode idx)await Download(idx.S("url"),Safe(dir,"assets/indexes/"+Key(idx.S("id"))+".json"),idx.S("sha1"),ct);
       var plan=await Core<string[]>("plan",b,v["javaVersion"].S("majorVersion") is {Length:>0} j?j:"8");
       profile=plan[0];java=await CheckJava(b,int.Parse(plan[1]),ct);
       var baseJar=Safe(dir,$"versions/{b.game}/{b.game}.jar");
       await Download(v["downloads"]["client"].S("url"),baseJar,v["downloads"]["client"].S("sha1"),ct);
       if(b.loader=="fabric"){
         var json=await Get($"https://meta.fabricmc.net/v2/versions/loader/{U(b.game)}/{U(b.build)}/profile/json",ct);
         Check(json.S("inheritsFrom")==b.game);profile=Key(json.S("id"));
         Atomic(Safe(dir,$"versions/{profile}/{profile}.json"),JsonSerializer.SerializeToUtf8Bytes(json));
       }else if(b.loader!="vanilla"){
         var url=b.loader=="forge"?$"https://maven.minecraftforge.net/net/minecraftforge/forge/{b.build}/forge-{b.build}-installer.jar":$"https://maven.neoforged.net/releases/net/neoforged/neoforge/{b.build}/neoforge-{b.build}-installer.jar";
         var jar=FileAt("cache/"+Key(b.build)+".jar");
         await Download(url,jar,(await Http.GetStringAsync(url+".sha1",ct)).Trim().Split(' ')[0],ct);
         if(!File.Exists(Path.Combine(dir,"launcher_profiles.json")))File.WriteAllText(Path.Combine(dir,"launcher_profiles.json"),"{\"profiles\":{}}");
         var start=new ProcessStartInfo(java){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=dir};
         foreach(var arg in new[]{"-Djava.awt.headless=true","-jar",jar,"--installClient",dir})start.ArgumentList.Add(arg);
         start.Environment.Remove("BREAD_CURSEFORGE_KEY");
         using var proc=Process.Start(start);using var reg=ct.Register(()=>{if(!proc.HasExited)proc.Kill(true);});await proc.WaitForExitAsync(ct);
         Check(proc.ExitCode==0,"loader");
         Check(File.Exists(Safe(dir,$"versions/{profile}/{profile}.json")),"loader");
       }
       await Task.Run(async()=>await launch.InstallAsync(profile,ct),ct);
       ct.ThrowIfCancellationRequested();
       Atomic(info,JsonSerializer.SerializeToUtf8Bytes(new{b.game,b.loader,b.build,profile,java}));SetJob(b,"done");
     }catch{if(!ct.IsCancellationRequested)SetJob(b,"error");throw;}
     finally{active.Dispose();active=null;running=null;}
   }
   if(!play)return;
   await Mutate("select",b);
   var opts=new MLaunchOption{Session=session,MaximumRamMb=b.ram,JavaPath=java,ScreenWidth=b.width,ScreenHeight=b.height,
       GameLauncherName="Bread Launcher",ExtraJvmArguments=b.flags.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(x=>new MArgument(x))};
   if(server!=""){var addr=Address(server);opts.ServerIp=addr.host;opts.ServerPort=addr.port;}
   using var game=await launch.BuildProcessAsync(profile,opts);
   game.StartInfo.UseShellExecute=false;game.StartInfo.RedirectStandardOutput=true;game.StartInfo.RedirectStandardError=true;
   game.StartInfo.CreateNoWindow=true;
   game.StartInfo.Environment.Remove("BREAD_CURSEFORGE_KEY");
   game.Start();Presence(b);if(settings.S("minimize")=="true")WindowState=FormWindowState.Minimized;
   async Task Drain(StreamReader stream){while(await stream.ReadLineAsync() is string line)Send(new{line=Clean(line.Replace(session.AccessToken,"***"))});}
   try{await Task.WhenAll(Drain(game.StandardOutput),Drain(game.StandardError),game.WaitForExitAsync());Send(new{line="Exit "+game.ExitCode});}
   finally{Presence(null);WindowState=FormWindowState.Normal;}
 }
 long lastProgress;
 void Progress(long bytes,long total,long ms){
   if(Environment.TickCount64-lastProgress<180&&bytes!=total)return;
   lastProgress=Environment.TickCount64;
   Send(new{progress=new{bytes,total,speed=bytes*1000/Math.Max(1,ms)}});
 }
 async Task Download(string url,string path,string hash,CancellationToken ct){
   Check(new Uri(url).Scheme=="https"&&Regex.IsMatch(hash,"^[0-9a-fA-F]+$")&&hash.Length is 40 or 64 or 128,"hash");
   async Task<bool> Verify(string file){
      using var f=File.OpenRead(file);
      var bytes=hash.Length switch{40=>await SHA1.HashDataAsync(f,ct),64=>await SHA256.HashDataAsync(f,ct),_=>await SHA512.HashDataAsync(f,ct)};
      return Convert.ToHexString(bytes).Equals(hash,StringComparison.OrdinalIgnoreCase);
   }
   if(File.Exists(path)&&await Verify(path))return;
   Directory.CreateDirectory(Path.GetDirectoryName(path));var tmp=path+".partial";
   var marker=tmp+".etag";
   bool resumable=false;
   try{
     using var req=new HttpRequestMessage(HttpMethod.Get,url);
     long offset=0;
     if(File.Exists(tmp)&&File.Exists(marker)){
       var saved=File.ReadAllLines(marker);
       if(saved.Length==2&&saved[0]==hash&&System.Net.Http.Headers.EntityTagHeaderValue.TryParse(saved[1],out var tag)&&!tag.IsWeak){
          offset=new FileInfo(tmp).Length;
          if(offset>0){req.Headers.Range=new System.Net.Http.Headers.RangeHeaderValue(offset,null);req.Headers.IfRange=new System.Net.Http.Headers.RangeConditionHeaderValue(tag);}
       }
     }
     using var res=await Http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
     if(offset>0&&res.StatusCode==System.Net.HttpStatusCode.RequestedRangeNotSatisfiable){
        File.Delete(marker);File.Delete(tmp);await Download(url,path,hash,ct);return;
     }
     res.EnsureSuccessStatusCode();
     if(res.StatusCode==System.Net.HttpStatusCode.PartialContent){
        Check(offset>0&&res.Content.Headers.ContentRange?.From==offset&&res.Headers.ETag?.Tag==req.Headers.IfRange.EntityTag.Tag&&res.Headers.ETag?.IsWeak==false,"hash");
     }else offset=0;
     var total=res.Content.Headers.ContentRange?.Length??res.Content.Headers.ContentLength??0;
     if(res.Headers.ETag is {IsWeak:false} etag&&(offset>0||res.Headers.AcceptRanges.Contains("bytes"))){
       File.WriteAllLines(marker,[hash,etag.ToString()]);resumable=true;
     }
     Check(total<new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace,"space");
     var sw=Stopwatch.StartNew();
     await using(var dst=new FileStream(tmp,offset>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None)){
       await using var src=await res.Content.ReadAsStreamAsync(ct);var buf=new byte[131072];int count;
       while((count=await src.ReadAsync(buf,ct))>0){await dst.WriteAsync(buf.AsMemory(0,count),ct);Progress(dst.Length,total,sw.ElapsedMilliseconds);}
     }
     resumable=false;
     Check(await Verify(tmp),"hash");File.Move(tmp,path,true);
   }finally{if(!resumable){File.Delete(tmp);File.Delete(marker);}}
 }
}
