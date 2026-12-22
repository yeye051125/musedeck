$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $MyInvocation.MyCommand.Path
$built = Join-Path $project 'dist\MuseAccountSwitcher.exe'
if (-not (Test-Path -LiteralPath $built)) {
    throw 'Build first: dist\MuseAccountSwitcher.exe was not found.'
}
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\MuseAccountSwitcher'
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
$target = Join-Path $installDir 'MuseAccountSwitcher.exe'
Copy-Item -LiteralPath $built -Destination $target -Force
$readme = Join-Path $project 'README.md'
if (Test-Path -LiteralPath $readme) {
    Copy-Item -LiteralPath $readme -Destination (Join-Path $installDir 'README.md') -Force
    $preview = Join-Path $project 'docs\picker-preview.png'
    if (Test-Path -LiteralPath $preview) {
        $docs = Join-Path $installDir 'docs'
        New-Item -ItemType Directory -Force -Path $docs | Out-Null
        Copy-Item -LiteralPath $preview -Destination (Join-Path $docs 'picker-preview.png') -Force
    }
}

$shell = New-Object -ComObject WScript.Shell
$desktop = $shell.SpecialFolders.Item('Desktop')
$programs = [Environment]::GetFolderPath('Programs')
$startMenuName = 'Muse ' + [char]0x8D26 + [char]0x53F7 + [char]0x5207 + [char]0x6362
$shortcuts = @(
    (Join-Path $desktop 'Muse.lnk'),
    (Join-Path $programs ($startMenuName + '.lnk'))
)
foreach ($path in $shortcuts) {
    $shortcut = $shell.CreateShortcut($path)
    $shortcut.TargetPath = $target
    $shortcut.WorkingDirectory = $installDir
    $shortcut.IconLocation = "$target,0"
    $shortcut.Description = 'Choose a Muse account before opening Muse'
    $shortcut.Save()
    Write-Host "Shortcut: $path"
}
Write-Host "Installed: $target"
