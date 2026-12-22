param(
    [switch]$RemoveSavedData
)
$ErrorActionPreference = 'Stop'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\MuseAccountSwitcher'
$target = Join-Path $installDir 'MuseAccountSwitcher.exe'
$shell = New-Object -ComObject WScript.Shell
$desktop = $shell.SpecialFolders.Item('Desktop')
$programs = [Environment]::GetFolderPath('Programs')
$startMenuName = 'Muse ' + [char]0x8D26 + [char]0x53F7 + [char]0x5207 + [char]0x6362
$candidates = @(
    (Join-Path $desktop 'Muse.lnk'),
    (Join-Path $programs ($startMenuName + '.lnk')),
    (Join-Path $programs 'Muse Account Switcher.lnk')
)
foreach ($path in $candidates) {
    if (Test-Path -LiteralPath $path) {
        $shortcut = $shell.CreateShortcut($path)
        if ($shortcut.TargetPath -eq $target) {
            Remove-Item -LiteralPath $path -Force
            Write-Host "Removed shortcut: $path"
        }
    }
}
$running = Get-Process -Name 'MuseAccountSwitcher' -ErrorAction SilentlyContinue
if ($running) {
    throw 'Close the Muse account picker before uninstalling.'
}
if (Test-Path -LiteralPath $installDir) {
    Remove-Item -LiteralPath $installDir -Recurse -Force
    Write-Host "Removed program files: $installDir"
}
if ($RemoveSavedData) {
    $state = Join-Path $env:LOCALAPPDATA 'MuseAccountSwitcher'
    if (Test-Path -LiteralPath $state) {
        Remove-Item -LiteralPath $state -Recurse -Force
        Write-Host "Removed saved snapshots: $state"
    }
}
Write-Host 'Muse itself was not changed or removed.'
