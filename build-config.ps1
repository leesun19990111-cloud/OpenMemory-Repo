$ReleaseVersions = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'release.json') -Raw | ConvertFrom-Json
if ($ReleaseVersions.windows -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid Windows release version' }
$WindowsVersion = $ReleaseVersions.windows
$PayloadRoot = Join-Path $PSScriptRoot ('dist\OpenMemory-v' + $WindowsVersion)
$SetupName = 'OpenMemory-Setup-' + $WindowsVersion + '-x64'

function Invoke-InstallerBuild([switch]$TestBuild) {
 $compiler = Join-Path $PSScriptRoot 'tools\InnoSetup643\ISCC.exe'
 if (!(Test-Path -LiteralPath $compiler)) { throw 'Inno Setup 6.4.3 compiler is missing.' }
 $parameters = @('/Q', ('/DAppVersion=' + $WindowsVersion), ('/DPayload=' + $PayloadRoot))
 if ($TestBuild) { $parameters += '/DTestBuild' }
 & $compiler @parameters (Join-Path $PSScriptRoot 'installer\OpenMemory.iss')
 if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' }
}

function Update-WorkspaceWindowsInstaller([string]$Installer, [string]$Workspace = $PSScriptRoot) {
 $pattern = '^OpenMemory-Setup-(\d+\.\d+\.\d+)-x64\.exe$'
 $source = Get-Item -LiteralPath $Installer -ErrorAction Stop
 if ($source.PSIsContainer -or $source.Name -notmatch $pattern) { throw 'Invalid Windows installer path' }
 $incoming = [version]$Matches[1]
 $directory = Get-Item -LiteralPath $Workspace -ErrorAction Stop
 if (!$directory.PSIsContainer) { throw 'Invalid installer workspace' }
 $Workspace = $directory.FullName
 $copies = @(Get-ChildItem -LiteralPath $Workspace -File -Filter 'OpenMemory-Setup-*-x64.exe' | ForEach-Object {
  if ($_.Name -match $pattern) { [pscustomobject]@{ File = $_; Version = [version]$Matches[1] } }
 })
 $newest = $copies | Sort-Object Version -Descending | Select-Object -First 1
 if ($newest -and $newest.Version -gt $incoming) {
  $keep = $newest.File.FullName
 } else {
  $keep = Join-Path $Workspace $source.Name
  if ($source.FullName -ne $keep) { Copy-Item -LiteralPath $source.FullName -Destination $keep -Force -ErrorAction Stop }
 }
 foreach ($copy in $copies) {
  if ($copy.File.FullName -ne $keep) { Remove-Item -LiteralPath $copy.File.FullName -Force -ErrorAction Stop }
 }
 return $keep
}
