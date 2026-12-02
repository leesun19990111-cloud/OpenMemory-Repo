using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace OpenMemory {
 public class RevitBridge : IExternalApplication {
  Timer timer; ExternalEvent signal; Handler handler;
  public Result OnStartup(UIControlledApplication app) {
   handler = new Handler(); signal = ExternalEvent.Create(handler);
   timer = new Timer(_=> { try { signal.Raise(); } catch {} },null,1000,500);
   return Result.Succeeded;
  }
  public Result OnShutdown(UIControlledApplication app) {
   if(timer != null) timer.Dispose(); if(signal != null) signal.Dispose();
   try { File.Delete(handler.StatePath); } catch {} return Result.Succeeded;
  }
 }
 public class Handler : IExternalEventHandler {
  readonly int pid = Process.GetCurrentProcess().Id;
  readonly long started = Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks;
  UIDocument restoring;
  Queue<RevitViewState> pending;
  RevitViewState current;
  string pendingResponse;
  string pendingOpenNote;
  int total,opened,zoomed;
  List<string> restoreNotes;
  DateTime nextCapture=DateTime.MinValue;
  public string StatePath { get { return Path.Combine(Data.BridgeRoot,"state-" + pid + ".xml"); } }
  public string GetName() { return "OpenMemory document session"; }
  public void Execute(UIApplication app) {
   try {
    Directory.CreateDirectory(Data.BridgeRoot);
    if(pending!=null) {
     // Let Revit finish creating/rendering each tab before applying its zoom.
     if(current!=null) {
      try {if(RevitViews.Apply(restoring,current))zoomed++;}catch(Exception ex){restoreNotes.Add(current.Name+": "+ex.Message);}
      current=null;
     } else if(pending.Count>0) {
      var item=pending.Dequeue();
      try {RevitViews.Activate(restoring,item);opened++;current=item;}catch(Exception ex){restoreNotes.Add(item.Name+": "+ex.Message);}
     } else {
      string views="뷰 "+opened+"/"+total+"개 열림 · 확대 위치 "+zoomed+"개";
      if(restoreNotes.Count>0)views+=" · 일부 복원 제한: "+String.Join("; ",restoreNotes.ToArray());
      Data.Write(pendingResponse,new OpenResult {Success=true,Message=String.IsNullOrEmpty(pendingOpenNote)?views:pendingOpenNote+" · "+views});
      pending=null;restoring=null;nextCapture=DateTime.MinValue;
     }
     return;
    }
    foreach(var path in Directory.GetFiles(Data.BridgeRoot,"open-" + pid + "-*.xml").Where(p=>!p.EndsWith(".result.xml"))) {
     var response = path.Substring(0,path.Length-4) + ".result.xml";
     var result = new OpenResult();
     try {
      var request = Data.Read<OpenRequest>(path); DateTimeOffset expiry;
      if(request.Pid != pid || request.Started != started || !DateTimeOffset.TryParse(request.Expires,out expiry) || expiry < DateTimeOffset.UtcNow) throw new InvalidOperationException("만료된 요청");
      if(Data.Normalize(request.Path).Length == 0 || !Data.IsRevit(request.Path) || !File.Exists(request.Path)) throw new InvalidOperationException("지원하지 않거나 찾을 수 없는 모델 경로");
      File.Delete(path); // Claim once; no replay if a modal dialog postpones processing.
      var already = app.Application.Documents.Cast<Document>().FirstOrDefault(d=>!d.IsLinked && d.PathName.Equals(request.Path,StringComparison.OrdinalIgnoreCase));
      bool continuedWithoutReferences=false;
      var ui=already==null?RevitOpen.OpenAndActivate(app,request.Path,OpenNotice.PathFor(path),out continuedWithoutReferences)
                           :app.OpenAndActivateDocument(already.PathName);
      if(continuedWithoutReferences)result.Message="해결되지 않은 참조를 무시하고 프로젝트를 열었습니다.";
      if(request.RevitViews!=null && request.RevitViews.Count>0) {
       restoring=ui;pending=new Queue<RevitViewState>(request.RevitViews.Where(v=>v!=null).OrderBy(v=>v.Active?0:1).Take(128).OrderBy(v=>v.Active?1:0));
       pendingResponse=response;pendingOpenNote=result.Message;total=request.RevitViews.Count;opened=0;zoomed=0;restoreNotes=new List<string>();
       if(total>128)restoreNotes.Add("128개 초과 뷰는 생략됨");
       current=null;return;
      }
      result.Success = true;
     } catch(Exception ex) { result.Message = ex.Message; }
     Data.Write(response,result); if(File.Exists(path)) File.Delete(path);
    }
    if(DateTime.UtcNow<nextCapture)return;nextCapture=DateTime.UtcNow.AddSeconds(3);
    var s = new BridgeState { ViewProtocol=1, Pid=pid, Started=started, Executable=Process.GetCurrentProcess().MainModule.FileName, Version=app.Application.VersionNumber, Updated=DateTimeOffset.UtcNow.ToString("o") };
    foreach(Document doc in app.Application.Documents) {
     if(doc.IsLinked) continue;
     if(doc.IsModelInCloud) { s.Warnings.Add("Revit 클라우드 모델은 자동 복원 제외: " + doc.Title); continue; }
     if(Data.Normalize(doc.PathName).Length == 0) { s.Warnings.Add("Revit 저장되지 않았거나 지원하지 않는 경로: " + doc.Title); continue; }
     var e=new Entry { Path=doc.PathName, App="Revit " + s.Version, Executable=s.Executable, Source="Revit 연결", ActiveDocument=app.ActiveUIDocument!=null && app.ActiveUIDocument.Document.Equals(doc) };
     try {e.RevitViews=RevitViews.Capture(new UIDocument(doc));}catch(Exception ex){s.Warnings.Add(doc.Title+" 뷰 읽기 실패: "+ex.Message);}
     e.Note="문서 · 열린 뷰 "+e.RevitViews.Count+"개 · 확대 위치/3D 방향"+(doc.IsModified?" · 수정 내용은 Revit에서 저장·동기화 필요":"");
     s.Files.Add(e);
    }
    Data.Write(StatePath,s);
   } catch { /* Do not interrupt the user's modeling session for helper I/O errors. */ }
  }
 }
 internal static class RevitOpen {
  const string UnresolvedReferencesDialog="TaskDialog_Unresolved_References";

  internal static UIDocument OpenAndActivate(UIApplication app,string path,string noticePath,out bool continuedWithoutReferences) {
   bool continued=false;
   EventHandler<DialogBoxShowingEventArgs> chooseContinue=(sender,args)=>{
    var dialog=args as TaskDialogShowingEventArgs;
    if(dialog!=null && String.Equals(dialog.DialogId,UnresolvedReferencesDialog,StringComparison.Ordinal) &&
       dialog.OverrideResult((int)TaskDialogResult.CommandLink2)) {
     continued=true;
     return;
    }
    PublishNotice(noticePath,args);
   };

   // Limit the Revit dialog override to this one OpenMemory model open.
   app.DialogBoxShowing+=chooseContinue;
   try {
    return app.OpenAndActivateDocument(path);
   } finally {
    app.DialogBoxShowing-=chooseContinue;
    try{File.Delete(noticePath);}catch(IOException){}catch(UnauthorizedAccessException){}
    continuedWithoutReferences=continued;
   }
  }
  static void PublishNotice(string path,DialogBoxShowingEventArgs args) {
   try {
    var task=args as TaskDialogShowingEventArgs;
    var box=args as MessageBoxShowingEventArgs;
    var message=(task!=null?task.Message:box!=null?box.Message:"")??"";
    if(message.Length>240)message=message.Substring(0,240)+"…";
    Data.Write(path,new OpenNotice {DialogId=args.DialogId??"",Message=message});
   } catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}
  }
 }
 public static class RevitViews {
  static ViewPoint Point(XYZ p) {return new ViewPoint(p.X,p.Y,p.Z);}
  static XYZ XYZOf(ViewPoint p) {return new XYZ(p.X,p.Y,p.Z);}
  public static List<RevitViewState> Capture(UIDocument ui) {
   var result=new List<RevitViewState>();
   foreach(var window in ui.GetOpenUIViews()) {
    var view=ui.Document.GetElement(window.ViewId) as View;
    if(view==null || view.IsTemplate)continue;
    var active=ui.ActiveView??ui.Document.ActiveView;
    var saved=new RevitViewState {UniqueId=view.UniqueId,Name=view.Name,Type=view.ViewType.ToString(),Active=active!=null && active.Id.Equals(view.Id)};
    try {var corners=window.GetZoomCorners();if(corners.Count==2 && corners[0].DistanceTo(corners[1])>1e-8){saved.Corner1=Point(corners[0]);saved.Corner2=Point(corners[1]);}}catch{}
    var three=view as View3D;
    if(three!=null)try{using(var orientation=three.GetOrientation()){saved.Eye=Point(orientation.EyePosition);saved.Up=Point(orientation.UpDirection);saved.Forward=Point(orientation.ForwardDirection);}}catch{}
    result.Add(saved);
   }
   return result;
  }
  public static void Activate(UIDocument ui,RevitViewState item) {
     // Stable UniqueId only: never select an unrelated view by a reused numeric ID or name.
     if(String.IsNullOrWhiteSpace(item.UniqueId))throw new InvalidDataException("뷰 식별자 없음");
     var view=ui.Document.GetElement(item.UniqueId) as View;
     if(view==null || view.IsTemplate)throw new InvalidOperationException("삭제되었거나 열 수 없는 뷰");
     ui.ActiveView=view;ui.RefreshActiveView();
     var window=ui.GetOpenUIViews().FirstOrDefault(w=>w.ViewId.Equals(view.Id));
     if(window==null)throw new InvalidOperationException("뷰 탭 열림 미확인");
     var three=view as View3D;
     if(three!=null && Data.ValidPoint(item.Eye) && Data.ValidVector(item.Up) && Data.ValidVector(item.Forward)) {
      // Temporary orientation only, no Transaction, SaveOrientation, Save or Synchronize.
      using(var orientation=new ViewOrientation3D(XYZOf(item.Eye),XYZOf(item.Up),XYZOf(item.Forward)))three.SetOrientation(orientation);
      ui.RefreshActiveView();
     }
  }
  public static bool Apply(UIDocument ui,RevitViewState item) {
   if(ui.ActiveView==null || ui.ActiveView.UniqueId!=item.UniqueId)throw new InvalidOperationException("다른 뷰로 전환되어 확대 적용을 생략했습니다.");
   var window=ui.GetOpenUIViews().FirstOrDefault(w=>w.ViewId.Equals(ui.ActiveView.Id));
   if(window==null)throw new InvalidOperationException("뷰 탭이 닫혔습니다.");
   if(Data.ValidPoint(item.Corner1) && Data.ValidPoint(item.Corner2)) {window.ZoomAndCenterRectangle(XYZOf(item.Corner1),XYZOf(item.Corner2));return true;}
   return false;
  }
 }
}
