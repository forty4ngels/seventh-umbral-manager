# Builds a release zip for GitHub: dist\ZodiarkManager-<version>.zip
# The release exe is built WITHOUT the game icon so no Square Enix file is distributed;
# the panel picks the icon up from the user's own game client at run time.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }

$stage = 'dist\ZodiarkManager'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null

& $csc /nologo /target:winexe /optimize+ "/out:$stage\ZodiarkManager.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll `
    'src\*.cs'
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

Copy-Item README.md, CHANGELOG.md, LICENSE $stage
# The README shows this picture
New-Item -ItemType Directory -Force "$stage\docs" | Out-Null
Copy-Item docs\banner.png "$stage\docs"
$version = (Get-Item "$stage\ZodiarkManager.exe").VersionInfo.ProductVersion
$zip = "dist\ZodiarkManager-$version.zip"
Compress-Archive -Path "$stage\*" -DestinationPath $zip -Force
Write-Host "Release: $zip"
Get-ChildItem $stage | Format-Table Name, Length
