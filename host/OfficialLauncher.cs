partial class Bread {
 // The official launcher performs its own sign-in. Only installation metadata is shared.
 static string ProfileTitle(Build b)=>"Bread · "+b.name.Trim()+" ("+(b.loader=="fabric"?"Fabric ":"")+b.game+")";
 static readonly string[] Launchers=["MinecraftLauncher","Minecraft","MinecraftLauncherBeta"];
 static bool LauncherOpen(){
    foreach(var name in Launchers){
       var matches=Process.GetProcessesByName(name);
       foreach(var p in matches)p.Dispose();
       if(matches.Length!=0)return true;
    }
    return false;
 }
 static string ProfileFile(string root){
    var candidates=new[]{"launcher_profiles.json","launcher_profiles_microsoft_store.json"}
       .Select(file=>Safe(root,file)).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
    Check(candidates.Length!=0,"firstRun");
    return candidates[0];
 }
 static void WriteInstallation(string root,Build b,string gameDir,JsonNode fabric,Func<bool> open){
    string version=b.loader=="fabric"?"fabric-loader-"+Key(b.build)+"-"+Key(b.game):Key(b.game);
    Check(b.loader is "vanilla" or "fabric","officialLoader");
    Check(Directory.Exists(gameDir)&&b.ram>=512,"prepareFirst");
    var file=ProfileFile(root);
    var original=File.ReadAllBytes(file);
    var document=JsonNode.Parse(original)?.AsObject();
    // Skip legacy files with authentication data or unknown top-level structures.
    Check(document!=null&&document["profiles"] is JsonObject&&
       document.All(x=>x.Key is "profiles" or "version" or "settings" or "selectedProfile"),"profileFormat");
    var profiles=document["profiles"].AsObject();
    var key=Id(b.id);
    var existing=profiles[key];
    Check(existing==null||existing.S("type")=="custom"&&existing.S("name").StartsWith("Bread · ",StringComparison.Ordinal)&&
       string.Equals(existing.S("gameDir"),gameDir,StringComparison.OrdinalIgnoreCase),"profileConflict");
    var entry=existing?.DeepClone()??new JsonObject{
       ["type"]="custom",["created"]=DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")};
    entry["name"]=ProfileTitle(b);
    entry["lastVersionId"]=version;entry["gameDir"]=gameDir;
    entry["javaArgs"]="-Xmx"+b.ram+"M";
    entry["resolution"]=new JsonObject{["width"]=b.width,["height"]=b.height};
    Check(!open(),"closeOfficial");
    if(b.loader=="fabric"){
       Check(fabric.S("id")==version&&fabric.S("inheritsFrom")==b.game&&fabric.S("mainClass").EndsWith(".KnotClient",StringComparison.Ordinal),"loader");
       var path=Safe(root,"versions/"+version+"/"+version+".json");
       if(File.Exists(path)){
          var old=JsonNode.Parse(File.ReadAllBytes(path));
          foreach(var field in new[]{"id","inheritsFrom","mainClass","arguments","libraries"})
             Check(JsonNode.DeepEquals(old[field],fabric[field]),"profileConflict");
       }else{
          Directory.CreateDirectory(Path.GetDirectoryName(path));
          var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
          try{File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(fabric));File.Move(temp,path);}
          finally{File.Delete(temp);}
       }
    }
    if(JsonNode.DeepEquals(existing,entry))return;
    profiles[key]=entry;
    var backup=file+".bread-"+Guid.NewGuid().ToString("N")+".bak";
    var part=backup+".tmp";
    try{
       File.WriteAllBytes(part,JsonSerializer.SerializeToUtf8Bytes(document,new JsonSerializerOptions{WriteIndented=true}));
       Check(!open()&&File.ReadAllBytes(file).SequenceEqual(original),"closeOfficial");
       File.Replace(part,file,backup);
    }finally{File.Delete(part);}
 }
 async Task<string> LinkOfficial(string expected){
    var b=Current;
    Check(b.id==expected,"select");
    Check(b.loader is "fabric" or "vanilla","officialLoader");
    var folder=Folder(b);
    var info=Safe(folder,".prepared.json");
    Check(File.Exists(info),"prepareFirst");
    var prepared=JsonNode.Parse(File.ReadAllBytes(info));
    Check(prepared.S("game")==b.game&&prepared.S("loader")==b.loader&&prepared.S("build")==b.build,"prepareFirst");
    var root=Environment.GetCommandLineArgs().Contains("--smoke")?FileAt("test-launcher"):
       Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),".minecraft");
    ProfileFile(root);Check(!LauncherOpen(),"closeOfficial");
    var profile=b.loader=="fabric"?await Get($"https://meta.fabricmc.net/v2/versions/loader/{U(Key(b.game))}/{U(Key(b.build))}/profile/json").ConfigureAwait(false):null;
    using var bridge=new Mutex(false,@"Local\BreadLauncher-OfficialProfile");
    Check(bridge.WaitOne(0),"busy");
    try{WriteInstallation(root,b,folder,profile,LauncherOpen);}
    finally{bridge.ReleaseMutex();}
    return ProfileTitle(b);
 }
 internal static void CheckOfficial(string temp,Build b){
    var mc=Path.Combine(temp,"official");Directory.CreateDirectory(mc);
    var file=Path.Combine(mc,"launcher_profiles.json");
    var original="""{"profiles":{"other":{"type":"latest-release","name":"Keep"}},"settings":{"showMenu":false},"version":3}""";
    File.WriteAllText(file,original);
    var test=b with{loader="fabric",build="0.20.1"};
    var metadata=new JsonObject{["id"]="fabric-loader-0.20.1-1.21.1",["inheritsFrom"]="1.21.1",["mainClass"]="net.fabricmc.loader.impl.launch.knot.KnotClient"};
    try{WriteInstallation(mc,test,temp,metadata,()=>true);throw new Exception("open launcher");}
    catch(InvalidDataException e)when(e.Message=="closeOfficial"){}
    Check(File.ReadAllText(file)==original);
    WriteInstallation(mc,test,temp,metadata,()=>false);
    WriteInstallation(mc,test,temp,metadata,()=>false);
    var json=JsonNode.Parse(File.ReadAllBytes(file));
    var entry=json["profiles"][test.id];
    Check(json["profiles"]["other"].S("name")=="Keep"&&json["profiles"].AsObject().Count==2);
    Check(entry.S("gameDir")==temp&&entry.S("lastVersionId")==metadata.S("id")&&entry.S("javaArgs")=="-Xmx2048M");
    Check(File.ReadAllText(Directory.GetFiles(mc,"*.bak").Single())==original);
    Directory.Delete(mc,true);
 }
}
