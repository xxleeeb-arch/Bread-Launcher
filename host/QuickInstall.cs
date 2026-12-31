partial class Bread {
 // A few projects publish beta builds on the release channel. Check both fields.
 static readonly Regex PreviewLabel=new(
    @"(?:^|[^a-z])(?:alpha|beta|rc|pre(?:[ _-]?release)?|preview|snapshot|nightly|experimental|dev)(?![a-z])",
    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);

 static bool Stable(JsonNode v,bool cf){
    if(cf){
       if(v.S("releaseType")!="1"||v.S("isAvailable")!="true")return false;
       return !PreviewLabel.IsMatch(v.S("displayName"))&&!PreviewLabel.IsMatch(v.S("fileName"));
    }
    return v.S("version_type")=="release"&&v.S("status")=="listed"&&v.A("files").Count>0&&
       !PreviewLabel.IsMatch(v.S("version_number"))&&!PreviewLabel.IsMatch(v.S("name"));
 }
 static JsonNode NewestStable(IEnumerable<JsonNode> rows,bool cf){
    return rows.Where(v=>Stable(v,cf))
       .OrderByDescending(v=>DateTimeOffset.TryParse(v.S(cf?"fileDate":"date_published"),out var date)?date:DateTimeOffset.MinValue)
       .ThenByDescending(v=>v.S("id"),StringComparer.Ordinal).FirstOrDefault();
 }
 static async Task<JsonNode> ModrinthRelease(string project,Build b,string kind){
    var game=U(JsonSerializer.Serialize(new[]{b.game}));
    var url=Mod+"project/"+Key(project)+"/version?game_versions="+game;
    var rows=(await Get(url)).AsArray().Where(v=>v.S("project_id")==project);
    return NewestStable(await Compatible(rows,b,kind),false);
 }
 static async Task<JsonNode> CurseRelease(string project,Build b,string kind){
    var candidates=new List<JsonNode>();
    var loader=kind is "mod" or "modpack";
    var url=$"mods/{Key(project)}/files?gameVersion={U(b.game)}&pageSize=50";
    if(loader)url+="&modLoaderType="+CurseLoader(b);
    for(int offset=0;;){
       var response=await CurseResponse(url+"&index="+offset);
       var rows=response.A("data");
       candidates.AddRange(rows.Where(v=>v.S("modId")==project&&v.A("gameVersions").Any(x=>x.ToString()==b.game)&&
          (!loader||CurseCompatible(v,b))));
       offset+=rows.Count;
       if(rows.Count==0||offset>=10000||!int.TryParse(response["pagination"].S("totalCount"),out var total)||offset>=total)break;
    }
    return NewestStable(candidates,true);
 }
}
