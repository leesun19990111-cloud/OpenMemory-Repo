using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMemory {
 public static class FileIcons {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct ShellInfo {
   public IntPtr Icon;public int Index;public uint Attributes;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string DisplayName;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string TypeName;
  }
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path,uint attributes,out ShellInfo info,uint size,uint flags);
  [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
  [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved,uint mode);
  [DllImport("ole32.dll")] static extern void CoUninitialize();
  static readonly SemaphoreSlim Slots=new SemaphoreSlim(2);
  public static string Key(Entry entry) {
   var kind=Data.KindOf(entry);
   if(kind=="Folder" || kind=="ShellFolder")return "folder";
   if(kind=="File")return "extension:"+Path.GetExtension(entry.Path).ToLowerInvariant();
   var exe=String.IsNullOrEmpty(entry.Executable)?entry.Path:entry.Executable;
   return Data.IsExecutable(exe) && !exe.StartsWith(@"\\")?"executable:"+exe.ToUpperInvariant():"application";
  }
  static Bitmap Canvas(Icon icon) {var bmp=new Bitmap(36,36);using(var g=Graphics.FromImage(bmp))g.DrawIcon(icon,new Rectangle(6,6,24,24));return bmp;}
  public static Bitmap Placeholder() {return Canvas(SystemIcons.Application);}
  public static async Task<Bitmap> Read(Entry entry) {
   await Slots.WaitAsync();
   try {return await Task.Run(()=> {
    var key=Key(entry);string path;uint attributes=0x80,flags=0x100|0x1|0x10;
    if(key=="folder"){path="folder";attributes=0x10;}
    else if(key.StartsWith("extension:"))path=Path.GetExtension(entry.Path);
    else if(key.StartsWith("executable:")){path=String.IsNullOrEmpty(entry.Executable)?entry.Path:entry.Executable;flags=0x100|0x1;}
    else path=".exe";
    ShellInfo info;int com=CoInitializeEx(IntPtr.Zero,0);
    try {
     if(SHGetFileInfo(path,attributes,out info,(uint)Marshal.SizeOf(typeof(ShellInfo)),flags)==IntPtr.Zero || info.Icon==IntPtr.Zero)return Placeholder();
     try {using(var icon=Icon.FromHandle(info.Icon))return Canvas(icon);}finally{DestroyIcon(info.Icon);}
    }catch{return Placeholder();}finally{if(com>=0)CoUninitialize();}
   });} finally {Slots.Release();}
  }
 }
}
