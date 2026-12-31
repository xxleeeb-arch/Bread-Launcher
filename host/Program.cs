global using System.Diagnostics;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using System.Text.RegularExpressions;
global using System.Net.Http;
global using System.Security.Cryptography;
global using System.IO.Compression;
global using static Store;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

record Build(string id,string name,string game,string loader,string build,int ram,int width,int height,string java,string flags);
record Library(Build[] items,string selected);
static class Store {
 public static readonly string Bin=AppContext.BaseDirectory;
 public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Environment.GetCommandLineArgs().Contains("--packs")?Path.Combine(Environment.CurrentDirectory,"pack-data"):Environment.GetCommandLineArgs().Contains("--integration")?Path.Combine(Environment.CurrentDirectory,"integration-data"):Environment.GetCommandLineArgs().Contains("--smoke")?
    (Environment.GetCommandLineArgs().Contains("--quick")?Path.Combine(Environment.CurrentDirectory,"catalog-check",Guid.NewGuid().ToString("N")):"BreadLauncher-Smoke"):"BreadLauncher");
 public static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(90)};
 public static readonly string CurseKey=Environment.GetEnvironmentVariable("BREAD_CURSEFORGE_KEY");
 static Store(){
    if(CurseKey!=null)Environment.SetEnvironmentVariable("BREAD_CURSEFORGE_KEY",null,EnvironmentVariableTarget.Process);
    Http.DefaultRequestHeaders.UserAgent.ParseAdd("BreadLauncher/0.1.0 (+https://github.com/xxleeeb-arch/Bread-Launcher)");}
 public static string FileAt(string file)=>Path.Combine(Root,file);
 public static void Check(bool ok,string reason="invalid"){if(!ok) throw new InvalidDataException(reason);}
 public static string Key(string value){Check(Regex.IsMatch(value??"",@"\A[a-zA-Z0-9_+.-]{1,130}\z")&&!value.Contains("..")&&value!=".");return value;}
 public static string Id(string value)=>Guid.ParseExact(value,"N").ToString("N");
 public static string U(string v)=>Uri.EscapeDataString(v);
 public static string S(this JsonNode node,string name)=>node?[name]?.ToString()??"";
 public static JsonArray A(this JsonNode node,string name)=>node?[name] as JsonArray??new();
 public static void Atomic(string path,byte[] content){
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    var part=path+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
      using(var stream=File.Create(part)){stream.Write(content);stream.Flush(true);}
      if(File.Exists(path))File.Replace(part,path,path+".bak");else File.Move(part,path);
    }finally{File.Delete(part);}
 }
 public static void Save(string file,object value)=>Atomic(FileAt(file),JsonSerializer.SerializeToUtf8Bytes(value));
 public static T Read<T>(string file,T fallback){
    var path=FileAt(file);
    foreach(var p in new[]{path,path+".bak"})if(File.Exists(p)){
       try{var data=JsonSerializer.Deserialize<T>(File.ReadAllBytes(p));if(data is not null)return data;}
       catch(JsonException){File.Move(p,p+".corrupt-"+Guid.NewGuid());}
    }
    return fallback;
 }
 public static async Task<JsonNode> Get(string url,CancellationToken ct=default)=>JsonNode.Parse(await Http.GetStringAsync(url,ct));
 public static async Task<T> Core<T>(string op,object input,string arg="0"){
    var info=new ProcessStartInfo(Path.Combine(Bin,"bread-core.exe")){RedirectStandardInput=true,RedirectStandardOutput=true,
       StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,CreateNoWindow=true,UseShellExecute=false};
    info.ArgumentList.Add(op);info.ArgumentList.Add(arg);
    using var p=Process.Start(info);
    var result=p.StandardOutput.ReadToEndAsync();
    await p.StandardInput.WriteAsync(JsonSerializer.Serialize(input));p.StandardInput.Close();
    await p.WaitForExitAsync();var body=await result;
    Check(p.ExitCode==0,"core");
    Check(body.StartsWith('{')||body.StartsWith('['),body);
    return JsonSerializer.Deserialize<T>(body);
 }
 public static void Open(string uri)=>Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
 public static string DialogFile(string filter,bool save=false,string name=""){
   using FileDialog d=save?new SaveFileDialog():new OpenFileDialog();
   d.Filter=filter;d.FileName=name;d.RestoreDirectory=true;
   return d.ShowDialog()==DialogResult.OK?d.FileName:null;
 }
 public static string Safe(string folder,string relative){
   Check(relative.Length is >0 and <300&&!relative.Contains('\\')&&!relative.Contains(':')&&!relative.Any(char.IsControl));
   var full=Path.GetFullPath(folder);
   if(Directory.Exists(full))Check(!File.GetAttributes(full).HasFlag(FileAttributes.ReparsePoint),"path");
   foreach(var part in relative.Split('/')){
      Check(part is not "." and not ".."&&part.IndexOfAny(Path.GetInvalidFileNameChars())<0,"path");
      Check(part.Length>0&&!part.EndsWith('.')&&!part.EndsWith(' ')&&!Regex.IsMatch(part,@"^(aux|prn|nul|con|com\d|lpt\d)(\.|$)",RegexOptions.IgnoreCase));
      full=Path.Combine(full,part);
      if(Directory.Exists(full)||File.Exists(full))Check(!File.GetAttributes(full).HasFlag(FileAttributes.ReparsePoint));
   }
   Check(Path.GetFullPath(full).StartsWith(Path.GetFullPath(folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));
   return full;
 }
}

partial class Bread:Form {
 const string Origin="https://bread.invalid/";
 readonly WebView2 web=new(){Dock=DockStyle.Fill,CreationProperties=new(){UserDataFolder=FileAt("browser")}};
 Library lib=Read("library.json",new Library([],""));
 JsonObject settings=Preferences.Load();
 Build Current=>lib.items.FirstOrDefault(b=>b.id==lib.selected)??throw new InvalidDataException("select");
 string Folder(Build b)=>Path.Combine(Data,"instances",Id(b.id));
 string Data=>Read("location.json",FileAt("games"));
 int Limit=>(int)Math.Max(512,GC.GetGCMemoryInfo().TotalAvailableMemoryBytes/1048576-1536);
 bool busy,dirty;
 readonly Stopwatch clock=Stopwatch.StartNew();
 [STAThread] static void Main(string[] args){
    ApplicationConfiguration.Initialize();
    Directory.CreateDirectory(Root);
    if(args.Contains("--verify")){Checks.Run().GetAwaiter().GetResult();return;}
    if(args is ["--link-current"]){
       try{
          using var form=new Bread();
          Task.Run(()=>form.LinkOfficial(form.Current.id)).GetAwaiter().GetResult();
       }catch(Exception e){
          Environment.ExitCode=2;
          Save("link-failure.json",Error(e));
       }
       return;
    }
    using var mutex=new Mutex(true,@"Local\BreadLauncher-"+(args.Contains("--smoke")?"Smoke":args.Contains("--packs")?"PackTests":args.Contains("--integration")?"Integration-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Root.ToUpperInvariant()))):"Desktop"),out bool first);
    if(!first)return;
    if(args.Contains("--integration")){
       var form=new Bread();form.Shown+=async(_,_)=>{try{await form.RecoverJobs();await form.Integration();}catch(Exception e){File.AppendAllText("integration.log",e.ToString());Environment.ExitCode=1;}finally{form.Close();}};
       Application.Run(form);
    }else Application.Run(new Bread());
 }
 bool En=>settings.S("lang")=="en";
 public Bread(){
    Text="Bread Launcher";BackColor=Color.FromArgb(33,28,26);
    Icon=new Icon(Path.Combine(Bin,"web","bread.ico"));
    Size=new Size(1190,756);MinimumSize=new(800,540);StartPosition=FormStartPosition.CenterScreen;
    Controls.Add(web);
    FormClosing+=(_,e)=>{
       if(Environment.GetCommandLineArgs().Contains("--smoke"))return;
       if(dirty||busy)e.Cancel=MessageBox.Show(En?"Close with unsaved changes or unfinished operations?":"Есть несохранённые изменения или незавершённые операции. Закрыть?",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes;
    };
    Resize+=(_,_)=>{if(web.CoreWebView2!=null)Send(new{hidden=WindowState==FormWindowState.Minimized});};
    if(Environment.GetCommandLineArgs().Contains("--integration"))return;
    Shown+=async (_,_)=>{
      try{
       await Task.WhenAll(RecoverJobs(),web.EnsureCoreWebView2Async());
       var w=web.CoreWebView2;
       w.Settings.AreHostObjectsAllowed=false;w.Settings.AreDevToolsEnabled=false;
       w.Settings.AreDefaultContextMenusEnabled=false;w.Settings.AreBrowserAcceleratorKeysEnabled=false;
       w.SetVirtualHostNameToFolderMapping("bread.invalid",Path.Combine(Bin,"web"),CoreWebView2HostResourceAccessKind.Deny);
       Directory.CreateDirectory(FileAt("media"));w.SetVirtualHostNameToFolderMapping("media.invalid",FileAt("media"),CoreWebView2HostResourceAccessKind.DenyCors);w.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=Origin+"index.html";
       w.NewWindowRequested+=(_,e)=>e.Handled=true;
       w.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
       w.WebMessageReceived+=async (_,e)=>{
         if(e.Source!=Origin+"index.html"||w.Source!=e.Source)return;
         JsonNode q;
         try{q=JsonNode.Parse(e.WebMessageAsJson);if(q is not JsonObject)return;}catch{return;}
         var seq=q.S("seq");var op=q.S("op");
         bool exclusive=op is "linkOfficial" or "change" or "backup" or "restore" or "play" or "install" or "content" or "import" or "toggle" or "location" or "java" or "login" or "logout" or "client" or "profile" or "skin" or "cape" or "update" or "export";
         if(op=="install"&&busy&&lib.items.Any(b=>b.id==lib.selected)){
           if(running!=Current.id)await SetJob(Current,"waiting");
           Send(new{seq,value=State()});return;
         }
         if(exclusive&&busy){Send(new{seq,error="busy"});return;}
         if(exclusive)busy=true;
         try{var value=await Dispatch(op,q);Send(new{seq,value});}
         catch(Exception ex){Send(new{seq,error=Error(ex)});}
         finally{if(exclusive){busy=false;_ = Pump();}}
       };
       Directory.CreateDirectory(FileAt("language"));
       w.SetVirtualHostNameToFolderMapping("model.invalid",FileAt("language"),CoreWebView2HostResourceAccessKind.Allow);
       w.Navigate(Origin+"index.html");
      }catch(Exception e){MessageBox.Show(e.Message,Text);Close();}
    };
 }
 static string Error(Exception e)=>e switch{
    InvalidDataException x when Regex.IsMatch(x.Message,"^[a-zA-Z0-9_]+$")=>x.Message,
    OperationCanceledException=>"cancelled",HttpRequestException h=>"http "+h.StatusCode,
    IOException=>"io",UnauthorizedAccessException=>"denied",_=>e.GetType().Name};
 void Send(object msg){
    if(IsDisposed||Disposing||!IsHandleCreated)return;
    if(InvokeRequired){
       try{BeginInvoke((Action)(()=>Send(msg)));}catch(InvalidOperationException)when(IsDisposed||Disposing||!IsHandleCreated){}
       return;
    }
    if(web.CoreWebView2?.Source==Origin+"index.html")web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(msg));
 }
 object State()=>new{lib,settings,swamp=File.Exists(Path.Combine(Bin,"web","swamp.jpg")),limit=Limit,path=Data,accounts=Profiles(),client=Client!=null,clientId=Client,managedClient=ConfiguredClient!=null,discord=DiscordId!=null,cf=Curse!=null,
    friends=Read("friends.json",new JsonArray()),servers=Read("servers.json",new JsonArray()),queue=Jobs,version=Application.ProductVersion.Split('+')[0]};
 async Task<object> Dispatch(string op,JsonNode q){
    var value=q.S("value");
    switch(op){
      case "state":return State();
      case "dirty":dirty=q["value"].GetValue<bool>();break;
      case "ruModel":
        if(modelReady==null||modelReady.IsFaulted||modelReady.IsCanceled)modelReady=Task.Run(LoadModel);
        await modelReady;return true;
      case "linkOfficial":return await LinkOfficial(value);
      case "help":
        Open(value switch{
           "entra"=>"https://entra.microsoft.com/",
           "guide"=>En?"https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app":"https://learn.microsoft.com/ru-ru/entra/identity-platform/quickstart-register-app",
           "review"=>"https://aka.ms/mce-reviewappid",
           "skin"=>"https://www.minecraft.net/en-us/msaprofile/mygames/editskin",
           _=>throw new InvalidDataException("action")
        });break;
      case "client":SetClient(value.Trim());break;
      case "settings":
        var s=q["value"].AsObject();Check(s.ToJsonString().Length<50000);
        var clean=Preferences.Normalize(s);
        Save("settings.json",clean);settings=clean;Presence(null);break;
      case "friends":case "servers":
        Check(q["value"].AsArray().Count<=2000);Save(op+".json",q["value"]);break;
      case "change":await Change(value,q);if(value=="delete"&&Jobs.FirstOrDefault(x=>x.id==q.S("id")) is Job removed)await SetJob(removed with{status="cancel"});break;
      case "folder":Open(Folder(Current));break;
      case "backup":await Backup(Current);break;
      case "restore":await Restore(Current);break;
      case "location":
        using(var d=new FolderBrowserDialog()){
          if(d.ShowDialog()==DialogResult.OK){
            var target=Path.Combine(d.SelectedPath,"BreadGames");
            Check(!Directory.Exists(target),"exists");Check(!target.StartsWith(Data+"\\",StringComparison.OrdinalIgnoreCase));
            await CopyTree(Data,target);Save("location.json",target);
          }
        }break;
      case "versions":return await Versions();
      case "loaders":return await Loaders(q.S("game"),value);
      case "install":case "play":await Game(Current,op=="play",value);break;
      case "java":await AddJava(int.Parse(value));break;
      case "javaFile":return DialogFile("Java|java.exe;javaw.exe");
      case "queue":await QueueControl(value,q.S("id"));break;
      case "enqueue":{
         var b=lib.items.Single(x=>x.id==q.S("id"));
         if(b.id!=running)await SetJob(b,"waiting");
         _=Pump();break;
      }
      case "search":case "files":case "content":case "mods":case "toggle":case "preview":case "import":case "export":return await Catalog(op,q);
      case "login":case "logout":case "profile":case "skin":case "cape":case "texture":return await Account(op,q);
      case "news":case "article":case "ping":case "logs":case "report":case "store":case "wall":case "workshop":case "png":case "font":case "cache":case "updates":case "update":return await Extras(op,q);
      case "ready":await SelfTest();break;
      default:throw new InvalidDataException("action");
    }
    return State();
 }
}


