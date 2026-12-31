using CmlLib.Core.Auth;
using Microsoft.Identity.Client;
using System.Net.Http.Headers;
using System.Net.Http.Json;
partial class Bread {
 static string ConfiguredClient=>Guid.TryParse(Environment.GetEnvironmentVariable("BREAD_CLIENT_ID"),out var id)&&id!=Guid.Empty?id.ToString():null;
 string Client=>ConfiguredClient??(Guid.TryParse(Read("client.json",""),out var id)&&id!=Guid.Empty?id.ToString():null);
 void SetClient(string input){
    Check(ConfiguredClient==null&&Tickets().Count==0,"signedIn");
    if(input.Length==0){Save("client.json","");return;}
    Check(Guid.TryParseExact(input,"D",out var id)&&id!=Guid.Empty,"clientId");
    Save("client.json",id.ToString());
 }
 static string DiscordId=>Environment.GetEnvironmentVariable("BREAD_DISCORD_ID");
 const string Mc="https://api.minecraftservices.com/";
 const string ProfileUrl=Mc+"minecraft/profile";
 DiscordRPC.DiscordRpcClient rpc;
 void Presence(Build b){
    rpc?.Dispose();rpc=null;
    if(DiscordId==null||settings.S("discord")!="true")return;
    try{
       rpc=new(DiscordId);rpc.Initialize();
       rpc.SetPresence(new DiscordRPC.RichPresence{Details=b==null?"Bread Launcher":settings.S("share")=="true"?b.name+" • "+b.game:"Minecraft Java Edition"});
    }catch{rpc?.Dispose();rpc=null;}
 }
 record Ticket(string id,string name,string token,DateTime expires,string account,JsonNode profile);
 const string Vault="accounts.dat";
 static byte[] Protect(byte[] bytes)=>ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);
 static byte[] Unprotect(byte[] bytes)=>ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser);
 List<Ticket> Tickets()=>File.Exists(FileAt(Vault))?JsonSerializer.Deserialize<List<Ticket>>(Unprotect(File.ReadAllBytes(FileAt(Vault)))):[];
 void StoreTickets(List<Ticket> items){
    Atomic(FileAt(Vault),Protect(JsonSerializer.SerializeToUtf8Bytes(items)));File.Delete(FileAt(Vault)+".bak");
 }
 object Profiles()=>Tickets().Select(x=>new{x.name,x.id,x.expires,x.profile});
 Ticket Chosen()=>Tickets().FirstOrDefault(t=>t.id==settings.S("account"))??throw new InvalidDataException("login");
 IPublicClientApplication Msal(){
    Check(Client!=null,"client");
    var app=PublicClientApplicationBuilder.Create(Client).WithAuthority("https://login.microsoftonline.com/consumers").WithRedirectUri("http://localhost").Build();
    var file=FileAt("msal.bin");
    app.UserTokenCache.SetBeforeAccess(a=>{if(File.Exists(file))a.TokenCache.DeserializeMsalV3(Unprotect(File.ReadAllBytes(file)));});
    app.UserTokenCache.SetAfterAccess(a=>{if(a.HasStateChanged){Atomic(file,Protect(a.TokenCache.SerializeMsalV3()));File.Delete(file+".bak");}});
    return app;
 }
 async Task<JsonNode> Authorized(string token,string endpoint,HttpMethod method,HttpContent body=null){
    using var req=new HttpRequestMessage(method,endpoint){Content=body};
    req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
    using var resp=await Http.SendAsync(req);resp.EnsureSuccessStatusCode();
    var text=await resp.Content.ReadAsStringAsync();
    return text.Length==0?new JsonObject():JsonNode.Parse(text);
 }
 async Task<Ticket> Login(Ticket prior=null){
    var app=Msal();string[] scopes=["XboxLive.signin"];
    var auth=prior==null?await app.AcquireTokenInteractive(scopes).WithUseEmbeddedWebView(false).WithPrompt(Prompt.SelectAccount).ExecuteAsync():
      await app.AcquireTokenSilent(scopes,await app.GetAccountAsync(prior.account)).ExecuteAsync();
    async Task<JsonNode> Post(string url,object data){
       using var res=await Http.PostAsync(url,new StringContent(JsonSerializer.Serialize(data),Encoding.UTF8,"application/json"));
       res.EnsureSuccessStatusCode();return JsonNode.Parse(await res.Content.ReadAsStringAsync());
    }
    var xbox=await Post("https://user.auth.xboxlive.com/user/authenticate",new{
        Properties=new{AuthMethod="RPS",SiteName="user.auth.xboxlive.com",RpsTicket="d="+auth.AccessToken},
        RelyingParty="http://auth.xboxlive.com",TokenType="JWT"});
    var xsts=await Post("https://xsts.auth.xboxlive.com/xsts/authorize",new{Properties=new{SandboxId="RETAIL",UserTokens=new[]{xbox.S("Token")}},
        RelyingParty="rp://api.minecraftservices.com/",TokenType="JWT"});
    var hash=xsts["DisplayClaims"]["xui"][0].S("uhs");
    var mc=await Post(Mc+"authentication/login_with_xbox",new{identityToken="XBL3.0 x="+hash+";"+xsts.S("Token")});
    var token=mc.S("access_token");Check(token.Length>0,"login");
    var rights=await Authorized(token,Mc+"entitlements/mcstore",HttpMethod.Get);
    Check(rights.A("items").Any(i=>i.S("name") is "game_minecraft" or "product_minecraft"),"license");
    var profile=await Authorized(token,ProfileUrl,HttpMethod.Get);
    var id=Id(profile.S("id"));Check(prior==null||prior.id==id,"login");
    var t=new Ticket(id,profile.S("name"),token,DateTime.UtcNow.AddSeconds((int)mc["expires_in"]-90),auth.Account.HomeAccountId.Identifier,profile);
    var all=Tickets();all.RemoveAll(x=>x.id==id);all.Add(t);StoreTickets(all);settings["account"]=id;Save("settings.json",settings);
    return t;
 }
 async Task<MSession> Session(bool offline){
    var t=Chosen();
    if(offline)Check(t.expires>DateTime.UtcNow,"expired");else t=await Login(t);
    return new MSession{Username=t.name,UUID=t.id,AccessToken=t.token,UserType="msa"};
 }
 static byte[] Png(string data,bool cape=false){
    Check(data.StartsWith("data:image/png;base64,")&&data.Length<1500000);
    var bytes=Convert.FromBase64String(data.Split(',')[1]);
    Check(bytes.Length>32&&Convert.ToHexString(bytes[..8])=="89504E470D0A1A0A"&&
       System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16))==64&&
       System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)) is 32 or 64);
    using var image=Image.FromStream(new MemoryStream(bytes),false,true);
    Check(image.Width==64&&(!cape||image.Height==32));return bytes;
 }
 async Task<object> Account(string op,JsonNode q){
    if(op=="login"){await Login();return State();}
    var t=Chosen();
    if(op=="logout"){
      if(Client!=null){var app=Msal();var a=await app.GetAccountAsync(t.account);if(a!=null)await app.RemoveAsync(a);}
      var rest=Tickets();rest.RemoveAll(x=>x.id==t.id);StoreTickets(rest);settings["account"]=rest.FirstOrDefault()?.id??"";Save("settings.json",settings);return State();
    }
    if(op=="texture"){
       var obj=t.profile.A("skins").Concat(t.profile.A("capes")).Single(i=>i.S("id")==q.S("value"));
       var url=new Uri(obj.S("url"));Check(url.Host=="textures.minecraft.net"&&Regex.IsMatch(url.AbsolutePath,"^/texture/[0-9a-f]+$"));
       return "data:image/png;base64,"+Convert.ToBase64String(await Http.GetByteArrayAsync("https://textures.minecraft.net"+url.AbsolutePath));
    }
    if(t.expires<=DateTime.UtcNow)t=await Login(t);
    if(op=="skin"){
       using var data=new MultipartFormDataContent();
       data.Add(new StringContent(q.S("model")=="slim"?"slim":"classic"),"variant");
       var file=new ByteArrayContent(Png(q.S("value")));file.Headers.ContentType=new("image/png");data.Add(file,"file","bread.png");
       await Authorized(t.token,ProfileUrl+"/skins",HttpMethod.Post,data);
    }
    if(op=="cape"){
       var value=q.S("value");Check(value==""||t.profile.A("capes").Any(i=>i.S("id")==value));
       await Authorized(t.token,ProfileUrl+"/capes/active",value==""?HttpMethod.Delete:HttpMethod.Put,value==""?null:JsonContent.Create(new{capeId=value}));
    }
    var profile=await Authorized(t.token,ProfileUrl,HttpMethod.Get);
    var all=Tickets();all.RemoveAll(x=>x.id==t.id);all.Add(t with{profile=profile});StoreTickets(all);return State();
 }
}
