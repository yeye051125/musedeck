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
    Check 'legacy marker without path binding not owned' (-not $legacy.Owned -and $legacy.Legacy)
    Throws 'uninstall refuses legacy marker' { Assert-MuseDeckOwnedDirectory $testDir }
    Check 'install may upgrade legacy marker in place' ([string]::Equals((Assert-MuseDeckInstallTarget $testDir), $testDir, [StringComparison]::OrdinalIgnoreCase))
    [IO.File]::WriteAllText((Join-Path $testDir '.portable-data'), 'something else')
    Check 'invalid marker rejected' (-not (Get-MuseDeckMarkerInfo $testDir).Owned)
    $stats = Get-MuseDeckDirectoryStats $testDir
    Check 'directory stats count files' ($stats.Files -ge 2 -and $stats.Bytes -gt 0)
} finally {
    if (Test-Path -LiteralPath $testDir) { Remove-Item -LiteralPath $testDir -Recurse -Force }
}
# Junction child write-through guard (isolated temp dirs only).
$junctionBase = Join-Path $programs ('MuseDeck-JunctionTest-' + [guid]::NewGuid().ToString('N'))
$junctionTarget = Join-Path $programs ('MuseDeck-JunctionTarget-' + [guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Path $junctionBase, $junctionTarget -Force | Out-Null
    New-Item -ItemType Junction -Path (Join-Path $junctionBase 'runtime') -Target $junctionTarget | Out-Null
    Throws 'junction child refused' { Assert-MuseDeckNoReparseChild (Join-Path $junctionBase 'runtime') }
    Check 'plain child accepted' ((Assert-MuseDeckNoReparseChild $junctionTarget) -eq $junctionTarget)
} finally {
    $link = Join-Path $junctionBase 'runtime'
    if (Test-Path -LiteralPath $link) { [IO.Directory]::Delete($link, $false) }
    if (Test-Path -LiteralPath $junctionBase) { Remove-Item -LiteralPath $junctionBase -Recurse -Force }
    if (Test-Path -LiteralPath $junctionTarget) { Remove-Item -LiteralPath $junctionTarget -Recurse -Force }
}

# Legacy pre-2.4.2 install (no marker) is upgradeable in place.
$legacyDir = Join-Path $programs ('MuseDeck-LegacyTest-' + [guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Path (Join-Path $legacyDir 'runtime') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $legacyDir 'MuseWorkbench.exe') -Value 'fake'
    Throws 'legacy exe without runtime refused' { Assert-MuseDeckInstallTarget $legacyDir }
    Set-Content -LiteralPath (Join-Path $legacyDir 'runtime\Muse.Root.exe') -Value 'fake'
    Check 'legacy install target accepted' ([string]::Equals((Assert-MuseDeckInstallTarget $legacyDir), $legacyDir, [StringComparison]::OrdinalIgnoreCase))
    Throws 'uninstall still refuses unmarked legacy dir' { Assert-MuseDeckOwnedDirectory $legacyDir }
} finally {
    if (Test-Path -LiteralPath $legacyDir) { Remove-Item -LiteralPath $legacyDir -Recurse -Force }
}

# Switcher directory ownership.
$switcherDir = Join-Path $programs ('MuseDeck-SwitcherTest-' + [guid]::NewGuid().ToString('N'))
try {
    Check 'new switcher dir accepted' ((Assert-MuseDeckSwitcherTarget $switcherDir '') -eq $switcherDir)
    New-Item -ItemType Directory -Path $switcherDir -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $switcherDir 'unrelated.txt') -Value 'user data'
    Throws 'non-empty unowned switcher dir refused' { Assert-MuseDeckSwitcherTarget $switcherDir '' }
    Set-Content -LiteralPath (Join-Path $switcherDir 'MuseAccountSwitcher.exe') -Value 'fake'
    Check 'existing switcher dir accepted' ((Assert-MuseDeckSwitcherTarget $switcherDir '') -eq $switcherDir)
    Check 'switcher inside owned install accepted' ((Assert-MuseDeckSwitcherTarget (Join-Path $testDir 'switcher') $testDir) -ne '')
} finally {
    if (Test-Path -LiteralPath $switcherDir) { Remove-Item -LiteralPath $switcherDir -Recurse -Force }
}

# Uninstall must confirm REMOVE before deleting shortcuts (static regression).
# Normalize line endings: CI checkout (core.autocrlf) yields CRLF while a local copy may be LF.
$uninstallText = (Get-Content -Raw -LiteralPath (Join-Path $project 'uninstall.ps1')) -replace "`r`n", "`n"
$confirmAt = $uninstallText.IndexOf("Type REMOVE")
$shortcutAt = $uninstallText.LastIndexOf("Remove-MuseDeckShortcuts`nRemove-Item")
Check 'REMOVE confirmation precedes shortcut deletion' ($confirmAt -ge 0 -and $shortcutAt -gt $confirmAt)
Check 'uninstall targets MuseDeck.exe' ($uninstallText.Contains("MuseDeck.exe"))

if ($script:failed -gt 0) { throw "$($script:failed) path safety test(s) failed" }
Write-Host 'Path safety: all tests passed.'
