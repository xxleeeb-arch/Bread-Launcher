using CmlLib.Core;
using CmlLib.Core.Files;
using CmlLib.Core.Installers;

sealed class VerifiedInstaller(string directory,int parallel):ParallelGameInstaller(3,parallel,128,Http) {
 protected override async Task Download(GameFile file,IProgress<ByteProgress> progress,CancellationToken ct){
    var target=Safe(directory,Path.GetRelativePath(directory,file.Path).Replace('\\','/'));
    var uri=new Uri(file.Url);Check(uri.Scheme=="https","source");
    Directory.CreateDirectory(Path.GetDirectoryName(target));var temp=target+".bread-tmp";
    var hash=file.Hash;
    if(string.IsNullOrEmpty(hash)&&uri.Host=="maven.fabricmc.net")hash=(await Http.GetStringAsync(uri.AbsoluteUri+".sha1",ct)).Trim();
    for(int attempt=0;;attempt++){
       try{
         await base.Download(file with{Path=temp},progress,ct);
         Check(file.Size<=0||new FileInfo(temp).Length==file.Size,"size");
         if(!string.IsNullOrEmpty(hash)){
            using var f=File.OpenRead(temp);
            Check(Convert.ToHexString(await SHA1.HashDataAsync(f,ct)).Equals(hash,StringComparison.OrdinalIgnoreCase),"hash");
         }
         File.Move(temp,target,true);return;
       }catch(HttpRequestException)when(attempt<2){await Task.Delay(500*(attempt+1),ct);}
       finally{File.Delete(temp);}
    }
 }
}
