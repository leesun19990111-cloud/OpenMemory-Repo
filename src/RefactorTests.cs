using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMemory {
 public static class RefactorTests {
  public static async Task Run(string root,Action<bool,string> check) {
   check(Data.AppFor(@"C:\work.POTM")=="PowerPoint" && Data.AppFor(@"C:\work.rtf")=="Word" && Data.AppFor(@"C:\work.idml")=="InDesign","Shared app catalog preserves Office and Adobe extension variants");
   check(RestoreQueue.AppKey(new Entry {Path=@"C:\work.aep",Executable=null})==RestoreQueue.AppKey(new Entry {Kind="Application",Path=@"C:\Adobe\AfterFX.exe"}),"Document and application use the same restore slot even with missing executable metadata");
   check(Data.AppFor(null)=="기본 앱" && AppCatalog.ForExecutable(null)==null && Data.Label(new Entry {Path=null})=="","Optional imported metadata is null safe");
   var folder=Path.Combine(root,"bridge-protocol");Directory.CreateDirectory(folder);
   var host=new BridgeState {Pid=1234,Started=987654321};
   var sent=BridgeClient.Send(folder,host,new OpenRequest {Path=@"C:\test.rvt"},CancellationToken.None,1000,10);
   var request=Directory.GetFiles(folder,"open-*.xml").Single();var value=Data.Read<OpenRequest>(request);
   check(value.Pid==host.Pid && value.Started==host.Started && DateTimeOffset.Parse(value.Expires)>DateTimeOffset.UtcNow,"Bridge request retains process identity and bounded expiry");
   Data.Write(request.Substring(0,request.Length-4)+".result.xml",new OpenResult {Success=true,Message="views restored"});
   var result=await sent;
   check(result.Success && result.Message=="views restored" && Directory.GetFiles(folder,"open-*.xml").Length==0,"Bridge response returned and request/response cleaned");
   check(await BridgeClient.Send(folder,host,new OpenRequest(),CancellationToken.None,30,5)==null && Directory.GetFiles(folder,"open-*.xml").Length==0,"Bridge timeout cleans pending request without touching host process");
   await CheckReviewNotice(folder,host,check);
   using(var cancel=new CancellationTokenSource()) {
    var pending=BridgeClient.Send(folder,host,new OpenRequest(),cancel.Token,1000,10);cancel.Cancel();bool canceled=false;
    try{await pending;}catch(OperationCanceledException){canceled=true;}
    check(canceled && Directory.GetFiles(folder,"open-*.xml").Length==0,"Bridge cancellation cleans pending request");
    try{await BridgeClient.Send(folder,host,new OpenRequest(),cancel.Token);canceled=false;}catch(OperationCanceledException){}
    check(canceled && Directory.GetFiles(folder,"open-*.xml").Length==0,"Already canceled restore never writes a bridge request");
   }
   var atomic=Path.Combine(root,"sharing-retry.xml");Data.Write(atomic,new OpenResult {Message="before"});
   var held=new FileStream(atomic,FileMode.Open,FileAccess.Read,FileShare.Read);
   var release=Task.Run(async()=>{await Task.Delay(150);held.Dispose();});
   try {Data.Write(atomic,new OpenResult {Message="after"});}finally{held.Dispose();}
   await release;
   check(Data.Read<OpenResult>(atomic).Message=="after","Atomic session replacement tolerates a temporary file-sharing lock");
  }
  static async Task CheckReviewNotice(string folder,BridgeState host,Action<bool,string> check) {
   int count=0;
   var arrived=new TaskCompletionSource<OpenNotice>();
   var cleared=new TaskCompletionSource<bool>();
   var reply=BridgeClient.Send(folder,host,new OpenRequest(),CancellationToken.None,1000,10,notice=>{
    if(notice==null){cleared.TrySetResult(true);return;}
    Interlocked.Increment(ref count);
    arrived.TrySetResult(notice);
   });
   var request=Directory.GetFiles(folder,"open-*.xml").Single();
   var noticePath=OpenNotice.PathFor(request);
   File.WriteAllText(noticePath,"incomplete");
   await Task.Delay(400);
   Data.Write(noticePath,new OpenNotice {DialogId="Fixture_Review",Message="Confirm linked model"});
   check(await Task.WhenAny(arrived.Task,reply)==arrived.Task && arrived.Task.Result.DialogId=="Fixture_Review",
    "Bridge reports a complete review notice while the open request is still pending");
   await Task.Delay(650);
   check(count==1 && !reply.IsCompleted,"Repeated polls yield one notice and a fresh reply window");
   File.Delete(noticePath);
   check(await Task.WhenAny(cleared.Task,reply)==cleared.Task,"Bridge clears review state when the prompt goes away");
   Data.Write(Path.ChangeExtension(request,".result.xml"),new OpenResult {Success=true});
   var result=await reply;
   check(result!=null && result.Success && !File.Exists(noticePath),"Review does not prevent later open confirmation and cleanup");
  }
 }
}
