partial class Bread {
 bool pendingCurse;
 static int CurseLoader(Build b)=>b.loader switch{"forge"=>1,"fabric"=>4,"neoforge"=>6,_=>0};
 static bool CurseCompatible(JsonNode file,Build b){
    var tags=file.A("gameVersions").Select(x=>x.ToString().ToLowerInvariant()).ToHashSet();
    return tags.Contains(b.game.ToLowerInvariant())&&tags.Contains(b.loader);
 }
 static string CurseKind(JsonNode meta)=>meta.S("classId") switch{
    "6"=>"mod","12"=>"resourcepack","6552"=>"shader","4471"=>"modpack",_=>throw new InvalidDataException("type")};
 async Task<string> CurseFile(JsonNode file,string stage){
    var id=Key(file.S("modId"));var meta=await CF("mods/"+id);
    Check(meta.S("gameId")=="432"&&file.S("isAvailable")=="true","source");
    var name=Filename(file.S("fileName"));var temp=Safe(stage,id+"/"+name);
    string hash=file.A("hashes").First(h=>h.S("algo")=="1").S("value");
    if(file.S("downloadUrl")==""||meta.S("allowModDistribution")!="true"){
       var site=new Uri(meta["links"].S("websiteUrl"));
       Check(site.Scheme=="https"&&site.Host=="www.curseforge.com","source");
       Open(site.AbsoluteUri+"/files/"+Key(file.S("id")));
       if(MessageBox.Show(En?"Download on CurseForge and choose the matching file.\n"+name:"Скачайте на CurseForge и выберите нужный файл.\n"+name,Text,MessageBoxButtons.OKCancel)!=DialogResult.OK)throw new OperationCanceledException();
       var local=DialogFile("Mod|*.jar;*.zip");if(local==null)throw new OperationCanceledException();
       Directory.CreateDirectory(Path.GetDirectoryName(temp));File.Copy(local,temp);
       using var stream=File.OpenRead(temp);Check(Convert.ToHexString(await SHA1.HashDataAsync(stream)).Equals(hash,StringComparison.OrdinalIgnoreCase),"hash");
    }else await Download(file.S("downloadUrl"),temp,hash,default);
    return temp;
 }
 async Task<List<(string temp,string path,string old)>> ResolveCurse(IEnumerable<JsonNode> initial,Build b,JsonObject index,string stage,JsonArray optional,bool stableOnly=false){
    var queue=new Queue<JsonNode>(initial);var seen=new Dictionary<string,string>();var conflicts=new HashSet<string>();
    var files=new List<(string,string,string)>();
    while(queue.TryDequeue(out var file)){
       var id=Key(file.S("modId"));var version=Key(file.S("id"));
       if(seen.TryGetValue(id,out var prior)){Check(prior==version,"conflict");continue;}
       Check(seen.Count<1000,"size");seen[id]=version;
       var meta=await CF("mods/"+id);var kind=CurseKind(meta);
       Check(kind!="modpack"&&file.A("gameVersions").Any(v=>v.ToString()==b.game)&&(kind!="mod"||CurseCompatible(file,b)),"build");
       var path=DirectoryFor(kind)+"/"+Filename(file.S("fileName"));
       var deps=await Core<JsonObject>("resolve",new{
          relations=file.A("dependencies").Select(d=>new{project=d.S("modId"),version="",kind=d.S("relationType") switch{"2"=>"optional","3"=>"required","5"=>"incompatible",_=>"ignore"}}),
          optional});
       Check(!(bool)deps["missing"],"dependencies");
       foreach(var bad in deps.A("blocked"))conflicts.Add(bad.ToString());
       foreach(var dep in deps.A("install")){
          var key=Key(dep.S("project"));
          if(seen.ContainsKey(key)||queue.Any(x=>x.S("modId")==key))continue;
          var match=stableOnly?await CurseRelease(key,b,CurseKind(await CF("mods/"+key))):
             (await CF($"mods/{key}/files?gameVersion={U(b.game)}&modLoaderType={CurseLoader(b)}&pageSize=50")).AsArray().FirstOrDefault(f=>CurseCompatible(f,b));
          Check(match!=null,stableOnly?"noStableDep":"dependencies");queue.Enqueue(match);
       }
       var previous=index["cf:"+id].S("path");
       index["cf:"+id]=new JsonObject{["version"]=version,["path"]=path,["blocked"]=deps["blocked"].DeepClone()};
       files.Add((await CurseFile(file,stage),path,previous));
    }
    foreach(var item in index.Where(x=>x.Key.StartsWith("cf:")))foreach(var blocked in item.Value.A("blocked"))conflicts.Add(blocked.ToString());
    Check(!conflicts.Any(id=>index.ContainsKey("cf:"+id)),"conflict");return files;
 }
 static async Task<(Build build,JsonNode manifest)> CurseManifest(ZipArchive z){
    Check(z.Entries.Count<20000&&z.Entries.Sum(e=>e.Length)<4294967296,"size");
    var entry=z.GetEntry("manifest.json");Check(entry!=null&&entry.Length<8388608,"format");
    using var stream=entry.Open();var manifest=JsonNode.Parse(stream);Check(manifest.S("manifestType")=="minecraftModpack"&&manifest.S("manifestVersion")=="1","format");
    var game=manifest["minecraft"];var deps=new JsonObject{["minecraft"]=game.S("version")};
    var loader=game.A("modLoaders").FirstOrDefault(l=>l.S("primary")=="true");
    if(loader!=null){var split=loader.S("id").Split('-',2);Check(split.Length==2,"loader");deps[split[0]=="fabric"?"fabric-loader":split[0]]=split[1];}
    var b=await FromPack(new JsonObject{["name"]=manifest.S("name"),["dependencies"]=deps});
    return (b,manifest);
 }
 async Task<object> PreviewCursePack(string path){
    using var stream=File.OpenRead(path);var hash=Convert.ToHexString(await SHA256.HashDataAsync(stream));stream.Position=0;
    using var z=new ZipArchive(stream);var (build,m)=await CurseManifest(z);
    foreach(var e in z.Entries)Safe(Data,e.FullName.TrimEnd('/'));
    pending=path;pendingHash=hash;pendingCurse=true;
    return new{build,files=m.A("files").Count,overrides=z.Entries.Count-1};
 }
 async Task ImportCurse(){
    using var stream=File.OpenRead(pending);Check(Convert.ToHexString(await SHA256.HashDataAsync(stream))==pendingHash,"hash");stream.Position=0;
    using var z=new ZipArchive(stream);var (build,m)=await CurseManifest(z);
    var next=await Mutate("create",build);await ValidateBuild(build);
    var stage=Path.Combine(Data,"staging",build.id);var index=new JsonObject();var required=new List<JsonNode>();
    foreach(var item in m.A("files").Where(i=>i.S("required")!="false")){
        required.Add(await CF("mods/"+Key(item.S("projectID"))+"/files/"+Key(item.S("fileID"))));
    }
    var downloads=await ResolveCurse(required,build,index,stage+"-files",new());
    foreach(var dir in new[]{"mods","logs","resourcepacks","shaderpacks","saves","config"})Directory.CreateDirectory(Path.Combine(stage,dir));
    foreach(var f in downloads)File.Move(f.temp,PackTarget(stage,f.path));
    var prefix=Key(m.S("overrides"))+"/";
    foreach(var e in z.Entries.Where(x=>x.FullName.StartsWith(prefix)&&x.Name!="")){
       var dest=PackTarget(stage,e.FullName[prefix.Length..]);Directory.CreateDirectory(Path.GetDirectoryName(dest));e.ExtractToFile(dest,true);
    }
    Atomic(Path.Combine(stage,".bread-content.json"),JsonSerializer.SerializeToUtf8Bytes(index));
    Directory.CreateDirectory(Path.GetDirectoryName(Folder(build)));Directory.Move(stage,Folder(build));Commit(next);pending=null;pendingCurse=false;
 }
}
