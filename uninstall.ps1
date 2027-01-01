param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\MuseDeck'),
    [switch]$RemoveWorkbenchData,
    [switch]$Yes
)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $project 'scripts\InstallSafety.ps1')

$installDir = Assert-MuseDeckSafeInstallPath $InstallDir
$marker = Assert-MuseDeckOwnedDirectory $installDir
$runningHere = Get-Process -Name 'MuseDeck','MuseWorkbench' -ErrorAction SilentlyContinue |
    Where-Object { try { $_.Path -and (Test-MuseDeckPathWithin $_.Path $installDir) } catch { $false } }
if ($runningHere) { throw 'Close the MuseDeck running from this install directory first (tray Exit all accounts, confirmed, also stops managed instances).' }
$owned = Join-Path $installDir 'data\launcher-running.json'
if (Test-Path -LiteralPath $owned) {
    try { $record = Get-Content -Raw -Encoding UTF8 -LiteralPath $owned | ConvertFrom-Json } catch { $record = $null }
    if ($record -and $record.Processes -and $record.Processes.Count -gt 0) { throw 'Launcher-managed accounts may still be running. Exit them from the tray first.' }
}

$target = Join-Path $installDir 'MuseDeck.exe'
$legacyTarget = Join-Path $installDir 'MuseWorkbench.exe'

function Remove-MuseDeckShortcuts {
    $shell = New-Object -ComObject WScript.Shell
    $desktop = $shell.SpecialFolders.Item('Desktop')
    $programs = [Environment]::GetFolderPath('Programs')
    foreach ($path in @((Join-Path $desktop 'MuseDeck.lnk'), (Join-Path $programs 'MuseDeck.lnk'))) {
        if (-not (Test-Path -LiteralPath $path)) { continue }
        try {
            $shortcut = $shell.CreateShortcut($path)
            $st = [IO.Path]::GetFullPath($shortcut.TargetPath)
            if ([string]::Equals($st, $target, [StringComparison]::OrdinalIgnoreCase) -or
                [string]::Equals($st, $legacyTarget, [StringComparison]::OrdinalIgnoreCase)) {
                Remove-Item -LiteralPath $path -Force
                Write-Host "Removed shortcut: $path"
            }
        } catch { }
    }
}

if (-not $RemoveWorkbenchData) {
    foreach ($exe in @($target, $legacyTarget)) {
        if (Test-Path -LiteralPath $exe) {
            Assert-MuseDeckNoReparseChild $exe | Out-Null
            Remove-Item -LiteralPath $exe -Force
            Write-Host "Removed launcher: $exe"
        }
    }
    Remove-MuseDeckShortcuts
    Write-Host 'Kept account data and runtime. Use -RemoveWorkbenchData to remove the whole installation directory.'
    exit 0
}

# Destructive path: ownership, reparse-point and REMOVE confirmation all
# happen BEFORE anything (including shortcuts) is deleted, so cancelling
# really leaves the installation untouched.
Assert-MuseDeckNoReparsePoints $installDir
$stats = Get-MuseDeckDirectoryStats $installDir
$mb = [Math]::Round($stats.Bytes / 1MB, 2)
Write-Host ''
Write-Host 'WARNING: permanent recursive deletion of MuseDeck account data and runtime.'
Write-Host "  Path : $installDir"
Write-Host "  Size : $mb MB ($($stats.Files) files, $($stats.Directories) directories)"
Write-Host "  Marker: $($marker.Reason)"
if (-not $Yes) {
    $answer = Read-Host 'Type REMOVE (uppercase) to permanently delete this directory, anything else cancels'
    if ($answer -cne 'REMOVE') { Write-Host 'Cancelled. Nothing was deleted.'; exit 2 }
}
Remove-MuseDeckShortcuts
Remove-Item -LiteralPath $installDir -Recurse -Force
Write-Host "Removed: $installDir"
Write-Host 'Official Muse and its original data were not changed. The bundled account switcher is separate.'
