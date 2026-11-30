using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMemory {
 public sealed class RestoreProgress {
  public Entry Entry;
  public int Completed, Total;
  public string Message;
 }
 public static class RestoreQueue {
  public const int DefaultParallelApps=3;
  public const int MinimumLaunchSpacingMs=250;
  // Group known application families even if an older/manual entry has no executable.
  public static string AppKey(Entry entry) {
   var kind=Data.KindOf(entry);
   if(kind=="Folder" || kind=="ShellFolder")return "explorer";
   var executable=Path.GetFileNameWithoutExtension(entry.Executable.Length>0?entry.Executable:(kind=="Application" || kind=="Browser"?entry.Path:""));
   switch(executable.ToLowerInvariant()) {
    case "revit":return "revit";case "acad":return "autocad";
    case "excel":return "excel";case "winword":return "word";case "powerpnt":return "powerpoint";case "hwp":return "한글";
    case "photoshop":return "photoshop";case "illustrator":return "illustrator";case "indesign":return "indesign";
    case "afterfx":return "after effects";case "adobe premiere pro":return "premiere pro";
   }
   if(kind=="File") {
    var app=Data.AppFor(entry.Path);if(app!="기본 앱")return app.ToLowerInvariant();
    if(entry.Executable.Length==0)return "file:"+Path.GetExtension(entry.Path).ToLowerInvariant();
   }
   return "app:"+(entry.Executable.Length>0?entry.Executable:entry.Path).ToUpperInvariant();
  }
  public static async Task<int> Run(IEnumerable<Entry> entries,HashSet<string> open,int parallelApps,int spacingMs,
   Func<Entry,CancellationToken,Task<string>> restore,IProgress<RestoreProgress> progress,CancellationToken token) {
   var items=entries.ToArray();int completed=0;
   using(var slots=new SemaphoreSlim(Math.Max(1,Math.Min(DefaultParallelApps,parallelApps)))) {
    var jobs=items.GroupBy(AppKey,StringComparer.OrdinalIgnoreCase).Select(group=>Task.Run(async()=> {
     await slots.WaitAsync(token);
     try {
      var watch=Stopwatch.StartNew();long lastStart=-60000;
      foreach(var entry in group.OrderBy(e=>e.ActiveDocument?1:0)) {
       token.ThrowIfCancellationRequested();string message;
       if(open.Contains(Data.Key(entry)) && !Data.HasViews(entry))message="이미 열려 있어 건너뜀";
       else {
        var wait=Math.Max(MinimumLaunchSpacingMs,Math.Min(60000,spacingMs))-(watch.ElapsedMilliseconds-lastStart);
        if(wait>0)await Task.Delay((int)wait,token);
        token.ThrowIfCancellationRequested();lastStart=watch.ElapsedMilliseconds;
        try {message=await restore(entry,token);}
        catch(OperationCanceledException){if(token.IsCancellationRequested)throw;message="앱 응답 대기 취소";}
        catch(Exception ex){message="실패: "+ex.Message;}
       }
       int count=Interlocked.Increment(ref completed);
       if(progress!=null)progress.Report(new RestoreProgress {Entry=entry,Completed=count,Total=items.Length,Message=message});
      }
     } finally {slots.Release();}
    })).ToArray();
    await Task.WhenAll(jobs);
   }
   return completed;
  }
 }
}
