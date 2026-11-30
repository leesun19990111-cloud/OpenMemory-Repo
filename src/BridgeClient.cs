using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMemory {
 public static class BridgeClient {
  public const int ResponseTimeoutMs=180000;
  public const int PollIntervalMs=1000;
  // Only our request/response files are removed. A request already claimed by the
  // host may finish after cancellation; never terminate the user's CAD/Revit process.
  public static async Task<OpenResult> Send(string root,BridgeState host,OpenRequest value,CancellationToken token,int timeoutMs=ResponseTimeoutMs,int pollMs=PollIntervalMs) {
   token.ThrowIfCancellationRequested();
   var id="open-"+host.Pid+"-"+Guid.NewGuid().ToString("N");
   var request=Path.Combine(root,id+".xml");var response=Path.Combine(root,id+".result.xml");
   value.Pid=host.Pid;value.Started=host.Started;value.Expires=DateTimeOffset.UtcNow.AddMilliseconds(timeoutMs).ToString("o");
   try {
    Data.Write(request,value);
    var timer=Stopwatch.StartNew();
    while(timer.ElapsedMilliseconds<timeoutMs) {
     token.ThrowIfCancellationRequested();
     if(File.Exists(response))return Data.Read<OpenResult>(response);
     await Task.Delay(Math.Min(pollMs,Math.Max(1,timeoutMs-(int)timer.ElapsedMilliseconds)),token);
    }
    return null;
   } finally {Delete(request);Delete(response);}
  }
  static void Delete(string path) {try{if(File.Exists(path))File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}
