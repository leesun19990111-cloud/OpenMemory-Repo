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
