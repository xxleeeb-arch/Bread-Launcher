using CmlLib.Core;
using CmlLib.Core.Files;
using CmlLib.Core.Installers;

sealed class VerifiedInstaller(string directory,int parallel):GameInstallerBase(Http) {
 // Keep the denominator stable and propagate worker failures even with a full queue.
 public Action<int,int,long,int> Report=delegate{};
 protected override async ValueTask Install(IEnumerable<GameFile> source,CancellationToken ct){
    var files=source.Where(f=>!string.IsNullOrEmpty(f.Path)&&!string.IsNullOrEmpty(f.Url)&&!IsExcludedPath(f.Path))
       .DistinctBy(f=>Path.GetFullPath(f.Path),StringComparer.OrdinalIgnoreCase).ToArray();
    int done=0,retries=0;
    long received=0;
    var gate=new object();
    void Update(int completed,int bytes,int retry){
       lock(gate){
          done+=completed;received+=bytes;retries+=retry;
          Report(done,files.Length,received,retries);
       }
    }
    Update(0,0,0);
    await Parallel.ForEachAsync(files,new ParallelOptions{MaxDegreeOfParallelism=parallel,CancellationToken=ct},async(file,token)=>{
       Safe(directory,Path.GetRelativePath(directory,file.Path).Replace('\\','/'));
       if(NeedUpdate(file))await FetchFile(file,Update,token);
       await file.ExecuteUpdateTask(token);
       Update(1,0,0);
    });
 }
 async Task FetchFile(GameFile file,Action<int,int,int> update,CancellationToken ct){
    var target=Safe(directory,Path.GetRelativePath(directory,file.Path).Replace('\\','/'));
    var uri=new Uri(file.Url);Check(uri.Scheme=="https","source");
    Directory.CreateDirectory(Path.GetDirectoryName(target));var temp=target+".bread-tmp";
    var hash=file.Hash;
    if(string.IsNullOrEmpty(hash)&&uri.Host=="maven.fabricmc.net")hash=(await Http.GetStringAsync(uri.AbsoluteUri+".sha1",ct)).Trim();
    for(int attempt=0;;attempt++){
       try{
         using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
         var timeout=TimeSpan.FromSeconds(45);
         deadline.CancelAfter(timeout);
         using var response=await Http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,deadline.Token);
         response.EnsureSuccessStatusCode();
         await using(var input=await response.Content.ReadAsStreamAsync(deadline.Token))
         await using(var output=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None,16384,true)){
            var buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(65536);
            try{
               while(true){
                  deadline.CancelAfter(timeout);
                  int n=await input.ReadAsync(buffer.AsMemory(),deadline.Token);
                  if(n==0)break;
                  Check(file.Size<=0||output.Length+n<=file.Size,"size");
                  await output.WriteAsync(buffer.AsMemory(0,n),ct);
                  update(0,n,0);
               }
               if(output.Length==0)throw new EndOfStreamException();
            }finally{System.Buffers.ArrayPool<byte>.Shared.Return(buffer);}
         }
         Check(file.Size<=0||new FileInfo(temp).Length==file.Size,"size");
         if(!string.IsNullOrEmpty(hash)){
            using var f=File.OpenRead(temp);
            Check(Convert.ToHexString(await SHA1.HashDataAsync(f,ct)).Equals(hash,StringComparison.OrdinalIgnoreCase),"hash");
         }
         File.Move(temp,target,true);return;
       }catch(Exception e)when(attempt<3&&!ct.IsCancellationRequested&&e is HttpRequestException or IOException or OperationCanceledException){
          update(0,0,1);
          await Task.Delay(500*(1<<attempt),ct);
       }
       catch(OperationCanceledException)when(!ct.IsCancellationRequested){throw new InvalidDataException("timeout");}
       finally{File.Delete(temp);}
    }
 }
}
