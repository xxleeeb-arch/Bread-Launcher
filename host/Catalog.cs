partial class Bread {
 const string Mod="https://api.modrinth.com/v2/";
 static string Curse=>Environment.GetEnvironmentVariable("BREAD_CURSEFORGE_KEY");
 static async Task<JsonNode> CF(string url){
    Check(!string.IsNullOrEmpty(Curse),"key");
    using var req=new HttpRequestMessage(HttpMethod.Get,"https://api.curseforge.com/v1/"+url);
    req.Headers.Add("x-api-key",Curse);using var res=await Http.SendAsync(req);
    res.EnsureSuccessStatusCode();return JsonNode.Parse(await res.Content.ReadAsStringAsync())["data"];
 }
 static string DirectoryFor(string type)=>type switch{"mod"=>"mods","resourcepack"=>"resourcepacks","shader"=>"shaderpacks","modpack"=>"packs",_=>throw new InvalidDataException("type")};
 static bool Compatible(JsonNode v,Build b,string type)=>v.A("game_versions").Any(g=>g.ToString()==b.game)&&(type!="mod"||v.A("loaders").Any(l=>l.ToString()==b.loader));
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
         var rows=await CF($"mods/search?gameId=432&classId={cls}&searchFilter={query}&pageSize=12&index={page*12}&sortField={(sort=="downloads"?6:3)}&sortOrder=desc");
         return rows.AsArray().Select(i=>new{id=i.S("id"),name=i.S("name"),description=i.S("summary"),image=i["logo"].S("thumbnailUrl")});
       }
       var facets=new List<string[]>{new[]{"project_type:"+type}};
       if(q.S("compatible")=="true"){facets.Add(["versions:"+Current.game]);if(type=="mod")facets.Add(["categories:"+Current.loader]);}
       Check(sort is "downloads" or "updated" or "relevance" or "newest");
       var r=await Get(Mod+$"search?query={query}&index={sort}&offset={page*12}&limit=12&facets="+U(JsonSerializer.Serialize(facets)));
       return r.A("hits").Select(i=>new{id=i.S("project_id"),name=i.S("title"),description=i.S("description"),image=i.S("icon_url")});
    }
    if(op=="files"){
       var id=Key(value);
       if(cf){
         var project=await CF("mods/"+id);
         var files=await CF($"mods/{id}/files?pageSize=50&gameVersion="+U(Current.game));
         return new{body=project.S("summary"),files=files.AsArray().Select(i=>new{id=i.S("id"),name=i.S("displayName"),optional=Array.Empty<string>(),manual=i.S("downloadUrl")==""||project.S("allowModDistribution")=="false"})};
       }
       var meta=await Get(Mod+"project/"+id);var versions=(await Get(Mod+"project/"+id+"/version")).AsArray();
       return new{body=meta.S("body"),files=versions.Where(v=>Compatible(v,Current,type)).Select(v=>new{id=v.S("id"),name=v.S("name"),
          optional=v.A("dependencies").Where(d=>d.S("dependency_type")=="optional").Select(d=>d.S("project_id")).Where(d=>d!="")})};
    }
    if(op=="preview")return await Preview(DialogFile("Modrinth|*.mrpack"));
    if(op=="import"){await ImportPack();return State();}
    var b=Current;var folder=Folder(b);var db=Path.Combine(folder,".bread-content.json");
    JsonObject index=File.Exists(db)?JsonNode.Parse(File.ReadAllText(db)).AsObject():new();
    if(op=="export"){await ExportPack(b,index);return null;}
    if(op=="mods"){
       return Directory.GetFiles(Safe(folder,"mods")).Select(Path.GetFileName).Where(n=>n.EndsWith(".jar")||n.EndsWith(".jar.disabled")).ToArray();
    }
    if(op=="toggle"){
       var file=Safe(folder,"mods/"+value);Check(Path.GetFileName(value)==value&&(file.EndsWith(".jar")||file.EndsWith(".jar.disabled")));
       await Backup(b);File.Move(file,file.EndsWith(".jar")?file+".disabled":file[..^9]);return null;
    }
    var dir=DirectoryFor(type);var stage=Path.Combine(Data,"staging",Guid.NewGuid().ToString("N"));
    var filesToMove=new List<(string temp,string target,string old)>();
    if(cf){
       var id=Key(q.S("project"));var meta=await CF("mods/"+id);var file=await CF($"mods/{id}/files/"+Key(value));
       var name=Filename(file.S("fileName"));var target=Safe(folder,dir+"/"+name);var temp=Safe(stage,name);
       var games=file.A("gameVersions").Select(x=>x.ToString().ToLowerInvariant());
       Check(games.Contains(b.game.ToLowerInvariant())&&(type!="mod"||games.Contains(b.loader)),"build");
       Check(!file.A("dependencies").Any(d=>d.S("relationType") is "3" or "5"),"dependencies");
       var hash=file.A("hashes").First(h=>h.S("algo")=="1").S("value");
       if(file.S("downloadUrl")==""||meta.S("allowModDistribution")=="false"||file.S("isAvailable")!="true"){
          var site=new Uri(meta["links"].S("websiteUrl"));Check(site.Scheme=="https"&&site.Host=="www.curseforge.com");Open(site.AbsoluteUri+"/files/"+Key(value));
          var local=DialogFile("Mod|*.jar;*.zip");if(local==null)return null;
          Directory.CreateDirectory(stage);File.Copy(local,temp);
          using var stream=File.OpenRead(temp);Check(Convert.ToHexString(await SHA1.HashDataAsync(stream)).Equals(hash,StringComparison.OrdinalIgnoreCase),"hash");
       }else await Download(file.S("downloadUrl"),temp,hash,default);
       Check(type!="modpack","format");filesToMove.Add((temp,target,null));
    }else{
       var seen=new Dictionary<string,string>();var conflicts=new HashSet<string>();
       async Task Resolve(JsonNode v,string kind){
          var project=Key(v.S("project_id"));var id=Key(v.S("id"));
          if(seen.TryGetValue(project,out var other)){Check(other==id,"conflict");return;}
          Check(seen.Count<100&&Compatible(v,b,kind),"build");seen[project]=id;
          var file=v.A("files").FirstOrDefault(f=>f.S("primary")=="true")??v.A("files").First();
          var path=DirectoryFor(kind)+"/"+Filename(file.S("filename"));
          var tmp=Safe(stage,path);var url=file.S("url");Check(new Uri(url).Host=="cdn.modrinth.com");
          await Download(url,tmp,file["hashes"].S("sha512"),default);
          if(kind=="modpack"){pending=tmp;return;}
          var previous=index[project].S("path");
          filesToMove.Add((tmp,Safe(folder,path),previous==""?null:Safe(folder,previous)));
          var blocked=new JsonArray();
          foreach(var d in v.A("dependencies")){
             var dp=d.S("project_id");var dv=d.S("version_id");var rel=d.S("dependency_type");
             if(rel=="incompatible"){conflicts.Add(dp);blocked.Add(dp);continue;}
             if(rel!="required"&&!(rel=="optional"&&q.A("optional").Any(x=>x.ToString()==dp)))continue;
             JsonNode dep=dv!=""?await Get(Mod+"version/"+Key(dv)):
               (await Get(Mod+"project/"+Key(dp)+"/version")).AsArray().FirstOrDefault(x=>Compatible(x,b,"mod"));
             Check(dep!=null,"dependencies");await Resolve(dep,"mod");
          }
          index[project]=new JsonObject{["version"]=id,["path"]=path,["blocked"]=blocked,["hashes"]=file["hashes"].DeepClone(),["downloads"]=new JsonArray(url),["fileSize"]=file["size"].DeepClone()};
       }
       var chosen=await Get(Mod+"version/"+Key(value));
       Check(chosen.S("project_id")==q.S("project"),"invalid");
       var project=await Get(Mod+"project/"+Key(q.S("project")));Check(project.S("project_type")==type,"type");
       await Resolve(chosen,type);if(type=="modpack")return await Preview(pending);
       foreach(var pair in index)foreach(var id in pair.Value.A("blocked"))conflicts.Add(id.ToString());
       Check(!conflicts.Any(index.ContainsKey),"conflict");
    }
    await Backup(b);
    foreach(var (temp,target,old) in filesToMove){
       if(old!=null&&old!=target&&File.Exists(old))File.Delete(old);
       Directory.CreateDirectory(Path.GetDirectoryName(target));File.Move(temp,target,true);
    }
    Atomic(db,JsonSerializer.SerializeToUtf8Bytes(index));return new{count=filesToMove.Count};
 }
 string pending,pendingHash;
 static JsonNode Index(ZipArchive zip){
    Check(zip.Entries.Count is >0 and <20000&&zip.Entries.Sum(e=>e.Length)<4294967296,"size");
    var entry=zip.Entries.Single(e=>e.FullName=="modrinth.index.json");Check(entry.Length<=8388608,"size");
    using var stream=entry.Open();var index=JsonNode.Parse(stream);
    Check(index.S("game")=="minecraft"&&index.S("formatVersion")=="1"&&index["files"] is JsonArray&&index["dependencies"] is JsonObject,"format");
    return index;
 }
 static Build FromPack(JsonNode index){
    var deps=index["dependencies"].AsObject();var loader="vanilla";var version="";var game=Key(deps.S("minecraft"));
    foreach(var p in deps)if(p.Key!="minecraft"){
       Check(loader=="vanilla","loader");loader=p.Key switch{"fabric-loader"=>"fabric","forge"=>"forge","neoforge"=>"neoforge",_=>throw new InvalidDataException("loader")};
       version=(loader=="forge"?game+"-":"")+Key(p.Value.ToString());
    }
    return new(Guid.NewGuid().ToString("N"),index.S("name"),game,loader,version,3072,1280,720,"","");
 }
 async Task<object> Preview(string file){
    if(file==null)return null;
    using var f=File.OpenRead(file);var hash=Convert.ToHexString(await SHA256.HashDataAsync(f));f.Position=0;
    using var zip=new ZipArchive(f);var index=Index(zip);var build=FromPack(index);
    foreach(var entry in zip.Entries)Safe(Data,entry.FullName.TrimEnd('/'));
    foreach(var row in index.A("files"))Safe(Data,row.S("path"));
    pending=file;pendingHash=hash;return new{build,files=index.A("files").Count,overrides=zip.Entries.Count-1};
 }
 static string PackTarget(string stage,string relative){
    Check(relative.StartsWith("mods/")||relative.StartsWith("resourcepacks/")||relative.StartsWith("shaderpacks/")||relative.StartsWith("config/")||
          relative.StartsWith("scripts/")||relative.StartsWith("kubejs/")||relative=="options.txt","path");
    Check(!Regex.IsMatch(relative,@"\.(exe|com|bat|cmd|ps1|lnk|dll|vbs|scr|url)$",RegexOptions.IgnoreCase),"path");
    return Safe(stage,relative);
 }
 async Task ImportPack(){
    Check(pending!=null);using var f=File.OpenRead(pending);Check(Convert.ToHexString(await SHA256.HashDataAsync(f))==pendingHash,"hash");f.Position=0;
    using var zip=new ZipArchive(f);var index=Index(zip);var b=FromPack(index);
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
 async Task ExportPack(Build b,JsonObject index){
    var files=new JsonArray();
    foreach(var item in index){
       var path=item.Value.S("path");var file=PackTarget(Folder(b),path);if(!File.Exists(file))continue;
       using var f=File.OpenRead(file);var hash=Convert.ToHexString(await SHA512.HashDataAsync(f)).ToLowerInvariant();
       Check(hash==item.Value["hashes"].S("sha512"),"hash");
       var urls=item.Value.A("downloads").Select(x=>x.ToString()).Where(x=>x.StartsWith("https://cdn.modrinth.com/")&&!x.Contains('?')).ToArray();
       Check(urls.Length>0,"source");f.Position=0;
       files.Add(JsonSerializer.SerializeToNode(new{path,hashes=new{sha512=hash,sha1=Convert.ToHexString(await SHA1.HashDataAsync(f)).ToLowerInvariant()},downloads=urls,fileSize=f.Length}));
    }
    var deps=new JsonObject{["minecraft"]=b.game};if(b.loader!="vanilla")deps[b.loader=="fabric"?"fabric-loader":b.loader]=b.build.Replace(b.game+"-","");
    var output=DialogFile("Modrinth|*.mrpack",true,"Bread.mrpack");if(output==null)return;
    using var mem=new MemoryStream();
    using(var z=new ZipArchive(mem,ZipArchiveMode.Create,true)){
       using var s=z.CreateEntry("modrinth.index.json").Open();
       JsonSerializer.Serialize(s,new{formatVersion=1,game="minecraft",name=b.name,versionId="1.0",files,dependencies=deps});
    }
    Atomic(output,mem.ToArray());
 }
}
