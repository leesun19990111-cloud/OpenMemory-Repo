param([switch]$PackageOnly)
$ErrorActionPreference='Stop'
$taskRoot=$PSScriptRoot
. (Join-Path $taskRoot 'build-config.ps1')
if(!$PackageOnly){
 & (Join-Path $taskRoot 'build.ps1')
 & (Join-Path $taskRoot 'sign-adobe.ps1')
}
$payload=$PayloadRoot
Copy-Item -LiteralPath (Join-Path $taskRoot '검증결과.md') -Destination $payload -Force
Invoke-InstallerBuild
$release=Join-Path $taskRoot 'release'
$setup=Join-Path $release ($SetupName+'.exe')
$hash=Get-FileHash -LiteralPath $setup -Algorithm SHA256
[IO.File]::WriteAllText((Join-Path $release ($SetupName+'.sha256')),($hash.Hash+'  '+[IO.Path]::GetFileName($setup)+[Environment]::NewLine),(New-Object Text.UTF8Encoding($false)))
Copy-Item -LiteralPath (Join-Path $taskRoot '사용설명서.txt') -Destination (Join-Path $release ('OpenMemory-'+$WindowsVersion+'-사용설명서.txt')) -Force
Copy-Item -LiteralPath (Join-Path $taskRoot '검증결과.md') -Destination (Join-Path $release ('OpenMemory-'+$WindowsVersion+'-검증결과.md')) -Force
Copy-Item -LiteralPath $setup -Destination $taskRoot -Force
Write-Output ('Release: '+$setup)
Write-Output ('Installer: '+(Join-Path $taskRoot ($SetupName+'.exe')))
Write-Output ('SHA256: '+$hash.Hash)
