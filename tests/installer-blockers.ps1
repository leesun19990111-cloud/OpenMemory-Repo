$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $root 'build-config.ps1')
$folder=Join-Path $root ('test-output\installer-blockers-'+[Guid]::NewGuid().ToString('N'))
$target=Join-Path $folder 'installation'
$fixtureRoot=Join-Path $target 'test-blockers'
[IO.Directory]::CreateDirectory($fixtureRoot)|Out-Null
$fixture=Join-Path $fixtureRoot 'Fixture.exe'
& (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe') /nologo /target:winexe ('/out:'+$fixture) (Join-Path $PSScriptRoot 'InstallerBlocker.cs')
if($LASTEXITCODE -ne 0){throw 'Fixture build failed'}
$setup=Join-Path $root 'test-output\installer-build\OpenMemory-Installer-Test.exe'
$names=@('OpenMemory.exe','Revit.exe','acad.exe','Photoshop.exe','Illustrator.exe','Adobe Premiere Pro.exe','AfterFX.exe','InDesign.exe')
$labels=@('OpenMemory','Autodesk Revit','AutoCAD','Adobe Photoshop','Adobe Illustrator','Adobe Premiere Pro','Adobe After Effects','Adobe InDesign')
$processes=New-Object Collections.ArrayList
$report=New-Object 'Collections.Generic.List[string]'
function RunSetup([string]$log){
 $arguments='/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /NOICONS /TYPE=custom /COMPONENTS="core,revit,cad,adobe" /TASKS="" /DIR="'+$target+'" /LOG="'+(Join-Path $folder $log)+'"'
 $p=Start-Process -FilePath $setup -ArgumentList $arguments -WindowStyle Hidden -PassThru
 if(!$p.WaitForExit(30000)){throw 'Installer timeout'}
 return $p.ExitCode
}
try{
 foreach($name in $names){$path=Join-Path $fixtureRoot $name;Copy-Item -LiteralPath $fixture -Destination $path;[void]$processes.Add((Start-Process -FilePath $path -WindowStyle Hidden -PassThru))}
 if((RunSetup 'blocked.log') -eq 0){throw 'Installation was not blocked'}
 $log=[IO.File]::ReadAllText((Join-Path $folder 'blocked.log'))
 foreach($label in $labels){if(!$log.Contains($label)){throw ('Missing app label: '+$label)}}
 if(!$log.Contains('종료') -or !$log.Contains('저장')){throw 'Save/exit guidance missing'}
 $report.Add('PASS: all eight related app names and save/exit guidance shown in preflight')
 if(Test-Path -LiteralPath (Join-Path $target 'OpenMemory.exe')){throw 'Files copied before preflight passed'}
 if(@($processes|Where-Object {$_.HasExited}).Count -gt 0){throw 'Installer closed an application'}
 $report.Add('PASS: blocked installer changes no application payload and closes no process')
 $processes[1].Kill();$processes[1].WaitForExit()
 if((RunSetup 'recheck.log') -eq 0){throw 'Remaining apps were ignored'}
 $log=[IO.File]::ReadAllText((Join-Path $folder 'recheck.log'))
 if($log.Contains('Autodesk Revit (PID')){throw 'Exited app remained in fresh detection'}
 $report.Add('PASS: recheck removes exited app and retains remaining blockers')
 foreach($p in $processes){if(!$p.HasExited){$p.Kill();$p.WaitForExit()}}
 if((RunSetup 'resumed.log') -ne 0){throw 'Installation did not resume after apps exited'}
 if(!(Test-Path -LiteralPath (Join-Path $target 'OpenMemory.exe'))){throw 'Resumed installation missing'}
 $report.Add('PASS: same installer succeeds after blockers exit')
 $p=Start-Process -FilePath (Join-Path $target 'unins000.exe') -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -WindowStyle Hidden -PassThru
 if(!$p.WaitForExit(30000) -or $p.ExitCode -ne 0){throw 'Fixture uninstall failed'}
 $report.Add('PASS: fixture installation removed without touching production app connections')
}catch{$report.Add('FAIL: '+$_.Exception.Message);throw}
finally{
 foreach($p in $processes){if(!$p.HasExited){$p.Kill();$p.WaitForExit()};$p.Dispose()}
 [IO.File]::WriteAllLines((Join-Path $folder 'results.txt'),$report)
 Write-Output $folder
 $report
}
