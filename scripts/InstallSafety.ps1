# Shared destructive-operation guards for install.ps1 / uninstall.ps1.
# Dot-source this file from PowerShell 5.1+.
$script:MuseDeckMarkerHeader = 'MuseDeck-portable-v2'

function Get-MuseDeckNormalizedPath {
    param([Parameter(Mandatory=$true)][string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'Path is empty.' }
    if ($Path.StartsWith('\\')) { throw "Network and device paths are not allowed: $Path" }
    $full = [IO.Path]::GetFullPath($Path)
    $root = [IO.Path]::GetPathRoot($full)
    if ($full.Length -gt $root.Length) { $full = $full.TrimEnd('\') }
    if ($full.EndsWith(' ') -or $full.EndsWith('.')) { throw "Ambiguous path ending: $Path" }
    return $full
}

function Test-MuseDeckPathWithin {
    param([Parameter(Mandatory=$true)][string]$Child, [Parameter(Mandatory=$true)][string]$Parent)
    $c = Get-MuseDeckNormalizedPath $Child
    $p = Get-MuseDeckNormalizedPath $Parent
    if ([string]::Equals($c, $p, [StringComparison]::OrdinalIgnoreCase)) { return $true }
    return $c.StartsWith($p.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)
}

function Assert-MuseDeckSafeInstallPath {
    param([Parameter(Mandatory=$true)][string]$Path)
    $full = Get-MuseDeckNormalizedPath $Path
    $root = [IO.Path]::GetPathRoot($full).TrimEnd('\')
    if ([string]::Equals($full.TrimEnd('\'), $root, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing a drive root as an install directory: $full"
    }
    # Public default: per-user LocalAppData\Programs\<name>. No admin rights required.
    $localPrograms = Get-MuseDeckNormalizedPath (Join-Path $env:LOCALAPPDATA 'Programs')
    if ([string]::Equals($full, $localPrograms, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing the shared Programs directory itself; choose a dedicated child folder: $full"
    }
    $allowedUserPrograms = (Test-MuseDeckPathWithin $full $localPrograms) -and -not [string]::Equals($full, $localPrograms, [StringComparison]::OrdinalIgnoreCase)
    # Explicit D:\... style choices on a non-system drive remain supported.
    $systemRoot = [IO.Path]::GetPathRoot($env:WINDIR).TrimEnd('\')
    $allowedOtherDrive = -not [string]::Equals($root, $systemRoot, [StringComparison]::OrdinalIgnoreCase)
    if (-not ($allowedUserPrograms -or $allowedOtherDrive)) {
        throw "Unsafe install location. On the system drive use `$env:LOCALAPPDATA\Programs\<name>; otherwise choose a dedicated folder on a non-system drive. Got: $full"
    }
    $protectedRecursive = @($env:WINDIR, $env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:ProgramData)
    foreach ($item in $protectedRecursive) {
        if ([string]::IsNullOrWhiteSpace($item)) { continue }
        $p = Get-MuseDeckNormalizedPath $item
        if ((Test-MuseDeckPathWithin $full $p) -or (Test-MuseDeckPathWithin $p $full)) {
            throw "Refusing a protected directory or its ancestor: $full (protected: $p)"
        }
    }
    $protectedExact = @($env:USERPROFILE, $env:LOCALAPPDATA, $env:APPDATA)
    foreach ($item in $protectedExact) {
        if ([string]::IsNullOrWhiteSpace($item)) { continue }
        $p = Get-MuseDeckNormalizedPath $item
        if ([string]::Equals($full, $p, [StringComparison]::OrdinalIgnoreCase) -or (Test-MuseDeckPathWithin $p $full)) {
            throw "Refusing a protected directory or its ancestor: $full (protected: $p)"
        }
    }
    if (Test-Path -LiteralPath $full -PathType Leaf) { throw "Install path is an existing file: $full" }
    if (Test-Path -LiteralPath $full) {
        $item = Get-Item -LiteralPath $full -Force
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Refusing a junction or symbolic link install directory: $full" }
    }
    return $full
}

function Get-MuseDeckMarkerInfo {
    param([Parameter(Mandatory=$true)][string]$InstallDir)
    $full = Get-MuseDeckNormalizedPath $InstallDir
    $marker = Join-Path $full '.portable-data'
    $info = [pscustomobject]@{ Exists=$false; Owned=$false; Legacy=$false; Reason='marker missing' }
    if (-not (Test-Path -LiteralPath $marker -PathType Leaf)) { return $info }
    $info.Exists = $true
    $raw = [IO.File]::ReadAllText($marker)
    $text = $raw.Trim()
    if ($text -ceq 'portable') {
        # Legacy markers carry no path binding, so they no longer prove
        # ownership for destructive operations. install.ps1 may upgrade a
        # legacy directory in place (writing the path-bound marker); the
        # uninstaller refuses until that upgrade has happened.
        $info.Owned = $false; $info.Legacy = $true; $info.Reason = 'legacy marker without path binding; run install.ps1 once to upgrade the marker'
        return $info
    }
    $lines = $raw -split "`r?`n"
    if ($lines.Count -ge 2 -and $lines[0].Trim() -ceq $script:MuseDeckMarkerHeader) {
        try { $recorded = Get-MuseDeckNormalizedPath $lines[1].Trim() } catch { $recorded = '' }
        if ([string]::Equals($recorded, $full, [StringComparison]::OrdinalIgnoreCase)) {
            $info.Owned = $true; $info.Reason = 'signed-path MuseDeck marker'
            return $info
        }
        $info.Reason = 'marker belongs to another path'
        return $info
    }
    $info.Reason = 'unrecognized marker content'
    return $info
}

function Write-MuseDeckMarker {
    param([Parameter(Mandatory=$true)][string]$InstallDir)
    $full = Get-MuseDeckNormalizedPath $InstallDir
    [IO.File]::WriteAllText((Join-Path $full '.portable-data'), $script:MuseDeckMarkerHeader + "`r`n" + $full + "`r`n", (New-Object Text.UTF8Encoding($false)))
}

function Assert-MuseDeckOwnedDirectory {
    param([Parameter(Mandatory=$true)][string]$InstallDir)
    $full = Get-MuseDeckNormalizedPath $InstallDir
    if (-not (Test-Path -LiteralPath $full -PathType Container)) { throw "Installation directory does not exist: $full" }
    $info = Get-MuseDeckMarkerInfo $full
    if (-not $info.Owned) { throw "Refusing to modify an unowned directory ($($info.Reason)): $full" }
    return $info
}

function Test-MuseDeckLegacyInstall {
    # Pre-2.4.2 installs (MuseWorkbench.exe beside an isolated runtime,
    # no ownership marker) are ours to upgrade in place.
    param([Parameter(Mandatory=$true)][string]$InstallDir)
    return (Test-Path -LiteralPath (Join-Path $InstallDir 'MuseWorkbench.exe') -PathType Leaf) -and
           (Test-Path -LiteralPath (Join-Path $InstallDir 'runtime\Muse.Root.exe') -PathType Leaf)
}

function Assert-MuseDeckInstallTarget {
    param([Parameter(Mandatory=$true)][string]$InstallDir)
    $full = Assert-MuseDeckSafeInstallPath $InstallDir
    if (Test-Path -LiteralPath $full) {
        $info = Get-MuseDeckMarkerInfo $full
        if ($info.Legacy) { return $full }
        if (-not $info.Exists -and (Test-MuseDeckLegacyInstall $full)) { return $full }
        if (-not $info.Owned) {
            $first = Get-ChildItem -LiteralPath $full -Force -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($null -ne $first) { throw "Refusing to install into a non-empty directory not owned by MuseDeck ($($info.Reason)): $full" }
        }
    }
    return $full
}

function Get-MuseDeckDirectoryStats {
    param([Parameter(Mandatory=$true)][string]$Path)
    $items = @(Get-ChildItem -LiteralPath $Path -Force -Recurse -ErrorAction Stop)
    $bytes = ($items | Where-Object { -not $_.PSIsContainer } | Measure-Object -Property Length -Sum).Sum
    if ($null -eq $bytes) { $bytes = 0 }
    return [pscustomobject]@{ Files=@($items | Where-Object { -not $_.PSIsContainer }).Count; Directories=@($items | Where-Object { $_.PSIsContainer }).Count; Bytes=[int64]$bytes }
}

function Assert-MuseDeckNoReparsePoints {
    param([Parameter(Mandatory=$true)][string]$Path)
    $found = @(Get-ChildItem -LiteralPath $Path -Force -Recurse -ErrorAction Stop | Where-Object { ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 })
    if ($found.Count -gt 0) { throw "Refusing recursive deletion: directory contains junctions or symbolic links: $($found[0].FullName)" }
}

function Assert-MuseDeckNoReparseChild {
    # Refuse to write through a junction/symlink placed inside an owned
    # install directory (runtime\, docs\, data\, switcher\ ...). The install
    # root itself is checked by Assert-MuseDeckSafeInstallPath; this covers
    # the children the installer copies into.
    param([Parameter(Mandatory=$true)][string]$Path)
    if (Test-Path -LiteralPath $Path) {
        $item = Get-Item -LiteralPath $Path -Force
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "Refusing to write through a junction or symbolic link: $Path"
        }
    }
    return $Path
}

function Assert-MuseDeckSwitcherTarget {
    # The switcher directory gets an executable copied into it and shortcuts
    # pointed at it, so it needs the same ownership discipline as the main
    # install dir: new/empty, already containing the switcher, carrying our
    # marker, or inside an owned MuseDeck install. Anything else is refused
    # instead of silently writing into an unrelated non-empty folder.
    param(
        [Parameter(Mandatory=$true)][string]$SwitcherDir,
        [string]$InstallDir = ''
    )
    $full = Assert-MuseDeckSafeInstallPath $SwitcherDir
    if ($InstallDir -and (Test-MuseDeckPathWithin $full $InstallDir)) { return $full }
    if (-not (Test-Path -LiteralPath $full)) { return $full }
    Assert-MuseDeckNoReparseChild $full | Out-Null
    if (Test-Path -LiteralPath (Join-Path $full '.musedeck-switcher') -PathType Leaf) { return $full }
    if (Test-Path -LiteralPath (Join-Path $full 'MuseAccountSwitcher.exe') -PathType Leaf) { return $full }
    $first = Get-ChildItem -LiteralPath $full -Force -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $first) { return $full }
    throw "Refusing to install the account switcher into a non-empty directory that is not owned by MuseDeck: $full"
}

function Write-MuseDeckSwitcherMarker {
    param([Parameter(Mandatory=$true)][string]$SwitcherDir)
    [IO.File]::WriteAllText((Join-Path $SwitcherDir '.musedeck-switcher'),
        "MuseDeck-switcher-v1`r`n" + (Get-MuseDeckNormalizedPath $SwitcherDir) + "`r`n",
        (New-Object Text.UTF8Encoding($false)))
}
