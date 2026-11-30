using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenMemory {
 // Shared by capture, restore grouping and all bridge builds. No file-system probing.
 public sealed class AppDefinition {
  public readonly string Name, Process;
  public readonly string[] Extensions;
  public readonly bool ComCollector, Adobe;
  public AppDefinition(string name,string process,string extensions,bool com=false,bool adobe=false) {
   Name=name;Process=process;Extensions=extensions.Split(' ');ComCollector=com;Adobe=adobe;
  }
 }
 public static class AppCatalog {
  static readonly AppDefinition[] Apps={
   new AppDefinition("Revit","Revit",".rvt .rfa .rte"),
   new AppDefinition("AutoCAD","acad",".dwg .dxf .dwt",true),
   new AppDefinition("Excel","Excel",".xlsx .xls .xlsm .xlsb .csv .ods",true),
   new AppDefinition("한글","Hwp",".hwp .hwpx",true),
   new AppDefinition("Word","WINWORD",".doc .docx .docm .rtf",true),
   new AppDefinition("PowerPoint","POWERPNT",".ppt .pptx .pptm .pps .ppsx .ppsm .pot .potx .potm",true),
   new AppDefinition("Photoshop","Photoshop",".psd .psb",true,true),
   new AppDefinition("Illustrator","Illustrator",".ai .eps",true,true),
   new AppDefinition("InDesign","InDesign",".indd .indt .idml",true,true),
   new AppDefinition("After Effects","AfterFX",".aep .aepx",false,true),
   new AppDefinition("Premiere Pro","Adobe Premiere Pro",".prproj",false,true)
  };
  static readonly Dictionary<string,AppDefinition> ByExtension=Apps.SelectMany(a=>a.Extensions.Select(e=>new {Key=e,App=a})).ToDictionary(x=>x.Key,x=>x.App,StringComparer.OrdinalIgnoreCase);
  public static AppDefinition ForPath(string path) {AppDefinition app;return ByExtension.TryGetValue(Path.GetExtension(path??""),out app)?app:null;}
  public static AppDefinition ForExecutable(string path) {var process=Path.GetFileNameWithoutExtension(path??"");return Apps.FirstOrDefault(a=>a.Process.Equals(process,StringComparison.OrdinalIgnoreCase));}
  public static AppDefinition ForName(string name) {return Apps.FirstOrDefault(a=>a.Name.Equals(name,StringComparison.OrdinalIgnoreCase));}
  public static IEnumerable<string> CaptureKinds {get{return new[]{"Desktop","Folders"}.Concat(Apps.Where(a=>a.ComCollector).Select(a=>a.Name)).Concat(new[]{"Adobe"});}}
 }
}
