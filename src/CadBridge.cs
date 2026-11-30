using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp=Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Exception=System.Exception;

[assembly: ExtensionApplication(typeof(OpenMemory.CadBridge))]
namespace OpenMemory {
 public class CadBridge : IExtensionApplication {
  DateTime next=DateTime.MinValue;
  readonly Dictionary<Document,CadViewState> last=new Dictionary<Document,CadViewState>();
  readonly int pid=Process.GetCurrentProcess().Id;
  readonly long started=Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks;
  string StatePath {get{return Path.Combine(Data.CadBridgeRoot,"state-"+pid+".xml");}}
  public void Initialize() {AcApp.Idle+=Idle;AcApp.DocumentManager.DocumentToBeDeactivated+=Leaving;}
  public void Terminate() {AcApp.Idle-=Idle;AcApp.DocumentManager.DocumentToBeDeactivated-=Leaving;try{File.Delete(StatePath);}catch{}}
  void Leaving(object sender,DocumentCollectionEventArgs e) {try{if(e.Document.Editor.IsQuiescent)last[e.Document]=CadViews.Capture(e.Document);}catch{}}
  void Idle(object sender,EventArgs args) {
   if(DateTime.UtcNow<next)return;next=DateTime.UtcNow.AddSeconds(2);
   try {
    var active=AcApp.DocumentManager.MdiActiveDocument;
    if(active!=null && !active.Editor.IsQuiescent)return;
    Directory.CreateDirectory(Data.CadBridgeRoot);
    foreach(var path in Directory.GetFiles(Data.CadBridgeRoot,"open-"+pid+"-*.xml").Where(p=>!p.EndsWith(".result.xml"))) {
     var result=new OpenResult();
     try {
      var request=Data.Read<OpenRequest>(path);DateTimeOffset expiry;
      if(request.Pid!=pid || request.Started!=started || !DateTimeOffset.TryParse(request.Expires,out expiry) || expiry<DateTimeOffset.UtcNow)throw new InvalidOperationException("만료된 요청");
      if(Data.Normalize(request.Path).Length==0 || !Data.IsCad(request.Path) || !File.Exists(request.Path))throw new InvalidDataException("지원하지 않는 도면 경로");
      if(request.CadView!=null && !Data.ValidCadView(request.CadView))throw new InvalidDataException("잘못된 화면 기록");
      File.Delete(path);
      var doc=AcApp.DocumentManager.Cast<Document>().FirstOrDefault(d=>String.Equals(d.Name,request.Path,StringComparison.OrdinalIgnoreCase));
      if(doc==null)doc=AcApp.DocumentManager.Open(request.Path,false);
      AcApp.DocumentManager.MdiActiveDocument=doc;
      if(request.CadView!=null)result.Message=CadViews.Restore(doc,request.CadView);
      result.Success=true;
     }catch(Exception ex){result.Message=ex.Message;}
     Data.Write(path.Substring(0,path.Length-4)+".result.xml",result);if(File.Exists(path))File.Delete(path);
    }
    active=AcApp.DocumentManager.MdiActiveDocument;
    if(active!=null)try{last[active]=CadViews.Capture(active);}catch{}
    var docs=AcApp.DocumentManager.Cast<Document>().ToArray();
    foreach(var old in last.Keys.Where(d=>!docs.Contains(d)).ToArray())last.Remove(old);
    var s=new BridgeState {Host="AutoCAD",ViewProtocol=1,Pid=pid,Started=started,Executable=Process.GetCurrentProcess().MainModule.FileName,Version="2024",Updated=DateTimeOffset.UtcNow.ToString("o")};
    foreach(var doc in docs) {
     if(Data.Normalize(doc.Name).Length==0)continue;
     CadViewState view;last.TryGetValue(doc,out view);
     s.Files.Add(new Entry {Path=doc.Name,App="AutoCAD 2024",Executable=s.Executable,Source="AutoCAD 뷰 연결",ActiveDocument=doc==active,CadView=view,
      Note=view==null?"도면 복원 · 화면 기록 없음 (도면 탭을 선택한 뒤 다시 저장)":"도면 · "+view.Layout+" · 마지막 화면 확대/방향 (전체 분할 배열 제외)"});
    }
    Data.Write(StatePath,s);
   }catch{} // Never interrupt a drafting command or save a drawing from the bridge.
  }
 }
 public static class CadViews {
  static ViewPoint Point(Point3d p){return new ViewPoint(p.X,p.Y,p.Z);}
  static ViewPoint Vector(Vector3d p){return new ViewPoint(p.X,p.Y,p.Z);}
  public static CadViewState Capture(Document doc) {
   if(AcApp.DocumentManager.MdiActiveDocument!=doc)throw new InvalidOperationException("현재 활성 도면만 화면 조회 가능");
   using(var v=doc.Editor.GetCurrentView()) {
    var s=new CadViewState {Layout=LayoutManager.Current.CurrentLayout,ModelSpace=doc.Database.TileMode,ViewportNumber=Convert.ToInt32(AcApp.GetSystemVariable("CVPORT")),Captured=DateTimeOffset.UtcNow.ToString("o"),Width=v.Width,Height=v.Height,Center=new ViewPoint(v.CenterPoint.X,v.CenterPoint.Y,0),Target=Point(v.Target),Direction=Vector(v.ViewDirection),Twist=v.ViewTwist,Lens=v.LensLength,Perspective=v.PerspectiveEnabled};
    if(!s.ModelSpace && s.ViewportNumber>1) {
     using(var tr=doc.Database.TransactionManager.StartOpenCloseTransaction()) {
      var viewport=tr.GetObject(doc.Editor.CurrentViewportObjectId,OpenMode.ForRead) as Viewport;
      if(viewport!=null)s.ViewportHandle=viewport.Handle.ToString();
     }
    }
    return s;
   }
  }
  public static string Restore(Document doc,CadViewState s) {
   if(!Data.ValidCadView(s))throw new InvalidDataException("잘못된 화면 기록");
   using(doc.LockDocument()) {
    // Select only an existing layout. Do not add layouts, named views, or viewport entities.
    using(var tr=doc.Database.TransactionManager.StartOpenCloseTransaction()) {
     var layouts=(DBDictionary)tr.GetObject(doc.Database.LayoutDictionaryId,OpenMode.ForRead);
     if(!layouts.Contains(s.Layout))throw new InvalidOperationException("저장된 배치가 삭제되었습니다: "+s.Layout);
    }
    LayoutManager.Current.CurrentLayout=s.Layout;
    if(!s.ModelSpace) {
     doc.Editor.SwitchToPaperSpace();
     if(s.ViewportNumber>1) {
      long handle;
      if(!Int64.TryParse(s.ViewportHandle,System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out handle))throw new InvalidDataException("배치 뷰포트 식별자 없음");
      int number;
      using(var tr=doc.Database.TransactionManager.StartOpenCloseTransaction()) {
       var id=doc.Database.GetObjectId(false,new Handle(handle),0);
       var viewport=tr.GetObject(id,OpenMode.ForRead) as Viewport;
       if(viewport==null || viewport.IsErased)throw new InvalidOperationException("배치 뷰포트를 찾을 수 없습니다.");
       var block=(BlockTableRecord)tr.GetObject(viewport.OwnerId,OpenMode.ForRead);
       var layout=(Layout)tr.GetObject(block.LayoutId,OpenMode.ForRead);
       if(!String.Equals(layout.LayoutName,s.Layout,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("뷰포트가 다른 배치로 이동했습니다.");
       if(viewport.Locked)throw new InvalidOperationException("잠긴 배치 뷰포트: 축척 보존을 위해 확대 복원을 생략했습니다.");
       number=viewport.Number;
      }
      doc.Editor.SwitchToModelSpace();AcApp.SetSystemVariable("CVPORT",number);
     }
    }
    using(var v=doc.Editor.GetCurrentView()) {
     v.Target=new Point3d(s.Target.X,s.Target.Y,s.Target.Z);v.ViewDirection=new Vector3d(s.Direction.X,s.Direction.Y,s.Direction.Z);
     v.ViewTwist=s.Twist;v.PerspectiveEnabled=s.Perspective;v.LensLength=s.Lens;v.Width=s.Width;v.Height=s.Height;v.CenterPoint=new Point2d(s.Center.X,s.Center.Y);
     doc.Editor.SetCurrentView(v);
    }
    using(var actual=doc.Editor.GetCurrentView()) {
     if(Math.Abs(actual.Height-s.Height)>Math.Max(1e-6,s.Height*0.01) || actual.CenterPoint.GetDistanceTo(new Point2d(s.Center.X,s.Center.Y))>Math.Max(1e-6,s.Height*0.01))throw new InvalidOperationException("화면 위치·확대 적용을 확인하지 못했습니다.");
    }
   }
   return "배치·현재 뷰 확대/방향 복원 확인 (전체 분할 배열 제외)";
  }
 }
}
