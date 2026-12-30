using System.Net;
partial class Bread {
 static bool Installed=>Path.GetFullPath(Environment.ProcessPath).StartsWith(
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Bread Launcher")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
 static string UpdateKey(){
    using var stream=typeof(Bread).Assembly.GetManifestResourceStream("Bread.UpdatePublicKey");
    if(stream==null)return null;
    using var reader=new StreamReader(stream);return reader.ReadToEnd();
 }
 internal static bool ValidSignature(Stream payload,byte[] signature,string key){
    if(string.IsNullOrEmpty(key)||signature==null||signature.Length is <256 or >1024)return false;
    using var rsa=RSA.Create();rsa.ImportFromPem(key);
    return rsa.KeySize>=2048&&rsa.VerifyData(payload,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
 }
 const string ReleaseSource="https://api.github.com/repos/xxleeeb-arch/Bread-Launcher/releases/latest";
 async Task<object> UpdateCheck(bool apply,string requested){
    JsonNode r;
    try{r=await Get(ReleaseSource);}
    catch(HttpRequestException e)when(e.StatusCode==HttpStatusCode.NotFound&&!apply){
       return new{empty=true,newer=false,enabled=false};
    }
    var tag=r.S("tag_name");
    Check(Version.TryParse(tag.TrimStart('v'),out var version)&&Regex.IsMatch(tag,@"\Av\d+\.\d+\.\d+\z"),"version");
    Check(r.S("draft")=="false"&&r.S("prerelease")=="false","version");
    var key=UpdateKey();
    bool newer=version>Version.Parse(Application.ProductVersion.Split('+')[0]);
    var enabled=key!=null&&Installed;
    if(apply){
       Check(!dirty&&newer&&enabled&&requested==tag,"signature");
       var url="https://github.com/xxleeeb-arch/Bread-Launcher/releases/download/"+tag+"/BreadSetup.exe";
       using var sigResponse=await Http.GetAsync(url+".sig",HttpCompletionOption.ResponseHeadersRead);
       sigResponse.EnsureSuccessStatusCode();
       await sigResponse.Content.LoadIntoBufferAsync(1024);
       var signature=await sigResponse.Content.ReadAsByteArrayAsync();
       var file=FileAt("update-"+Guid.NewGuid()+".exe");
       bool started=false;
       try{
         using var res=await Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead);res.EnsureSuccessStatusCode();
         Check(res.Content.Headers.ContentLength is null or <300000000,"size");
         using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            var sw=Stopwatch.StartNew();using var src=await res.Content.ReadAsStreamAsync();var buffer=new byte[131072];int count;
            while((count=await src.ReadAsync(buffer))>0){
              Check(f.Length+count<300000000,"size");await f.WriteAsync(buffer.AsMemory(0,count));
              Progress(f.Length,res.Content.Headers.ContentLength??0,sw.ElapsedMilliseconds);
            }
            f.Flush(true);
         }
         using var read=File.OpenRead(file);
         Check(await Task.Run(()=>ValidSignature(read,signature,key)),"signature");
         Check(FileVersionInfo.GetVersionInfo(file).ProductVersion==version.ToString(),"signature");
         using var setup=Process.Start(new ProcessStartInfo(file){UseShellExecute=false,WorkingDirectory=Root});
         started=true;
         BeginInvoke((Action)Close);
       }finally{if(!started)File.Delete(file);}
    }
    return new{tag,notes=r.S("body"),newer,enabled};
 }
}
