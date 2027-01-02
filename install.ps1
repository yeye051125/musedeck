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
$switcherDirFull = Assert-MuseDeckSwitcherTarget $SwitcherDir $installDir
$built = Join-Path $project 'dist\MuseDeck.exe'
if (-not (Test-Path -LiteralPath $built)) {
    throw 'dist\MuseDeck.exe was not found. Run build.ps1 first.'
}
# Only a launcher running from THIS install directory blocks the update
# (its exe would be locked). A MuseDeck running from elsewhere is untouched.
$runningHere = Get-Process -Name 'MuseDeck','MuseWorkbench' -ErrorAction SilentlyContinue |
    Where-Object { try { $_.Path -and (Test-MuseDeckPathWithin $_.Path $installDir) } catch { $false } }
if ($runningHere) {
    throw 'Close the MuseDeck running from this install directory before updating it. Closing the launcher only hides it to the tray by default; use Exit all accounts only if you also want to stop the managed Muse instances.'
}
$runtimeDir = Join-Path $installDir 'runtime'
$target = Join-Path $installDir 'MuseDeck.exe'
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
# Public installs are self-contained on the chosen drive. State, profiles, logs and
# backups live under <InstallDir>\data instead of the Windows user profile.
Write-MuseDeckMarker $installDir
foreach ($child in @('runtime','docs','data','switcher')) {
    Assert-MuseDeckNoReparseChild (Join-Path $installDir $child) | Out-Null
}
Assert-MuseDeckNoReparseChild $target | Out-Null
# Upgrade migration: pre-2.4.2 state lived in LocalAppData (MuseDeck root
# for manual 2.4.2 swaps, MuseWorkbench root before that). The marker
# switches the data root to <InstallDir>\data, so copy existing state
# there first instead of starting with an empty account list. The
# LocalAppData copy is left untouched as a fallback.
$dataDir = Join-Path $installDir 'data'
if (-not (Test-Path -LiteralPath (Join-Path $dataDir 'workbench.json'))) {
    foreach ($legacyRoot in @((Join-Path $env:LOCALAPPDATA 'MuseDeck'), (Join-Path $env:LOCALAPPDATA 'MuseWorkbench'))) {
        if (Test-Path -LiteralPath (Join-Path $legacyRoot 'workbench.json')) {
            Write-Host "Migrating existing account data from $legacyRoot to $dataDir ..."
            New-Item -ItemType Directory -Force -Path $dataDir | Out-Null
            robocopy $legacyRoot $dataDir /E /COPY:DAT /DCOPY:DAT /XJ /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Could not migrate account data (robocopy $LASTEXITCODE)." }
            break
        }
    }
}
Copy-Item -LiteralPath $built -Destination $target -Force
# Upgrade migration: drop the pre-2.4.2 binary name from an owned install
# directory. Account data under data\ is untouched.
$legacyTarget = Join-Path $installDir 'MuseWorkbench.exe'
if (Test-Path -LiteralPath $legacyTarget) {
    Assert-MuseDeckNoReparseChild $legacyTarget | Out-Null
    Remove-Item -LiteralPath $legacyTarget -Force
    Write-Host "Removed legacy launcher: $legacyTarget"
}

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
        Assert-MuseDeckNoReparseChild $switcherTarget | Out-Null
        Copy-Item -LiteralPath $switcherSource -Destination $switcherTarget -Force
        Write-MuseDeckSwitcherMarker $switcherDirFull
        $shellForSwitcher = New-Object -ComObject WScript.Shell
        $swDesktop = $shellForSwitcher.SpecialFolders.Item('Desktop')
        $swPrograms = [Environment]::GetFolderPath('Programs')
        $swName = 'Muse ' + [char]0x8D26 + [char]0x53F7 + [char]0x5207 + [char]0x6362
        foreach ($path in @((Join-Path $swDesktop 'Muse.lnk'), (Join-Path $swPrograms ($swName + '.lnk')))) {
            if (Test-Path -LiteralPath $path) {
                $existingTarget = $shellForSwitcher.CreateShortcut($path).TargetPath
                if ($existingTarget -and -not [string]::Equals([IO.Path]::GetFullPath($existingTarget), $switcherTarget, [StringComparison]::OrdinalIgnoreCase)) {
                    Write-Warning "Keeping existing shortcut that points elsewhere: $path -> $existingTarget"
                    continue
                }
            }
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
    if (Test-Path -LiteralPath $path) {
        $existingTarget = $shell.CreateShortcut($path).TargetPath
        $legacyTargetPath = Join-Path $installDir 'MuseWorkbench.exe'
        $isOurs = $existingTarget -and (([string]::Equals([IO.Path]::GetFullPath($existingTarget), $target, [StringComparison]::OrdinalIgnoreCase)) -or ([string]::Equals([IO.Path]::GetFullPath($existingTarget), $legacyTargetPath, [StringComparison]::OrdinalIgnoreCase)))
        if ($existingTarget -and -not $isOurs) {
            Write-Warning "Keeping existing shortcut that points elsewhere: $path -> $existingTarget"
            continue
        }
    }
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
