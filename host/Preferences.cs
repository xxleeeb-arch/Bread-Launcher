// The only preference fields allowed to cross the UI boundary.
// Unknown and malformed fields are not forwarded to a new settings file.
static class Preferences {
 public const int Schema=2;
 public static JsonObject Load(){
    var config=Read("settings.json",new JsonObject());
    var result=Normalize(config);
    if(File.Exists(FileAt("settings.json"))&&(!int.TryParse(config.S("schema"),out int v)||v<Schema))
       Save("settings.json",result);
    return result;
 }
 public static JsonObject Normalize(JsonObject value){
    var result=new JsonObject{["schema"]=Schema};
    if(value.S("schema") is "" or "1"){
       if(value["theme"]==null&&bool.TryParse(value.S("dark"),out bool dark))result["theme"]=dark?"dark":"light";
       if(value["motion"]==null&&value.S("animations")=="false")result["motion"]="off";
    }
    void Choice(string key,params string[] items){
       if(items.Contains(value.S(key)))result[key]=value.S(key);
    }
    void Number(string key,int min,int max){
       if(int.TryParse(value.S(key),out var n))result[key]=Math.Clamp(n,min,max);
    }
    void Text(string key,string pattern){
       var s=value.S(key);
       if(Regex.IsMatch(s,pattern,RegexOptions.CultureInvariant))result[key]=s;
    }
    Choice("material","basic","liquid");Choice("lang","en","ru");Choice("theme","system","dark","light");Choice("motion","full","off","reduce");
    Number("sidebar",64,360);Number("strength",0,100);Number("zoom",100,200);Number("dim",0,85);
    Number("x",0,100);Number("y",0,100);Number("parallel",1,8);
    Text("color",@"\A#[0-9a-fA-F]{6}\z");
    Text("wall",@"\A(mill|swamp|dusk|[a-f0-9]{32}\.(jpg|jpeg|webp|png))\z");
    Text("font",@"\A[a-f0-9]{32}\.(woff2|otf|ttf)\z");
    Text("video",@"\Ahttps://steamcommunity\.com/sharedfiles/filedetails/\?id=[0-9]{6,12}\z");
    Text("account",@"\A[a-f0-9]{32}\z");
    foreach(var key in new[]{"glass","low","offline","minimize","updates","discord","share","news"})
       if(bool.TryParse(value.S(key),out bool b))result[key]=b;
    return result;
 }
}
