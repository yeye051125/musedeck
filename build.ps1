$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw 'Cannot find the built-in .NET Framework 4.x C# compiler.' }
$source = Get-ChildItem -LiteralPath (Join-Path $project 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }
$outDir = Join-Path $project 'dist'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$exe = Join-Path $outDir 'MuseDeck.exe'
& $csc /nologo /target:winexe /optimize+ /platform:x64 /utf8output /out:$exe `
    /win32icon:"$project\assets\muse.ico" `
    /win32manifest:"$project\src\app.manifest" `
    /resource:"$project\assets\muse-logo.png,MuseLogo.png" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll $source
if ($LASTEXITCODE -ne 0) { throw "Build failed (csc exit code $LASTEXITCODE)." }
# Remove the pre-2.4.2 output name so dist never ships both binaries.
$legacyExe = Join-Path $outDir 'MuseWorkbench.exe'
if (Test-Path -LiteralPath $legacyExe) { Remove-Item -LiteralPath $legacyExe -Force }
Write-Host "Built $exe"
Get-Item -LiteralPath $exe | Select-Object Name, Length, LastWriteTime
