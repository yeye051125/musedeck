$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
. (Join-Path $project 'scripts\InstallSafety.ps1')
$script:failed = 0
function Check([string]$name, [bool]$condition) {
    if ($condition) { Write-Host "PASS $name" } else { Write-Host "FAIL $name"; $script:failed++ }
}
function Throws([string]$name, [scriptblock]$action) {
    $threw = $false
    try { & $action | Out-Null } catch { $threw = $true }
    Check $name $threw
}

$programs = Join-Path $env:LOCALAPPDATA 'Programs'
$userDir = $env:USERPROFILE
Throws 'rejects drive root' { Assert-MuseDeckSafeInstallPath 'C:\' }
Throws 'rejects Windows directory' { Assert-MuseDeckSafeInstallPath (Join-Path $env:WINDIR 'System32') }
Throws 'rejects Program Files' { Assert-MuseDeckSafeInstallPath (Join-Path $env:ProgramFiles 'MuseDeck') }
Throws 'rejects user profile root' { Assert-MuseDeckSafeInstallPath $userDir }
Throws 'rejects LocalAppData root' { Assert-MuseDeckSafeInstallPath $env:LOCALAPPDATA }
Throws 'rejects Programs base directory' { Assert-MuseDeckSafeInstallPath $programs }
Throws 'rejects UNC path' { Assert-MuseDeckSafeInstallPath '\\server\share\MuseDeck' }
Throws 'rejects system-drive custom directory' { Assert-MuseDeckSafeInstallPath (Join-Path ([IO.Path]::GetPathRoot($env:WINDIR)) 'MuseDeckUnsafeTest') }

$testDir = Join-Path $programs ('MuseDeck-SafetyTest-' + [guid]::NewGuid().ToString('N'))
Check 'allows per-user Programs child' ([string]::Equals((Assert-MuseDeckSafeInstallPath $testDir), $testDir, [StringComparison]::OrdinalIgnoreCase))
try {
    Check 'allows empty new target' ([string]::Equals((Assert-MuseDeckInstallTarget $testDir), $testDir, [StringComparison]::OrdinalIgnoreCase))
    New-Item -ItemType Directory -Path $testDir -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $testDir 'unrelated.txt') -Value 'user data'
    Throws 'rejects non-empty unowned target' { Assert-MuseDeckInstallTarget $testDir }
    Throws 'uninstall refuses unowned directory' { Assert-MuseDeckOwnedDirectory $testDir }
    Write-MuseDeckMarker $testDir
    $info = Get-MuseDeckMarkerInfo $testDir
    Check 'v2 marker is owned' ($info.Owned -and -not $info.Legacy)
    Check 'owned directory accepted' ((Assert-MuseDeckOwnedDirectory $testDir).Owned)
    Check 'upgrade target accepted with marker' ([string]::Equals((Assert-MuseDeckInstallTarget $testDir), $testDir, [StringComparison]::OrdinalIgnoreCase))
    [IO.File]::WriteAllText((Join-Path $testDir '.portable-data'), "MuseDeck-portable-v2`r`nC:\elsewhere`r`n")
    Check 'marker bound to another path rejected' (-not (Get-MuseDeckMarkerInfo $testDir).Owned)
    [IO.File]::WriteAllText((Join-Path $testDir '.portable-data'), 'portable')
    $legacy = Get-MuseDeckMarkerInfo $testDir
    Check 'legacy MuseDeck marker accepted' ($legacy.Owned -and $legacy.Legacy)
    [IO.File]::WriteAllText((Join-Path $testDir '.portable-data'), 'something else')
    Check 'invalid marker rejected' (-not (Get-MuseDeckMarkerInfo $testDir).Owned)
    $stats = Get-MuseDeckDirectoryStats $testDir
    Check 'directory stats count files' ($stats.Files -ge 2 -and $stats.Bytes -gt 0)
} finally {
    if (Test-Path -LiteralPath $testDir) { Remove-Item -LiteralPath $testDir -Recurse -Force }
}
if ($script:failed -gt 0) { throw "$($script:failed) path safety test(s) failed" }
Write-Host 'Path safety: all tests passed.'
