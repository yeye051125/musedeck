param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\MuseDeck'),
    [string]$SwitcherDir = '',
    [switch]$RefreshRuntime,
    [switch]$SkipSwitcher
)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $project 'scripts\InstallSafety.ps1')
$installDir = Assert-MuseDeckInstallTarget $InstallDir
if ([string]::IsNullOrWhiteSpace($SwitcherDir)) { $SwitcherDir = Join-Path $installDir 'switcher' }
$switcherDirFull = Assert-MuseDeckSafeInstallPath $SwitcherDir
$built = Join-Path $project 'dist\MuseWorkbench.exe'
if (-not (Test-Path -LiteralPath $built)) {
    throw 'dist\MuseWorkbench.exe was not found. Run build.ps1 first.'
}
if (Get-Process -Name 'MuseWorkbench' -ErrorAction SilentlyContinue) {
    throw 'Close MuseDeck before installing or updating.'
}
$runtimeDir = Join-Path $installDir 'runtime'
$target = Join-Path $installDir 'MuseWorkbench.exe'
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
# Public installs are self-contained on the chosen drive. State, profiles, logs and
# backups live under <InstallDir>\data instead of the Windows user profile.
Write-MuseDeckMarker $installDir
Copy-Item -LiteralPath $built -Destination $target -Force

if ($RefreshRuntime -or -not (Test-Path -LiteralPath (Join-Path $runtimeDir 'Muse.Root.exe'))) {
    $supportedVersion = '6.36.100.0'
    $muse = Get-AppxPackage -Name 'Facebook.Muse' | Sort-Object Version -Descending | Select-Object -First 1
    if (-not $muse) { throw 'Meta Muse is not installed for this Windows user. Install it from the Microsoft Store first.' }
    if ([string]$muse.Version -ne $supportedVersion) {
        throw "This runtime payload targets Muse $supportedVersion, but the installed version is $($muse.Version)."
    }
    $payload = Join-Path $project 'runtime-payload\Muse.Root.dll'
    if (-not (Test-Path -LiteralPath $payload)) { throw 'Missing runtime-payload\Muse.Root.dll.' }
    Write-Host 'Copying the installed official Muse runtime into the isolated directory...'
    New-Item -ItemType Directory -Force -Path $runtimeDir | Out-Null
    $runtimeItem = Get-Item -LiteralPath $runtimeDir -Force
    if (($runtimeItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Refusing a junction or symbolic link runtime directory: $runtimeDir" }
    # /E copies without deleting anything in the destination. The directory was
    # already validated as a dedicated child of an owned MuseDeck installation.
    robocopy $muse.InstallLocation $runtimeDir /E /COPY:DAT /DCOPY:DAT /XJ /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Could not copy the official runtime (robocopy $LASTEXITCODE)." }
    Copy-Item -LiteralPath $payload -Destination (Join-Path $runtimeDir 'Muse.Root.dll') -Force
    $ddlm = Get-AppxPackage | Where-Object { $_.Name -like 'Microsoft.WinAppRuntime.DDLM.2.7.2*' -and $_.Architecture -eq 'X64' }
    if (-not $ddlm) { Add-AppxPackage -Path (Join-Path $project 'assets\Microsoft.WindowsAppRuntime.DDLM.2.msix') -ErrorAction Stop }
} else {
    Write-Host 'Keeping the existing isolated official runtime.'
}

# The original account switcher remains the login/add-account surface. Bundle it for
# fresh computers so one installer is enough; keep an already installed copy intact.
if (-not $SkipSwitcher) {
    $switcherSource = Join-Path $project 'switcher\dist\MuseAccountSwitcher.exe'
    $switcherTarget = Join-Path $switcherDirFull 'MuseAccountSwitcher.exe'
    if ((Test-Path -LiteralPath $switcherSource) -and -not (Test-Path -LiteralPath $switcherTarget)) {
        New-Item -ItemType Directory -Force -Path $switcherDirFull | Out-Null
        Copy-Item -LiteralPath $switcherSource -Destination $switcherTarget -Force
        $shellForSwitcher = New-Object -ComObject WScript.Shell
        $swDesktop = $shellForSwitcher.SpecialFolders.Item('Desktop')
        $swPrograms = [Environment]::GetFolderPath('Programs')
        $swName = 'Muse ' + [char]0x8D26 + [char]0x53F7 + [char]0x5207 + [char]0x6362
        foreach ($path in @((Join-Path $swDesktop 'Muse.lnk'), (Join-Path $swPrograms ($swName + '.lnk')))) {
            $shortcut = $shellForSwitcher.CreateShortcut($path)
            $shortcut.TargetPath = $switcherTarget
            $shortcut.WorkingDirectory = $switcherDirFull
            $shortcut.IconLocation = "$switcherTarget,0"
            $shortcut.Description = 'Muse account switcher and add-account surface'
            $shortcut.Save()
        }
        Write-Host "Bundled account switcher: $switcherTarget"
    } elseif (Test-Path -LiteralPath $switcherTarget) {
        Write-Host "Keeping existing account switcher: $switcherTarget"
    } else {
        Write-Warning 'Bundled switcher was not found; use -SkipSwitcher or install the original switcher separately.'
    }
}

$readme = Join-Path $project 'README.md'
if (Test-Path -LiteralPath $readme) { Copy-Item -LiteralPath $readme -Destination (Join-Path $installDir 'README.md') -Force }
$docsSource = Join-Path $project 'docs'
if (Test-Path -LiteralPath $docsSource) {
    $docsTarget = Join-Path $installDir 'docs'
    New-Item -ItemType Directory -Force -Path $docsTarget | Out-Null
    Get-ChildItem -LiteralPath $docsSource -File | Copy-Item -Destination $docsTarget -Force
}

$shell = New-Object -ComObject WScript.Shell
$desktop = $shell.SpecialFolders.Item('Desktop')
$programs = [Environment]::GetFolderPath('Programs')
$name = 'MuseDeck'
foreach ($path in @((Join-Path $desktop ($name + '.lnk')), (Join-Path $programs ($name + '.lnk')))) {
    $shortcut = $shell.CreateShortcut($path)
    $shortcut.TargetPath = $target
    $shortcut.WorkingDirectory = $installDir
    $shortcut.IconLocation = "$target,0"
    $shortcut.Description = 'Muse independent-window multi-account launcher'
    $shortcut.Save()
    Write-Host "Shortcut: $path"
}
Write-Host "Installed: $target"
Write-Host "Account data will be kept under: $(Join-Path $installDir 'data')"
