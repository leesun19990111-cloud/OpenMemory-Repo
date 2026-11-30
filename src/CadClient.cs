using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMemory {
 public static class CadClient {
  public static string Install() {
   var source=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"CadBridge","OpenMemory.Cad.bundle");
   var dest=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Autodesk","ApplicationPlugins","OpenMemory.Cad.bundle");
   foreach(var file in new[]{"PackageContents.xml","Contents\\OpenMemory.Cad.dll"}) {
    var target=Path.Combine(dest,file);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(Path.Combine(source,file),target,true);
   }
   return "AutoCAD 2024 뷰 연결 설치 완료. AutoCAD를 다음에 다시 시작하고 추가 기능 로드를 허용하세요.";
  }
  public static async Task<string> Restore(Entry e,CancellationToken token) {
   if(!Data.ValidCadView(e.CadView))return "AutoCAD 화면 기록이 잘못되어 복원을 생략했습니다.";
   if(!Data.IsExecutable(e.Executable) || !Path.GetFileName(e.Executable).Equals("acad.exe",StringComparison.OrdinalIgnoreCase) || !File.Exists(e.Executable))return "AutoCAD 실행 경로를 확인하세요.";
   Func<BridgeState> find=()=>Data.Bridges(true).Where(s=>s.ViewProtocol>=1 && s.Executable.Equals(e.Executable,StringComparison.OrdinalIgnoreCase) && Adobe.Fresh(s.Updated)).OrderByDescending(s=>s.Files.Any(f=>f.Path.Equals(e.Path,StringComparison.OrdinalIgnoreCase))).FirstOrDefault();
   var host=find();
   if(host==null) {
    if(!Desktop.Running(e.Executable))using(var p=Process.Start(new ProcessStartInfo(e.Executable){UseShellExecute=true})){}
    for(int i=0;i<90 && host==null;i++){await Task.Delay(1000,token);host=find();}
    if(host==null)return "AutoCAD 뷰 연결 대기 초과: 2024 연결 설치·추가 기능 허용·대화상자를 확인하세요. 뷰 복원 미완료";
   }
   var request=Path.Combine(Data.CadBridgeRoot,"open-"+host.Pid+"-"+Guid.NewGuid().ToString("N")+".xml");
   var response=request.Substring(0,request.Length-4)+".result.xml";
   Data.Write(request,new OpenRequest {Pid=host.Pid,Started=host.Started,Path=e.Path,CadView=e.CadView,Expires=DateTimeOffset.UtcNow.AddMinutes(3).ToString("o")});
   try {
    for(int i=0;i<180;i++) {
     token.ThrowIfCancellationRequested();
     if(File.Exists(response)){var r=Data.Read<OpenResult>(response);return (r.Success?"AutoCAD 열림 확인 · ":"AutoCAD 일부 복원 실패: ")+r.Message;}
     await Task.Delay(1000,token);
    }
    return "AutoCAD 응답 대기 초과 (이미 처리 중일 수 있음)";
   } finally {try{if(File.Exists(request))File.Delete(request);if(File.Exists(response))File.Delete(response);}catch{}}
  }
 }
}
