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
if (Get-Process -Name 'MuseWorkbench' -ErrorAction SilentlyContinue) { throw 'Close MuseDeck first.' }
$owned = Join-Path $installDir 'data\launcher-running.json'
if (Test-Path -LiteralPath $owned) {
    try { $record = Get-Content -Raw -Encoding UTF8 -LiteralPath $owned | ConvertFrom-Json } catch { $record = $null }
    if ($record -and $record.Processes -and $record.Processes.Count -gt 0) { throw 'Launcher-managed accounts may still be running. Exit them from the tray first.' }
}

$target = Join-Path $installDir 'MuseWorkbench.exe'
$shell = New-Object -ComObject WScript.Shell
$desktop = $shell.SpecialFolders.Item('Desktop')
$programs = [Environment]::GetFolderPath('Programs')
foreach ($path in @((Join-Path $desktop 'MuseDeck.lnk'), (Join-Path $programs 'MuseDeck.lnk'))) {
    if (-not (Test-Path -LiteralPath $path)) { continue }
    try {
        $shortcut = $shell.CreateShortcut($path)
        if ([string]::Equals([IO.Path]::GetFullPath($shortcut.TargetPath), $target, [StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -LiteralPath $path -Force
            Write-Host "Removed shortcut: $path"
        }
    } catch { }
}

if (-not $RemoveWorkbenchData) {
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force; Write-Host "Removed launcher: $target" }
    Write-Host 'Kept account data and runtime. Use -RemoveWorkbenchData to remove the whole installation directory.'
    exit 0
}

# The marker is a path-bound ownership marker written by install.ps1. Legacy
# MuseDeck installs used the literal "portable" marker and remain upgradable.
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
Remove-Item -LiteralPath $installDir -Recurse -Force
Write-Host "Removed: $installDir"
Write-Host 'Official Muse and its original data were not changed. The bundled account switcher is separate.'
