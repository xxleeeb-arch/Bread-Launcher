using System.Net.Sockets;
using System.Buffers.Binary;
using System.Net;
using Microsoft.Web.WebView2.Core;
partial class Bread {
 internal static string Clean(string line)=>Regex.Replace(Regex.Replace(line.Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"%USER%",StringComparison.OrdinalIgnoreCase),
    @"(?i)(bearer|access[_-]?token|refresh[_-]?token|authorization|password|sessionid|x-api-key|--uuid)\b[\s"":=]+[^\s"",]+","$1 ***"),@"[a-zA-Z0-9._+/=-]{48,}|[\w.+-]+@[\w.-]+","***");
 static (string host,int port) Address(string address){
   Check(Regex.IsMatch(address,@"^[a-zA-Z0-9._-]+(:\d{1,5})?$")&&address.Length<=254,"address");
   var parts=address.Split(':');var port=parts.Length==2?int.Parse(parts[1]):25565;
   Check(port is >0 and <=65535,"address");return (parts[0],port);
 }
 async Task<object> Ping(string address){
    Check(Read("servers.json",new JsonArray()).Any(s=>s.S("address")==address),"address");
    var (host,port)=Address(address);using var client=new TcpClient();
    using var timeout=new CancellationTokenSource(4500);var ct=timeout.Token;
    await client.ConnectAsync(host,port,ct);using var stream=client.GetStream();
    static byte[] Var(int n){var b=new List<byte>();while(n>127){b.Add((byte)(n|128));n>>=7;}b.Add((byte)n);return b.ToArray();}
    async Task<int> ReadVar(){
       int value=0;var buf=new byte[1];
       for(int shift=0;shift<35;shift+=7){await stream.ReadExactlyAsync(buf,ct);value|=(buf[0]&127)<<shift;if(buf[0]<128)return value;}
       throw new InvalidDataException("address");
    }
    var name=Encoding.UTF8.GetBytes(host);byte[] packet=[0,..Var(767),..Var(name.Length),..name,(byte)(port>>8),(byte)port,1];
    await stream.WriteAsync(new byte[]{ }.Concat(Var(packet.Length)).Concat(packet).Concat(new byte[]{1,0}).ToArray(),ct);
    Check(await ReadVar() is >0 and <2097152&&await ReadVar()==0);var len=await ReadVar();Check(len is >0 and <1048576);
    var buf=new byte[len];await stream.ReadExactlyAsync(buf,ct);var data=JsonNode.Parse(buf);
    var sw=Stopwatch.StartNew();await stream.WriteAsync(new byte[]{9,1,0,0,0,0,0,0,0,1},ct);await stream.ReadExactlyAsync(new byte[10],ct);
    string TextOf(JsonNode n)=>n is JsonObject?n.S("text")+string.Concat(n.A("extra").Select(TextOf)):n?.ToString();
    return new{ping=sw.ElapsedMilliseconds,online=data["players"].S("online"),max=data["players"].S("max"),motd=Regex.Replace(TextOf(data["description"])??"","§.",""),version=data["version"].S("name")};
 }
 static readonly string[] WorkshopIds=["3120899076","2632049677","2902939420"];
 object Wallpaper(string value,string action){
    var match=Regex.Match(value,@"^https://steamcommunity\.com/sharedfiles/filedetails/\?id=([0-9]{6,12})$");Check(match.Success,"address");
    var id=match.Groups[1].Value;
    if(action=="open"){Open(value);return null;}
    var steam=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null)?.ToString();
    Check(steam!=null,"steam");var root=Path.Combine(steam,"steamapps");
    var dir=Path.GetFullPath(Path.Combine(root,"workshop","content","431960",id));
    var json=Path.Combine(dir,"project.json");Check(File.Exists(json),"subscribe");
    var project=JsonNode.Parse(File.ReadAllText(json));var path=Safe(dir,project.S("file"));
    Check(File.Exists(path),"subscribe");
    if(project.S("type").Equals("video",StringComparison.OrdinalIgnoreCase)){
       Check(Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".webm");
       web.CoreWebView2.SetVirtualHostNameToFolderMapping("wall.invalid",dir,CoreWebView2HostResourceAccessKind.DenyCors);
       return "https://wall.invalid/"+U(Path.GetFileName(path));
    }
    Check(project.S("type").Equals("scene",StringComparison.OrdinalIgnoreCase)&&path.EndsWith(".pkg"),"format");
    Check(action=="window","scene");
    var start=new ProcessStartInfo(Path.Combine(root,"common","wallpaper_engine","wallpaper64.exe")){UseShellExecute=false};
    foreach(var a in new[]{"-control","openWallpaper","-file",path,"-playInWindow","Bread "+id,"-width","960","-height","540"})start.ArgumentList.Add(a);
    Process.Start(start);return null;
 }
 async Task<object> Extras(string op,JsonNode q){
    var value=q.S("value");
    switch(op){
      case "workshop":return Wallpaper(value,q.S("action"));
      case "png":{
        var bytes=Png(value);var path=DialogFile("PNG|*.png",true,"Bread.png");if(path!=null)File.WriteAllBytes(path,bytes);return path!=null;
      }
      case "font":case "wall":{
        var font=op=="font";var file=DialogFile(font?"Font|*.ttf;*.woff2;*.otf":"Image|*.png;*.jpg;*.jpeg;*.webp");if(file==null)return null;
        var ext=Path.GetExtension(file).ToLowerInvariant();Check((font?new[]{".ttf",".otf",".woff2"}:new[]{".png",".jpg",".jpeg",".webp"}).Contains(ext)&&new FileInfo(file).Length<16777216);
        var dir=FileAt("media");Directory.CreateDirectory(dir);var name=Guid.NewGuid().ToString("N")+ext;File.Copy(file,Path.Combine(dir,name));return name;
      }
      case "news":{
        var list=await Cached("news","https://launchercontent.mojang.com/v2/javaPatchNotes.json");
        return list.A("entries").Take(24).Select(i=>new{title=i.S("title"),date=i.S("date"),url=i.S("contentPath"),image="https://launchercontent.mojang.com"+i["image"].S("url")});
      }
      case "article":{
        Check(Regex.IsMatch(value,@"^javaPatchNotes/[\w.-]+\.json$"));var path="https://launchercontent.mojang.com/v2/"+value;
        if(q.S("open")=="true"){Open(path);return null;}
        var entry=await Cached(Key(Path.GetFileName(value)),path);
        return WebUtility.HtmlDecode(Regex.Replace(entry.S("body"),"<[^>]*>"," "));
      }
      case "ping":return await Ping(value);
      case "logs":case "report":{
        var dir=Folder(Current);var reports=Path.Combine(dir,"crash-reports");
        var files=new List<string>{"logs/latest.log"};
        if(Directory.Exists(reports))files.AddRange(Directory.GetFiles(reports,"*.txt").Select(p=>"crash-reports/"+Path.GetFileName(p)));
        if(value=="")value=files[0];Check(files.Contains(value));
        var path=Safe(dir,value);string body="";
        if(File.Exists(path)){
           using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
           stream.Position=Math.Max(0,stream.Length-512000);using var reader=new StreamReader(stream);body=Clean(await reader.ReadToEndAsync());
        }
        if(op=="report"){var save=DialogFile("Text|*.txt",true,"Bread-report.txt");if(save!=null)File.WriteAllText(save,Environment.OSVersion+"\n"+Current.game+"\n"+body);}
        return new{files,body};
      }
      case "store":{
        Check(value is "bedrock" or "dungeons" or "launcher","action");
        var bed=value=="bedrock";var launcher=value=="launcher";var start=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe");
        var ps=new ProcessStartInfo(start){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
        ps.ArgumentList.Add("-NoProfile");ps.ArgumentList.Add("-Command");ps.ArgumentList.Add("Get-StartApps | Select-Object -ExpandProperty AppID");
        using var child=Process.Start(ps);var apps=(await child.StandardOutput.ReadToEndAsync()).Split('\n').Select(x=>x.Trim());
        var pattern=value switch{
          "launcher"=>@"^Microsoft\.4297127D64EC6_8wekyb3d8bbwe![\w.]+$",
          "bedrock"=>@"^Microsoft\.Minecraft(UWP|Windows)_8wekyb3d8bbwe![\w.]+$",
          _=>@"^Microsoft\.Lovika_8wekyb3d8bbwe![\w.]+$"};
        var id=apps.FirstOrDefault(x=>Regex.IsMatch(x,pattern,RegexOptions.IgnoreCase));
        var legacy=launcher&&id==null?new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}
          .Select(f=>Path.Combine(Environment.GetFolderPath(f),"Minecraft Launcher","MinecraftLauncher.exe"))
          .FirstOrDefault(File.Exists):null;
        if(q.S("open")=="true"){
           if(id!=null)Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),@"shell:AppsFolder\"+id);
           else if(legacy!=null)Process.Start(new ProcessStartInfo(legacy){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(legacy)});
           else Open(launcher?"https://www.minecraft.net/download":bed?"https://www.minecraft.net/store/minecraft-java-bedrock-edition-pc":"https://www.minecraft.net/store/minecraft-dungeons");
        }return id!=null||legacy!=null;
      }
      case "cache":if(Directory.Exists(FileAt("cache")))foreach(var file in Directory.GetFiles(FileAt("cache")))File.Delete(file);return null;
      case "updates":case "update":return await UpdateCheck(op=="update");
    }
    throw new InvalidDataException("action");
 }
 static bool Installed=>Path.GetFullPath(Environment.ProcessPath).StartsWith(
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Bread Launcher")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
 async Task<object> UpdateCheck(bool apply){
    var r=await Get("https://api.github.com/repos/xxleeeb-arch/Bread-Launcher/releases/latest");
    var tag=r.S("tag_name");Check(Version.TryParse(tag.TrimStart('v'),out var version)&&Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$"),"version");
    var key=Path.Combine(Bin,"update-public.pem");bool newer=version>Version.Parse(Application.ProductVersion.Split('+')[0]);
    if(apply){
       Check(newer&&File.Exists(key)&&Installed,"signature");
       var url="https://github.com/xxleeeb-arch/Bread-Launcher/releases/download/"+tag+"/BreadSetup.exe";
       var signature=await Http.GetByteArrayAsync(url+".sig");
       using var rsa=RSA.Create();rsa.ImportFromPem(File.ReadAllText(key));
       var file=FileAt("update-"+Guid.NewGuid()+".exe");
       using var res=await Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead);res.EnsureSuccessStatusCode();
       using(var f=File.Create(file)){
         var sw=Stopwatch.StartNew();using var src=await res.Content.ReadAsStreamAsync();var buffer=new byte[131072];int count;
         while((count=await src.ReadAsync(buffer))>0){await f.WriteAsync(buffer.AsMemory(0,count));Check(f.Length<300000000);Progress(f.Length,res.Content.Headers.ContentLength??0,sw.ElapsedMilliseconds);}
       }
       using var read=File.OpenRead(file);
       Check(rsa.VerifyData(read,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pss),"signature");
       Check(FileVersionInfo.GetVersionInfo(file).ProductVersion==version.ToString(),"signature");
       Process.Start(file);Close();
    }
    return new{tag,notes=r.S("body"),newer,enabled=File.Exists(key)&&Installed};
 }
}
