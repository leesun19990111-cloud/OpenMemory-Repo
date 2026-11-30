using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMemory {
 public static class RestoreQueueTests {
  sealed class ProgressSink:IProgress<RestoreProgress> {public readonly ConcurrentBag<RestoreProgress> Items=new ConcurrentBag<RestoreProgress>();public void Report(RestoreProgress p){Items.Add(p);}}
  static Entry FileFor(string app,string name,bool active=false){return new Entry {Path=@"C:\fixture\"+name+".txt",Executable=@"C:\fixture\"+app+".exe",ActiveDocument=active};}
  public static async Task Run(Action<bool,string> check) {
   var items=new[]{FileFor("a","a-active",true),FileFor("a","a-first"),FileFor("b","b-first"),FileFor("b","b-second"),FileFor("c","c-first"),FileFor("d","d-first")};
   var gate=new TaskCompletionSource<bool>();var sync=new object();var active=new HashSet<string>();var order=new List<string>();int peak=0;bool overlap=false;
   var report=new ProgressSink();
   var count=await RestoreQueue.Run(items,new HashSet<string>(),3,0,async(e,token)=>{
    var key=RestoreQueue.AppKey(e);
    lock(sync){if(!active.Add(key))overlap=true;peak=Math.Max(peak,active.Count);order.Add(Path.GetFileNameWithoutExtension(e.Path));if(active.Count==3)gate.TrySetResult(true);}
    try {if(await Task.WhenAny(gate.Task,Task.Delay(3000,token))!=gate.Task)throw new TimeoutException("Concurrent dispatch did not occur");await Task.Delay(60,token);if(e.Path.EndsWith("b-first.txt"))throw new IOException("fixture failure");return "opened";}
    finally{lock(sync)active.Remove(key);}
   },report,CancellationToken.None);
   check(gate.Task.IsCompleted && peak==3,"Different applications overlap while honoring the three-app limit");
   check(!overlap && order.IndexOf("a-first")<order.IndexOf("a-active"),"Same application stays sequential and restores its active document last");
   check(count==items.Length && report.Items.Count==items.Length && report.Items.Count(p=>p.Message.StartsWith("실패:"))==1 && order.Contains("b-second"),"A failed file does not prevent remaining files or other applications from opening");
   var openFile=FileFor("a","skip");var viewFile=new Entry {Path=@"C:\fixture\view.rvt",RevitViews=new List<RevitViewState>{new RevitViewState {UniqueId="view"}}};int invoked=0;
   await RestoreQueue.Run(new[]{openFile,viewFile},new HashSet<string>{Data.Key(openFile),Data.Key(viewFile)},1,60000,(e,t)=>{invoked++;return Task.FromResult("view restored");},null,CancellationToken.None);
   check(invoked==1,"Already open files skip launch and delay while Revit views are still restored");
   using(var cancel=new CancellationTokenSource()) {
    var started=new TaskCompletionSource<bool>();int launches=0;
    var work=RestoreQueue.Run(new[]{FileFor("a","one"),FileFor("b","two"),FileFor("c","three")},new HashSet<string>(),1,0,async(e,t)=>{Interlocked.Increment(ref launches);started.TrySetResult(true);await Task.Delay(Timeout.Infinite,t);return "never";},null,cancel.Token);
    await started.Task;cancel.Cancel();bool canceled=false;try{await work;}catch(OperationCanceledException){canceled=true;}
    check(canceled && launches==1,"Cancellation stops queued applications and waits for active helpers to finish");
   }
   check(RestoreQueue.AppKey(new Entry {Path=@"C:\a.rvt"})==RestoreQueue.AppKey(new Entry {Kind="Application",Path=@"C:\Revit 2026\Revit.exe"}),"Manual and captured Revit entries share one application queue");
   check(Engine.RestoreScanKinds(new[]{new Entry {Kind="Folder",Path=@"C:\folder"}},p=>true).OrderBy(k=>k).SequenceEqual(new[]{"Desktop","Folders"}),"Folder restoration does not query unrelated Office or Adobe applications");
   check(Engine.RestoreScanKinds(new[]{new Entry {Path=@"C:\a.docx"}},p=>false).SequenceEqual(new[]{"Desktop"}),"Closed applications do not incur document-query timeouts before restore");
   check(Engine.RestoreScanKinds(new[]{new Entry {Path=@"C:\a.xlsx"}},p=>p=="Excel").Contains("Excel"),"Already running target application is still checked for duplicate documents");
   check(FileIcons.Key(new Entry {Path=@"\\offline\share\a.xlsx"})=="extension:.xlsx" && FileIcons.Key(new Entry {Kind="Folder",Path=@"\\offline\share"})=="folder","File icons use associations without opening network documents");
  }
 }
}
