partial class Bread {
 record Job(string id,string name,string status);
 List<Job> Jobs=[];
 CancellationTokenSource active;
 string running;
 readonly SemaphoreSlim queueGate=new(1,1);
 async Task RecoverJobs(){
    var saved=Read("queue.json",new List<Job>());
    if(saved.Count==0)return;
    Jobs=await Core<List<Job>>("recover",saved);
    Save("queue.json",Jobs);
 }
 async Task SetJob(Job next){
    await queueGate.WaitAsync();
    try{
       var rows=await Core<List<Job>>("queue",new{rows=Jobs,next});
       Save("queue.json",rows);
       Jobs=rows;
       Send(new{queue=Jobs});
    }finally{queueGate.Release();}
 }
 Task SetJob(Build b,string status)=>SetJob(new Job(b.id,b.name,status));
 async Task AddJava(int major){
    Check(major is 8 or 16 or 17 or 21 or 25,"java");
    await SetJob(new Job("java-"+major,"Java "+major,"waiting"));
    _=Pump();
 }
 async Task JobFailure(string id,string name,Exception e){
    await SetJob(new Job(id,name,"error"));
    Send(new{jobError=new{id,reason=e is OperationCanceledException?"timeout":Error(e)}});
 }
 async Task InstallJava(Job job,int major){
    active=new();running=job.id;
    try{
       await SetJob(job with{status="running"});
       Stage("java");await Java(major,true,active.Token);
       active.Token.ThrowIfCancellationRequested();
       await SetJob(job with{status="done"});
    }catch(Exception e){if(!active.IsCancellationRequested)await JobFailure(job.id,job.name,e);throw;}
    finally{active.Dispose();active=null;running=null;}
 }
 async Task Pump(){
   if(busy||IsDisposed)return;
   busy=true;
   try{
      while(!IsDisposed&&Jobs.LastOrDefault(j=>j.status=="waiting") is Job job){
        try{
          if(job.id.StartsWith("java-")&&int.TryParse(job.id[5..],out var major)&&major is 8 or 16 or 17 or 21 or 25){
             await InstallJava(job,major);continue;
          }
          var b=lib.items.FirstOrDefault(b=>b.id==job.id);
          if(b==null){await SetJob(job with{status="cancel"});continue;}
          await Game(b,false,"");
        }catch(OperationCanceledException)when(Jobs.All(j=>j.id!=job.id||j.status=="paused")){}
        catch(Exception e){
          if(Jobs.Any(j=>j.id==job.id&&j.status=="waiting"))await SetJob(job with{status="error"});
          Send(new{message=Error(e)});
        }
      }
   }catch(Exception e){Send(new{message=Error(e)});}
   finally{busy=false;}
 }
 async Task QueueControl(string action,string id){
    var job=Jobs.Single(x=>x.id==id);
    if(action is "cancel" or "paused"){
       if(running==id)active?.Cancel();
       await SetJob(job with{status=action});
    }else if(action=="resume"){
       Check(running!=id,"busy");
       await SetJob(job with{status="waiting"});_=Pump();
    }else throw new InvalidDataException("action");
 }
}
