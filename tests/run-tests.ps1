$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
& (Join-Path $project 'build.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$testExe = Join-Path $bin 'MuseDeck.Tests.exe'
& $csc /nologo /target:exe /optimize+ /platform:x64 /out:$testExe `
    /r:System.dll /r:System.Core.dll /r:"$project\dist\MuseWorkbench.exe" (Join-Path $PSScriptRoot 'Program.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test harness compilation failed.' }
Copy-Item -LiteralPath (Join-Path $project 'dist\MuseWorkbench.exe') -Destination (Join-Path $bin 'MuseWorkbench.exe') -Force
& $testExe
if ($LASTEXITCODE -ne 0) { throw "C# policy tests failed (exit $LASTEXITCODE)." }
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'PathSafety.Tests.ps1')
if ($LASTEXITCODE -ne 0) { throw "PowerShell path safety tests failed (exit $LASTEXITCODE)." }
Write-Host 'All automated tests passed.'
