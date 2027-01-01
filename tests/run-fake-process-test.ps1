param([string]$IsolationDir = (Join-Path $env:TEMP 'musedeck-fake-process-test'))
# Starts a harmless fake "Muse.Root.exe" sleeper in an isolated directory and
# verifies: (1) the default close decision does not terminate it,
# (2) a legacy/mismatched identity is refused, (3) only an explicit,
# identity-verified termination stops the fake. No real Muse process is
# involved at any point.
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$runtimeDir = Join-Path $IsolationDir 'runtime'
New-Item -ItemType Directory -Force -Path $runtimeDir | Out-Null
$fakeSrc = Join-Path $IsolationDir 'FakeSleeper.cs'
Set-Content -LiteralPath $fakeSrc -Encoding ascii -Value 'using System; using System.Threading; class P { static void Main() { Thread.Sleep(120000); } }'
$fakeExe = Join-Path $runtimeDir 'Muse.Root.exe'
& $csc /nologo /target:exe /optimize+ /platform:x64 /out:$fakeExe $fakeSrc
if ($LASTEXITCODE -ne 0) { throw 'fake sleeper build failed' }
$harness = Join-Path $IsolationDir 'MuseDeck.Tests.exe'
& $csc /nologo /target:exe /optimize+ /platform:x64 /out:$harness /r:System.dll /r:"$project\dist\MuseDeck.exe" (Join-Path $PSScriptRoot 'FakeProcessHarness.cs')
if ($LASTEXITCODE -ne 0) { throw 'fake harness build failed' }
Copy-Item -LiteralPath (Join-Path $project 'dist\MuseDeck.exe') -Destination (Join-Path $IsolationDir 'MuseDeck.exe') -Force

$fake = Start-Process -FilePath $fakeExe -PassThru -WindowStyle Hidden
try {
    Start-Sleep -Milliseconds 500
    $recorded = $fake.StartTime.ToUniversalTime().Ticks
    & $harness decide-default
    if ($LASTEXITCODE -ne 0) { throw 'default close decision was not HideToTray' }
    $fake.Refresh(); if ($fake.HasExited) { throw 'fake was terminated by default decision' }
    Write-Host 'PASS default close keeps fake instance running'

    & $harness terminate-mismatch $fake.Id 0 $runtimeDir $fakeExe
    if ($LASTEXITCODE -ne 2) { throw "legacy identity should be refused (exit 2), got $LASTEXITCODE" }
    $fake.Refresh(); if ($fake.HasExited) { throw 'fake was terminated despite legacy identity' }
    Write-Host 'PASS legacy/mismatched identity refused'

    & $harness terminate-confirmed $fake.Id $recorded $runtimeDir $fakeExe
    if ($LASTEXITCODE -ne 0) { throw 'confirmed identity-verified termination failed' }
    $fake.Refresh(); if (-not $fake.HasExited) { throw 'fake still running after confirmed termination' }
    Write-Host 'PASS confirmed termination stops only the fake instance'
} finally {
    try { $fake.Refresh(); if (-not $fake.HasExited) { $fake.Kill() } } catch { }
}
Write-Host 'Fake process test: all passed.'
