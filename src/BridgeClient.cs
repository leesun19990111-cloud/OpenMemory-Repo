using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMemory {
 public static class BridgeClient {
  public const int ResponseTimeoutMs=180000;
  public const int PollIntervalMs=1000;
  // Only this request's files are removed. A request already claimed by the
  // host may finish after cancellation; never terminate the user's CAD/Revit process.
  public static async Task<OpenResult> Send(string root,BridgeState host,OpenRequest value,CancellationToken token,int timeoutMs=ResponseTimeoutMs,int pollMs=PollIntervalMs,Action<OpenNotice> onNotice=null) {
   token.ThrowIfCancellationRequested();
   var id="open-"+host.Pid+"-"+Guid.NewGuid().ToString("N");
   var request=Path.Combine(root,id+".xml");var response=Path.Combine(root,id+".result.xml");
   var noticePath=OpenNotice.PathFor(request);
   value.Pid=host.Pid;value.Started=host.Started;value.Expires=DateTimeOffset.UtcNow.AddMilliseconds(timeoutMs).ToString("o");
   try {
    Data.Write(request,value);
    var timer=Stopwatch.StartNew();
    long deadline=timeoutMs;
    OpenNotice previous=null;
    bool noticed=false;
    while(timer.ElapsedMilliseconds<deadline) {
     token.ThrowIfCancellationRequested();
     if(File.Exists(response))return Data.Read<OpenResult>(response);
     if(onNotice!=null) {
      if(File.Exists(noticePath)) {
       var notice=ReadNotice(noticePath);
       if(notice!=null && (previous==null || notice.DialogId!=previous.DialogId || notice.Message!=previous.Message)) {
        // Give the user one fresh reply window. Later prompts do not extend the deadline again.
        if(!noticed)deadline=timer.ElapsedMilliseconds+timeoutMs;
        noticed=true;
        previous=notice;
        onNotice(notice);
       }
      } else if(previous!=null) {
       previous=null;
       onNotice(null);
      }
     }
     await Task.Delay((int)Math.Min(pollMs,Math.Max(1,deadline-timer.ElapsedMilliseconds)),token);
    }
    return null;
   } finally {Delete(request);Delete(response);Delete(noticePath);}
  }
  static OpenNotice ReadNotice(string path) {
   try{return Data.Read<OpenNotice>(path);}
   catch(IOException){return null;}
   catch(UnauthorizedAccessException){return null;}
   catch(InvalidOperationException){return null;}
  }
  static void Delete(string path) {try{if(File.Exists(path))File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}
