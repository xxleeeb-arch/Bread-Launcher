global using System.Diagnostics;
global using System.Text.Json;
global using System.Security.Cryptography;
global using System.Text.RegularExpressions;
global using static Assertions;
using System.Net;
using System.Net.Http.Headers;

static class Assertions {
 public static void Check(bool success,string error="test"){if(!success)throw new InvalidDataException(error);}
}
sealed class Fixture(Func<HttpRequestMessage,int,HttpResponseMessage> respond):HttpMessageHandler {
 public int Requests;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
    ct.ThrowIfCancellationRequested();return Task.FromResult(respond(req,++Requests));
 }
}
static class Test {
 static readonly byte[] Data=Enumerable.Range(0,128).Select(i=>(byte)i).ToArray();
 static readonly string Hash=Convert.ToHexString(SHA256.HashData(Data));
 static readonly string Dir=Path.Combine(Path.GetTempPath(),"Bread-"+Guid.NewGuid().ToString("N"));
 const string Url="https://files.invalid/test";
 static HttpResponseMessage Reply(int offset=0,int? end=null,string tag="\"v1\"",bool partial=false,bool ranges=true){
   int next=end??Data.Length;
   var msg=new HttpResponseMessage(partial?HttpStatusCode.PartialContent:HttpStatusCode.OK);
   msg.Content=new ByteArrayContent(Data[offset..next]);
   if(ranges)msg.Headers.AcceptRanges.Add("bytes");
   if(tag!=null)msg.Headers.ETag=EntityTagHeaderValue.Parse(tag);
   if(partial)msg.Content.Headers.ContentRange=new ContentRangeHeaderValue(offset,next-1,Data.Length);
   return msg;
 }
 static async Task TestResume(string scenario,bool ranges=true,string etag="\"v1\""){
    var file=Path.Combine(Dir,scenario);
    using var cancel=new CancellationTokenSource();
    var fixture=new Fixture((req,step)=>{
       if(step==1){
          Check(req.Headers.Range==null);
          var first=Reply(end:50,tag:etag,ranges:ranges);first.Content.Headers.ContentLength=Data.Length;return first;
       }
       if(step==2&&ranges&&etag=="\"v1\""){
          Check(req.Headers.Range.Ranges.Single().From==50&&req.Headers.IfRange.EntityTag.Tag==etag,"unsafe resume");
          return scenario switch{
             "changed"=>Reply(50,tag:"\"v2\"",partial:true),
             "wrong_start"=>Reply(40,partial:true),
             "ignored"=>Reply(),
             "not_satisfiable"=>new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable),
             _=>Reply(50,partial:true)
          };
       }
       Check(req.Headers.Range==null&&step<=3,"unsafe offset");return Reply();
    });
    using var http=new HttpClient(fixture);
    try{
       await Transfers.Fetch(http,Url,file,Hash,128,(n,t,_)=>cancel.Cancel(),cancel.Token);
       throw new Exception("expected cancellation");
    }catch(OperationCanceledException){}
    Check(!File.Exists(file));
    var resumable=ranges&&etag=="\"v1\"";
    Check(File.Exists(file+".partial")==resumable);
    await Transfers.Fetch(http,Url,file,Hash,128,(_,_,_)=>{},default);
    Check(fixture.Requests==(scenario is "changed" or "wrong_start" or "not_satisfiable"?3:2),scenario);
    int prior=fixture.Requests;
    await Transfers.Fetch(http,Url,file,Hash,128,(_,_,_)=>{},default);
    Check(fixture.Requests==prior&&File.ReadAllBytes(file).SequenceEqual(Data));
    Check(!File.Exists(file+".partial")&&!File.Exists(file+".partial.etag"));
    Console.WriteLine("PASS "+scenario);
 }
 static async Task Main(){
   Directory.CreateDirectory(Dir);
   foreach(string s in new[]{"resume","changed","wrong_start","ignored","not_satisfiable"})await TestResume(s);
   await TestResume("missing_ranges",false);
   await TestResume("weak_etag",true,"W/\"weak\"");
   await TestResume("missing_etag",true,null);
   string file=Path.Combine(Dir,"atomic");
   File.WriteAllText(file,"previous");
   using var wrong=new HttpClient(new Fixture((_,_)=>Reply()));
   try{await Transfers.Fetch(wrong,Url,file,new string('0',64),128,(_,_,_)=>{},default);throw new Exception("bad hash accepted");}
   catch(InvalidDataException e)when(e.Message=="hash"){}
   Check(File.ReadAllText(file)=="previous"&&!File.Exists(file+".partial"));
   Console.WriteLine("PASS existing file unchanged after hash rejection");
   using var retry=new HttpClient(new Fixture((_,n)=>n==1?throw new IOException("EOF"):Reply()));
   await Transfers.Fetch(retry,Url,file,Hash,128,(_,_,_)=>{},default);
   Check(File.ReadAllBytes(file).SequenceEqual(Data));
   Console.WriteLine("PASS retry after interrupted connection");
   foreach(var created in Directory.EnumerateFiles(Dir))File.Delete(created);
   Directory.Delete(Dir);
 }
}
