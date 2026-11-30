using System;
using System.IO;
using Microsoft.Win32;

namespace OpenMemory {
 public static class Startup {
  internal static int DelayMilliseconds=15000;
  public const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
  internal static string RunRegistryPath=RunKey;
  const string ValueName="OpenMemory";

  public static string Command(string executable,bool autoRestore) {
   if(!Data.IsExecutable(executable))throw new ArgumentException("실행 파일 경로 확인 필요");
   return Desktop.Quote(executable)+(autoRestore?" --startup":" --tray");
  }
  public static bool AutoRestoreEnabled(string executable) {
   using(var key=Registry.CurrentUser.OpenSubKey(RunRegistryPath))
    return key!=null && String.Equals(key.GetValue(ValueName) as string,Command(executable,true),StringComparison.OrdinalIgnoreCase);
  }
  public static void SetAutoRestore(string executable,bool enabled) {
   using(var key=Registry.CurrentUser.CreateSubKey(RunRegistryPath))
    key.SetValue(ValueName,Command(executable,enabled),RegistryValueKind.String);
  }
  public static int ResetSessions(string root) {
   // Reset only our session XML files; original documents and startup preferences are untouched.
   if(!Directory.Exists(root))return 0;
   var paths=Data.SessionFiles(root);if(paths.Length==0)return 0;
   var archive=Path.Combine(Path.GetDirectoryName(root),"reset-backups",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
   Directory.CreateDirectory(archive);
   foreach(var path in paths)File.Move(path,Path.Combine(archive,Path.GetFileName(path)));
   return paths.Length;
  }
 }
}
