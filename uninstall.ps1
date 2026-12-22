param(
    [string]$InstallDir = 'D:\AI\MuseWorkbench',
    [switch]$RemoveWorkbenchData
)
$ErrorActionPreference = 'Stop'
$installDir = [IO.Path]::GetFullPath($InstallDir)
if (Get-Process -Name 'MuseWorkbench' -ErrorAction SilentlyContinue) { throw 'Close Muse 多开框 first.' }
$shell = New-Object -ComObject WScript.Shell
$desktop = $shell.SpecialFolders.Item('Desktop')
$programs = [Environment]::GetFolderPath('Programs')
$name = 'Muse ' + [char]0x591A + [char]0x5F00 + [char]0x6846
foreach ($path in @((Join-Path $desktop ($name + '.lnk')), (Join-Path $programs ($name + '.lnk')))) {
    if (Test-Path -LiteralPath $path) { try { Remove-Item -LiteralPath $path -Force; Write-Host "Removed shortcut: $path" } catch { } }
}
$portable = Test-Path -LiteralPath (Join-Path $installDir '.portable-data')
$owned = if ($portable) { Join-Path $installDir 'data\launcher-running.json' } else { Join-Path $env:LOCALAPPDATA 'MuseWorkbench\launcher-running.json' }
if (Test-Path -LiteralPath $owned) {
    try { $record = Get-Content -Raw -Encoding UTF8 -LiteralPath $owned | ConvertFrom-Json } catch { $record = $null }
    if ($record -and $record.Processes -and $record.Processes.Count -gt 0) { throw 'Launcher-managed accounts may still be running. Exit them from the tray first.' }
}
if (-not $RemoveWorkbenchData) {
    # Keep runtime\data and the optional portable data directory. Remove only the program.
    $target = Join-Path $installDir 'MuseWorkbench.exe'
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force; Write-Host "Removed launcher: $target" }
    Write-Host 'Kept account data and runtime. Use -RemoveWorkbenchData to remove the whole installation directory.'
    exit 0
}
if (Test-Path -LiteralPath $installDir) { Remove-Item -LiteralPath $installDir -Recurse -Force; Write-Host "Removed: $installDir" }
if (-not $portable) {
    $data = Join-Path $env:LOCALAPPDATA 'MuseWorkbench'
    if (Test-Path -LiteralPath $data) { Remove-Item -LiteralPath $data -Recurse -Force; Write-Host "Removed workbench data: $data" }
}
Write-Host 'Official Muse and its original data were not changed. The bundled account switcher is separate.'
