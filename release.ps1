# Builds a release zip for GitHub: dist\ZodiarkManager-<version>.zip
# The program draws its own icon: a first build without an icon writes it to obj\, the second one has it built in.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }

$stage = 'dist\ZodiarkManager'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null

function Invoke-Build($out, $more) {
    & $csc /nologo /target:winexe /optimize+ "/out:$out" @more `
        /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll `
        'src\*.cs'
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
}
New-Item -ItemType Directory -Force obj | Out-Null
Invoke-Build 'obj\draw.exe' @()
$draw = Start-Process 'obj\draw.exe' '--makeart obj' -Wait -PassThru
if ($draw.ExitCode -ne 0) { throw 'Drawing the icon failed' }
Invoke-Build "$stage\ZodiarkManager.exe" @('/win32icon:obj\panel.ico')

Copy-Item README.md, CHANGELOG.md, LICENSE $stage
# The README shows these pictures
New-Item -ItemType Directory -Force "$stage\docs" | Out-Null
Copy-Item docs\banner-*.png "$stage\docs"
$version = (Get-Item "$stage\ZodiarkManager.exe").VersionInfo.ProductVersion
$zip = "dist\ZodiarkManager-$version.zip"
Compress-Archive -Path "$stage\*" -DestinationPath $zip -Force
Write-Host "Release: $zip"
Get-ChildItem $stage | Format-Table Name, Length
