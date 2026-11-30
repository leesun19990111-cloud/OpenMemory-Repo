using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using OpenMemory;
using App=Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Exception=System.Exception;
[assembly: ExtensionApplication(typeof(CadViewFixture))]
public class CadViewFixture:IExtensionApplication {
 string folder=Path.Combine(@"C:\Users\User\Desktop\Sunny\자동화 작업\OpenMemory\test-output","cad-native-"+Guid.NewGuid().ToString("N")),file,response;
 Document fixture,previous;CadBridge bridge;CadViewState saved;byte[] before;
 int step;DateTime next=DateTime.MinValue,deadline=DateTime.UtcNow.AddSeconds(120);
 List<string> checks=new List<string>();
 public void Initialize(){Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"started.txt"),"AutoCAD fixture loaded");App.Idle+=Tick;}
 public void Terminate(){App.Idle-=Tick;if(bridge!=null)bridge.Terminate();}
 void Check(bool ok,string text){if(!ok)throw new Exception(text);checks.Add("PASS: "+text);}
 void Tick(object sender,EventArgs args) {
  if(DateTime.UtcNow<next)return;next=DateTime.UtcNow.AddSeconds(2);
  try {
   if(DateTime.UtcNow>deadline)throw new Exception("Fixture timeout");
   if(step==0) {
    previous=App.DocumentManager.MdiActiveDocument;
    typeof(Data).GetField("TestRoot",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,Path.Combine(folder,"state"));
    bridge=new CadBridge();bridge.Initialize();file=Path.Combine(folder,"ViewFixture.dwg");
    using(var db=new Database(true,true)) {
     using(var tr=db.TransactionManager.StartTransaction()) {
      var table=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);var model=(BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
      var line=new Line(new Point3d(-10,-10,0),new Point3d(50,50,0));model.AppendEntity(line);tr.AddNewlyCreatedDBObject(line,true);tr.Commit();
     }
     db.SaveAs(file,DwgVersion.Current);
    }
    before=File.ReadAllBytes(file);fixture=App.DocumentManager.Open(file,false);App.DocumentManager.MdiActiveDocument=fixture;step++;return;
   }
   if(step==1) {
    using(var v=fixture.Editor.GetCurrentView()){v.CenterPoint=new Point2d(25,35);v.Width=120;v.Height=80;v.Target=new Point3d(0,0,0);v.ViewDirection=new Vector3d(1,-1,1);v.ViewTwist=0.3;fixture.Editor.SetCurrentView(v);}step++;return;
   }
   if(step==2) {
    saved=CadViews.Capture(fixture);Check(Data.ValidCadView(saved),"real AutoCAD model view captured");
    Data.Write(Path.Combine(folder,"entry.xml"),new Entry {Path=file,CadView=saved});saved=Data.Read<Entry>(Path.Combine(folder,"entry.xml")).CadView;
    Check(Math.Abs(saved.Twist-0.3)<1e-8,"view twist and serialized camera recorded");
    using(var v=fixture.Editor.GetCurrentView()){v.CenterPoint=new Point2d(-500,-400);v.Height=600;v.ViewTwist=0;fixture.Editor.SetCurrentView(v);}
    var request=Path.Combine(Data.CadBridgeRoot,"open-"+Process.GetCurrentProcess().Id+"-fixture.xml");response=request.Substring(0,request.Length-4)+".result.xml";
    Data.Write(request,new OpenRequest {Pid=Process.GetCurrentProcess().Id,Started=Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks,Path=file,CadView=saved,Expires=DateTimeOffset.UtcNow.AddSeconds(60).ToString("o")});step++;return;
   }
   if(step==3) {
    if(!File.Exists(response))return;var result=Data.Read<OpenResult>(response);Check(result.Success,"production request protocol succeeded: "+result.Message);
    var actual=CadViews.Capture(fixture);
    Check(Math.Abs(actual.Center.X-saved.Center.X)<1e-6 && Math.Abs(actual.Center.Y-saved.Center.Y)<1e-6 && Math.Abs(actual.Height-saved.Height)<1e-6,"zoom and pan restored in real AutoCAD");
    Check(Math.Abs(actual.Twist-saved.Twist)<1e-8 && Math.Abs(actual.Direction.X-saved.Direction.X)<1e-6 && Math.Abs(actual.Direction.Y-saved.Direction.Y)<1e-6 && Math.Abs(actual.Direction.Z-saved.Direction.Z)<1e-6,"3D direction and twist restored");
    Finish(null);
   }
  }catch(Exception ex){Finish(ex);}
 }
 void Finish(Exception error) {
  App.Idle-=Tick;if(bridge!=null)bridge.Terminate();
  try{if(previous!=null)App.DocumentManager.MdiActiveDocument=previous;if(fixture!=null){fixture.CloseAndDiscard();fixture=null;}if(error==null)Check(before.SequenceEqual(File.ReadAllBytes(file)),"source DWG unchanged byte-for-byte after discard");}
  catch(Exception ex){if(error==null)error=ex;}
  if(error!=null)checks.Add("FAIL: "+error.ToString());File.WriteAllLines(Path.Combine(folder,"results.txt"),checks);
 }
}
