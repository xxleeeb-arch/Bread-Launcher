using System.Net;
using System.Net.Http.Headers;

// Never use a partial response from a changed representation. The destination
// remains untouched until the digest supplied by the source matches the file.
static class Transfers {
 const int Block=2097152;
 record Resume(string Hash,string Validator,long Length);
 static string Validator(HttpResponseMessage response,bool immutable){
    if(response.Headers.ETag is {IsWeak:false} tag)return tag.ToString();
    // Some immutable Mojang objects carry an unquoted, non-standard ETag.
    // Only use a Last-Modified validator with the digest in the object's URL,
    // a known byte count and dates meeting the strong validator age rule.
    var modified=response.Content.Headers.LastModified;
    if(immutable&&modified!=null&&response.Headers.Date is DateTimeOffset sent&&
       sent-modified.Value>=TimeSpan.FromSeconds(60))return modified.Value.ToString("R");
    return "";
 }
 internal static async Task Fetch(HttpClient client,string url,string path,string hash,long length,
    Action<long,long,long> progress,CancellationToken ct,bool resumable=true){
    var uri=new Uri(url);
    Check(uri.Scheme=="https"&&uri.UserInfo==""&&Regex.IsMatch(hash,@"\A[0-9a-fA-F]+\z")&&hash.Length is 40 or 64 or 128,"hash");
    bool immutable=uri.Host=="piston-data.mojang.com"&&uri.AbsolutePath.StartsWith("/v1/objects/"+hash+"/",StringComparison.OrdinalIgnoreCase)&&length>0;
    async Task<bool> Verify(string file){
       using var f=File.OpenRead(file);if(length>0&&f.Length!=length)return false;
       var bytes=hash.Length switch{40=>await SHA1.HashDataAsync(f,ct),64=>await SHA256.HashDataAsync(f,ct),_=>await SHA512.HashDataAsync(f,ct)};
       return Convert.ToHexString(bytes).Equals(hash,StringComparison.OrdinalIgnoreCase);
    }
    if(File.Exists(path)&&await Verify(path))return;
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    var part=path+".partial";var marker=part+".etag";
    Resume saved=null;
    if(resumable&&File.Exists(part)&&File.Exists(marker)){
       try{saved=JsonSerializer.Deserialize<Resume>(File.ReadAllText(marker));}
       catch(JsonException){}
       if(saved==null||saved.Hash!=hash||saved.Length<=0||(length>0&&saved.Length!=length)||
          !RangeConditionHeaderValue.TryParse(saved.Validator,out var v)||v.EntityTag?.IsWeak==true||
          v.Date!=null&&!immutable||new FileInfo(part).Length>saved.Length)saved=null;
    }
    bool useRanges=immutable&&length>Block;
    int failures=0;
    long received=0;var timer=Stopwatch.StartNew();
    try{
       while(true){
          ct.ThrowIfCancellationRequested();
          long offset=saved==null?0:new FileInfo(part).Length;
          if(saved!=null&&offset==saved.Length)break;
          try{
             using var req=new HttpRequestMessage(HttpMethod.Get,uri);
             if(offset>0||useRanges){
                req.Headers.Range=new RangeHeaderValue(offset,useRanges?Math.Min(length-1,offset+Block-1):null);
                if(offset>0)req.Headers.IfRange=RangeConditionHeaderValue.Parse(saved.Validator);
             }
             using var res=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
             if(res.StatusCode==HttpStatusCode.RequestedRangeNotSatisfiable&&req.Headers.Range!=null){
                useRanges=false;saved=null;continue;
             }
             res.EnsureSuccessStatusCode();
             var validator=resumable?Validator(res,immutable):"";
             var range=res.Content.Headers.ContentRange;
             var total=range?.Length??res.Content.Headers.ContentLength??length;
             if(res.StatusCode==HttpStatusCode.PartialContent){
                if(req.Headers.Range==null)throw new InvalidDataException("hash");
                if(range?.Unit!="bytes"||range.From!=offset||range.To==null||range.Length==null||
                   range.To>=total||range.To<offset||string.IsNullOrEmpty(validator)||
                   (offset>0&&(saved.Validator!=validator||saved.Length!=total))||
                   (length>0&&length!=total)){
                   useRanges=false;saved=null;continue;
                }
             }else{
                Check(res.StatusCode==HttpStatusCode.OK,"source");
                offset=0;useRanges=false;saved=null;
             }
             Check(length<=0||total==length,"size");
             var drive=new DriveInfo(Path.GetPathRoot(path));
             Check(total-offset<drive.AvailableFreeSpace,"space");
             if(offset==0)File.Delete(marker);
             await using(var dst=new FileStream(part,offset==0?FileMode.Create:FileMode.Append,FileAccess.Write,FileShare.None,131072,true)){
                Check(dst.Length==offset,"size");
                if(validator!=""&&total>0&&(range!=null||res.Headers.AcceptRanges.Contains("bytes"))){
                   saved=new Resume(hash,validator,total);
                   File.WriteAllBytes(marker,JsonSerializer.SerializeToUtf8Bytes(saved));
                }
                using var src=await res.Content.ReadAsStreamAsync(ct);
                var buf=new byte[131072];
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
                while(true){
                   deadline.CancelAfter(TimeSpan.FromSeconds(45));
                   var count=await src.ReadAsync(buf,deadline.Token);if(count==0)break;
                   Check(total<=0||dst.Length+count<=total,"size");
                   await dst.WriteAsync(buf.AsMemory(0,count),ct);received+=count;
                   progress(dst.Length,total,Math.Max(1,dst.Length)*Math.Max(1,timer.ElapsedMilliseconds)/Math.Max(1,received));
                }
                var expected=range?.To+1??total;
                if(expected>0&&dst.Length!=expected)throw new EndOfStreamException();
                if(dst.Length==0)throw new EndOfStreamException();
                if(total==0||dst.Length==total)break;
             }
             failures=0;
          }catch(Exception e)when(!ct.IsCancellationRequested&&failures<3&&Transient(e)){
             await Task.Delay(TimeSpan.FromMilliseconds(550*(1<<failures++)),ct);
          }
       }
       saved=null;
       Check(await Verify(part),"hash");
       File.Move(part,path,true);
    }finally{
       if(saved==null){File.Delete(part);File.Delete(marker);}
    }
 }
 static bool Transient(Exception e)=>e switch{
    HttpRequestException h=>h.StatusCode is null or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests||(int)h.StatusCode>=500,
    IOException=>true,OperationCanceledException=>true,_=>false
 };
}
