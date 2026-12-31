partial class Bread {
 const string Mod="https://api.modrinth.com/v2/";
 static string Curse=>string.IsNullOrWhiteSpace(CurseKey)?null:CurseKey;
 static async Task<JsonNode> CF(string url)=>(await CurseResponse(url))["data"];
 static async Task<JsonNode> CurseResponse(string url){
    Check(!string.IsNullOrEmpty(Curse),"key");
    using var req=new HttpRequestMessage(HttpMethod.Get,"https://api.curseforge.com/v1/"+url);
    req.Headers.Add("x-api-key",Curse);using var res=await Http.SendAsync(req);
    res.EnsureSuccessStatusCode();return JsonNode.Parse(await res.Content.ReadAsStringAsync());
 }
 static string DirectoryFor(string type)=>type switch{"mod"=>"mods","resourcepack"=>"resourcepacks","shader"=>"shaderpacks","modpack"=>"packs",_=>throw new InvalidDataException("type")};
 static async Task<List<JsonNode>> Compatible(IEnumerable<JsonNode> candidates,Build b,string kind){
    var rows=candidates.ToList();
    var matches=await Core<string[]>("match",new{b.game,b.loader,kind,versions=rows.Select(v=>new{id=v.S("id"),games=v.A("game_versions"),loaders=v.A("loaders")})});
    var ids=matches.ToHashSet();return rows.Where(v=>ids.Contains(v.S("id"))).ToList();
 }
 static string Filename(string file){
    Check(!string.IsNullOrWhiteSpace(file)&&file==Path.GetFileName(file)&&!file.Contains(':')&&Path.GetExtension(file).ToLowerInvariant() is ".zip" or ".jar" or ".mrpack","file");
    return file;
 }
 async Task<object> Catalog(string op,JsonNode q){
    var value=q.S("value");var type=q.S("type");var cf=q.S("source")=="cf";
    if(op=="search"){
       int page=Math.Clamp((int)q["page"],0,500);var query=U(value);var sort=q.S("sort");
       DirectoryFor(type);
       if(cf){
         int cls=type switch{"mod"=>6,"resourcepack"=>12,"shader"=>6552,_=>4471};
         var filters=q.S("compatible")=="true"?"&gameVersion="+U(Current.game)+(type=="mod"?"&modLoaderType="+CurseLoader(Current):""):"";
         var rows=await CF($"mods/search?gameId=432&classId={cls}&searchFilter={query}&pageSize=12&index={page*12}&sortField={(sort=="downloads"?6:3)}&sortOrder=desc"+filters);
         return rows.AsArray().Select(i=>new{id=i.S("id"),name=i.S("name"),slug=i.S("slug"),description=i.S("summary"),image=i["logo"].S("thumbnailUrl")});
       }
       var facets=new List<string[]>{new[]{"project_type:"+type}};
       if(q.S("compatible")=="true"){facets.Add(["versions:"+Current.game]);if(type=="mod")facets.Add(["categories:"+Current.loader]);}
       Check(sort is "downloads" or "updated" or "relevance" or "newest");
       var r=await Get(Mod+$"search?query={query}&index={sort}&offset={page*12}&limit=12&facets="+U(JsonSerializer.Serialize(facets)));
       return r.A("hits").Select(i=>new{id=i.S("project_id"),name=i.S("title"),slug=i.S("slug"),description=i.S("description"),image=i.S("icon_url")});
    }
    if(op=="files"){
       var id=Key(value);
       if(cf){
         var project=await CF("mods/"+id);
         var files=await CF($"mods/{id}/files?pageSize=50&gameVersion="+U(Current.game));
         return new{body=project.S("summary"),files=files.AsArray().Where(i=>type!="mod"||CurseCompatible(i,Current)).Select(i=>new{id=i.S("id"),name=i.S("displayName"),optional=i.A("dependencies").Where(d=>d.S("relationType")=="2").Select(d=>d.S("modId")),manual=i.S("downloadUrl")==""||project.S("allowModDistribution")!="true"})};
       }
       var meta=await Get(Mod+"project/"+id);var versions=(await Get(Mod+"project/"+id+"/version")).AsArray();
       return new{body=meta.S("body"),files=(await Compatible(versions,Current,type)).Select(v=>new{id=v.S("id"),name=v.S("name"),
          optional=v.A("dependencies").Where(d=>d.S("dependency_type")=="optional").Select(d=>d.S("project_id")).Where(d=>d!="")})};
    }
    if(op=="preview")return await Preview(DialogFile("Modrinth|*.mrpack"));
    if(op=="import"){if(pendingCurse)await ImportCurse();else await ImportPack();return State();}
    var b=Current;var folder=Folder(b);var db=Path.Combine(folder,".bread-content.json");
    JsonObject index=File.Exists(db)?JsonNode.Parse(File.ReadAllText(db)).AsObject():new();
    if(op=="export"){await ExportPack(b,index);return null;}
    if(op=="mods"){
       return Directory.GetFiles(Safe(folder,"mods")).Select(Path.GetFileName).Where(n=>n.EndsWith(".jar")||n.EndsWith(".jar.disabled")).Select(name=>{
          var hit=index.FirstOrDefault(x=>x.Value.S("path")=="mods/"+name);
          return new{name,project=hit.Key?.StartsWith("cf:")==true?null:hit.Key,version=hit.Value.S("version")};
       }).ToArray();
    }
    if(op=="toggle"){
       var file=Safe(folder,"mods/"+value);Check(Path.GetFileName(value)==value&&(file.EndsWith(".jar")||file.EndsWith(".jar.disabled")));
       await Backup(b);File.Move(file,file.EndsWith(".jar")?file+".disabled":file[..^9]);return null;
    }
    var quick=q.S("quick")=="true";
    if(quick)Check(b.id==q.S("instance"),"select");
    var optional=quick?new JsonArray():q.A("optional");
    var projectId=Key(q.S("project"));
    string installedVersion="";
    DirectoryFor(type);var stage=Path.Combine(Data,"staging",Guid.NewGuid().ToString("N"));
    try{return await InstallSelection();}
    finally{
       // Pack previews still need the staged archive for the user's import decision.
       if(type!="modpack"&&Directory.Exists(stage)){
          try{Directory.Delete(stage,true);}
          catch(IOException){}
          catch(UnauthorizedAccessException){}
       }
    }
    async Task<object> InstallSelection(){
       var filesToMove=new List<(string temp,string target,string old)>();
       if(cf){
          JsonNode selected;
          if(quick){
             var meta=await CF("mods/"+projectId);
             Check(meta.S("gameId")=="432"&&CurseKind(meta)==type,"type");
             selected=await CurseRelease(projectId,b,type);
             Check(selected!=null,"noStable");
          }else selected=await CF("mods/"+projectId+"/files/"+Key(value));
          Check(selected.S("modId")==projectId,"invalid");
          installedVersion=selected.S("displayName");
          if(type=="modpack"){
             var file=await CurseFile(selected,stage);
             return await PreviewCursePack(file);
          }
          var files=await ResolveCurse([selected],b,index,stage,optional,quick);
          foreach(var (temp,path,old) in files)filesToMove.Add((temp,Safe(folder,path),old==""?null:Safe(folder,old)));
       }else{
          var seen=new Dictionary<string,string>();var conflicts=new HashSet<string>();
          async Task Resolve(JsonNode v,string kind){
             var project=Key(v.S("project_id"));var id=Key(v.S("id"));
             if(seen.TryGetValue(project,out var other)){Check(other==id,"conflict");return;}
             Check(seen.Count<100&&(await Compatible([v],b,kind)).Count==1,"build");seen[project]=id;
             var file=v.A("files").FirstOrDefault(f=>f.S("primary")=="true")??v.A("files").First();
             var path=DirectoryFor(kind)+"/"+Filename(file.S("filename"));
             var tmp=Safe(stage,path);var url=file.S("url");Check(new Uri(url).Host=="cdn.modrinth.com");
             await Download(url,tmp,file["hashes"].S("sha512"),default);
             if(kind=="modpack"){pending=tmp;return;}
             var previous=index[project].S("path");
             filesToMove.Add((tmp,Safe(folder,path),previous==""?null:Safe(folder,previous)));
             var blocked=new JsonArray();
             var decisions=await Core<JsonObject>("resolve",new{
                 relations=v.A("dependencies").Select(d=>new{project=d.S("project_id"),version=d.S("version_id"),kind=d.S("dependency_type")}),
                 optional});
             Check(!(bool)decisions["missing"],"dependencies");
             foreach(var bad in decisions.A("blocked")){conflicts.Add(bad.ToString());blocked.Add(bad.ToString());}
             foreach(var d in decisions.A("install")){
                var dp=d.S("project");var dv=d.S("version");
                if(dv==""&&seen.ContainsKey(dp))continue;
                JsonNode dep=dv!=""?await Get(Mod+"version/"+Key(dv)):
                  quick?await ModrinthRelease(dp,b,"mod"):
                  (await Compatible((await Get(Mod+"project/"+Key(dp)+"/version")).AsArray(),b,"mod")).FirstOrDefault();
                Check(dep!=null,quick?"noStableDep":"dependencies");
                Check(dp==""||dep.S("project_id")==dp,"dependencies");
                if(quick)Check(Stable(dep,false),"noStableDep");
                await Resolve(dep,"mod");
             }
             index[project]=new JsonObject{["version"]=id,["path"]=path,["blocked"]=blocked,["hashes"]=file["hashes"].DeepClone(),["downloads"]=new JsonArray(url),["fileSize"]=file["size"].DeepClone()};
          }
          var project=await Get(Mod+"project/"+projectId);Check(project.S("project_type")==type,"type");
          if(quick)Check(project.S("client_side")!="unsupported","noStable");
          var chosen=quick?await ModrinthRelease(projectId,b,type):await Get(Mod+"version/"+Key(value));
          Check(chosen!=null,"noStable");
          Check(chosen.S("project_id")==projectId,"invalid");
          installedVersion=chosen.S("version_number");
          await Resolve(chosen,type);if(type=="modpack")return await Preview(pending);
          foreach(var pair in index)foreach(var id in pair.Value.A("blocked"))conflicts.Add(id.ToString());
          Check(!conflicts.Any(index.ContainsKey),"conflict");
       }
       await Backup(b);
       try{
         foreach(var (temp,target,old) in filesToMove){
            if(old!=null&&old!=target&&File.Exists(old))File.Delete(old);
            Directory.CreateDirectory(Path.GetDirectoryName(target));File.Move(temp,target,true);
         }
         Atomic(db,JsonSerializer.SerializeToUtf8Bytes(index));
       }catch{await Restore(b);throw;}
       return new{count=filesToMove.Count,version=installedVersion};
    }
 }
 string pending,pendingHash;
 static JsonNode Index(ZipArchive zip){
    Check(zip.Entries.Count is >0 and <20000&&zip.Entries.Sum(e=>e.Length)<4294967296,"size");
    var entry=zip.Entries.Single(e=>e.FullName=="modrinth.index.json");Check(entry.Length<=8388608,"size");
    using var stream=entry.Open();var index=JsonNode.Parse(stream);
    Check(index.S("game")=="minecraft"&&index.S("formatVersion")=="1"&&index["files"] is JsonArray&&index["dependencies"] is JsonObject,"format");
    return index;
 }
 static async Task<Build> FromPack(JsonNode index){
    var deps=index["dependencies"].AsObject();
    var fields=await Core<string[]>("pack",deps.Select(x=>new{key=x.Key,value=x.Value.ToString()}));
    return new(Guid.NewGuid().ToString("N"),index.S("name"),fields[0],fields[1],fields[2],3072,1280,720,"","");
 }
 async Task<object> Preview(string file){
    if(file==null)return null;
    using var f=File.OpenRead(file);var hash=Convert.ToHexString(await SHA256.HashDataAsync(f));f.Position=0;
    using var zip=new ZipArchive(f);var index=Index(zip);var build=await FromPack(index);
    foreach(var entry in zip.Entries)Safe(Data,entry.FullName.TrimEnd('/'));
    foreach(var row in index.A("files"))Safe(Data,row.S("path"));
    pendingCurse=false;pending=file;pendingHash=hash;return new{build,files=index.A("files").Count,overrides=zip.Entries.Count-1};
 }
 static string PackTarget(string stage,string relative){
    Check(relative.StartsWith("mods/")||relative.StartsWith("resourcepacks/")||relative.StartsWith("shaderpacks/")||relative.StartsWith("config/")||
          relative.StartsWith("scripts/")||relative.StartsWith("kubejs/")||relative=="options.txt","path");
    Check(!Regex.IsMatch(relative,@"\.(exe|com|bat|cmd|ps1|lnk|dll|vbs|scr|url)$",RegexOptions.IgnoreCase),"path");
    return Safe(stage,relative);
 }
 async Task ImportPack(){
    Check(pending!=null);using var f=File.OpenRead(pending);Check(Convert.ToHexString(await SHA256.HashDataAsync(f))==pendingHash,"hash");f.Position=0;
    using var zip=new ZipArchive(f);var index=Index(zip);var b=await FromPack(index);
    var next=await Mutate("create",b);await ValidateBuild(b);
    var stage=Path.Combine(Data,"staging",b.id);
    foreach(var dir in new[]{"mods","logs","resourcepacks","shaderpacks","saves","config"})Directory.CreateDirectory(Path.Combine(stage,dir));
    var entries=new JsonObject();int i=0;
    foreach(var row in index.A("files")){
       if(row["env"].S("client") is "unsupported" or "optional")continue;
       var path=PackTarget(stage,row.S("path"));
       var url=row.A("downloads").Select(x=>x.ToString()).FirstOrDefault(u=>Uri.TryCreate(u,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.Host=="cdn.modrinth.com");
       Check(url!=null,"source");var hashes=row["hashes"];
       await Download(url,path,hashes.S("sha512"),default);
       using var stream=File.OpenRead(path);Check(Convert.ToHexString(await SHA1.HashDataAsync(stream)).Equals(hashes.S("sha1"),StringComparison.OrdinalIgnoreCase),"hash");
       entries["pack-"+i++]=row.DeepClone();
    }
    foreach(var prefix in new[]{"overrides/","client-overrides/"})foreach(var entry in zip.Entries.Where(x=>x.FullName.StartsWith(prefix)&&x.Name!="")){
       var path=PackTarget(stage,entry.FullName[prefix.Length..]);Directory.CreateDirectory(Path.GetDirectoryName(path));entry.ExtractToFile(path,true);
    }
    Atomic(Path.Combine(stage,".bread-content.json"),JsonSerializer.SerializeToUtf8Bytes(entries));
    Directory.CreateDirectory(Path.GetDirectoryName(Folder(b)));Directory.Move(stage,Folder(b));Commit(next);pending=null;
 }
 async Task ExportPack(Build b,JsonObject index,string fileOut=null){
    var files=new JsonArray();
    foreach(var item in index){
       var path=item.Value.S("path");if(item.Key.StartsWith("cf:"))continue;var file=PackTarget(Folder(b),path);if(!File.Exists(file))continue;
       using var f=File.OpenRead(file);var hash=Convert.ToHexString(await SHA512.HashDataAsync(f)).ToLowerInvariant();
       Check(hash==item.Value["hashes"].S("sha512"),"hash");
       var urls=item.Value.A("downloads").Select(x=>x.ToString()).Where(x=>x.StartsWith("https://cdn.modrinth.com/")&&!x.Contains('?')).ToArray();
       Check(urls.Length>0,"source");f.Position=0;
       files.Add(JsonSerializer.SerializeToNode(new{path,hashes=new{sha512=hash,sha1=Convert.ToHexString(await SHA1.HashDataAsync(f)).ToLowerInvariant()},downloads=urls,fileSize=f.Length}));
    }
    var deps=new JsonObject{["minecraft"]=b.game};if(b.loader!="vanilla")deps[b.loader=="fabric"?"fabric-loader":b.loader]=b.build.Replace(b.game+"-","");
    var output=fileOut??DialogFile("Modrinth|*.mrpack",true,"Bread.mrpack");if(output==null)return;
    using var mem=new MemoryStream();
    using(var z=new ZipArchive(mem,ZipArchiveMode.Create,true)){
       using var s=z.CreateEntry("modrinth.index.json").Open();
       JsonSerializer.Serialize(s,new{formatVersion=1,game="minecraft",name=b.name,versionId="1.0",files,dependencies=deps});
    }
    Atomic(output,mem.ToArray());
 }
}
