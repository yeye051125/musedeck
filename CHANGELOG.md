# Changelog

## v2.4.3 - 2027-01-02 - LauncherForm split, legacy upgrade path

- Structural refactor only: the 2,180-line `LauncherForm.cs` is split into
  partial-class files by responsibility (Accounts, Animation, Lifecycle,
  Drawing, DrawingCards, CloseSheet, Input, Actions, Menus, Tray,
  DrawingHelpers). No behavior change; build.ps1 and the csproj already
  glob `src\*.cs`.
- Legacy upgrade fix: pre-2.4.2 installs (`MuseWorkbench.exe` beside the
  isolated runtime, no ownership marker) are now recognized as upgradeable
  in place instead of being refused as unowned directories.
- Account-data migration: the installer copies existing LocalAppData state
  (`MuseDeck` root, else legacy `MuseWorkbench` root) into
  `<InstallDir>\data` before the marker switches the data root, and the
  launcher itself falls back to the legacy root when the renamed root has
  no state yet. Upgrading no longer starts with an empty account list.

## v2.4.2 — 2027-01-01 — Close-safety, guardrail residuals, naming

### Close behavior (the important one)

- Closing MuseDeck no longer stops the Muse instances it manages by
  default. With accounts online, the close sheet defaults to minimizing to
  the tray (Enter key included); instances keep running and are re-adopted
  on next launch. "Exit all accounts" now requires a second explicit
  confirmation (Cancel is the default button) from both the close sheet and
  the tray menu, and a plain launcher exit never calls StopAll.
- Termination is fail-closed: legacy run records without a process start
  time no longer authorize adoption or forced termination (PID-reuse
  safety), and the startup-timeout, crashed-entry and orphan-cleanup paths
  now try a graceful close before any forced tree kill, always verifying
  process name, owned runtime path and start time first.

### Guardrails

- Installer refuses to write through junctions/symlinks placed inside the
  install directory (`runtime\`, `docs\`, `data\`, `switcher\`, the exe).
- `SwitcherDir` gets ownership discipline: new/empty, an existing switcher,
  a MuseDeck switcher marker, or inside the owned install dir; unrelated
  non-empty folders are refused. Existing shortcuts that point elsewhere
  are kept, not overwritten.
- Uninstaller runs ownership, reparse-point and `REMOVE` confirmation
  before deleting anything, including shortcuts; cancelling leaves the
  installation untouched. Legacy `portable` markers (no path binding) no
  longer authorize recursive deletion — run `install.ps1` once to upgrade
  the marker in place.
- Install/uninstall only block on a launcher running from that same
  install directory, not on any MuseDeck process on the machine.

### Naming, engineering, tests

- The launcher binary is now `MuseDeck.exe` (was `MuseWorkbench.exe`);
  installer removes the legacy binary from an owned install dir and
  shortcuts are migrated. Account data is untouched.
- Added `MuseDeck.csproj` for IDE use; `build.ps1` (system csc) remains
  the canonical build. Assembly/manifest versions now match the release.
- CI/release workflow definitions build, run the policy/path tests and a
  fake-process isolation test, verify the tag matches the app version,
  package `MuseDeck-<tag>.zip` and publish `SHA256SUMS.txt` (zip + exe).
  They take effect once pushed to GitHub; this release does not claim
  Actions runs that have not happened yet. `ci-templates/` mirrors them
  for pushes without workflow scope.
- Test isolation mode (off by default): `MUSEDECK_TEST_INSTANCE=<id>`
  separates the single-instance identity, `MUSEDECK_DATA_ROOT` /
  `MUSEDECK_HOME` isolate data, `MUSEDECK_DRY_RUN_TERMINATION=1` makes
  termination log-only. See `tests/run-fake-process-test.ps1`.

### Still not done

- Authenticode signing is still not configured (no certificate); verify
  the published SHA-256 before running. SmartScreen may warn.
- `runtime-payload/Muse.Root.dll` remains a version-pinned modified
  official component targeting Muse 6.36.100.0 only. If official Muse
  updates past that, do not refresh the runtime until compatibility is
  re-verified; the installer refuses mismatched versions.
- `LauncherForm.cs` remains large; splitting waits for broader regression
  coverage.

## v2.4.1 — 2026-12-23 — Security and release hardening

### Data safety

- Installer now accepts only a dedicated child of per-user `LocalAppData\Programs` or a dedicated folder on a non-system drive. Protected, system, network, junction and non-empty unowned directories are refused.
- New path-bound `.portable-data` marker; legacy `portable` markers remain upgradable.
- Uninstaller validates ownership first, refuses reparse points, prints full path/file count/size and requires typing `REMOVE`. Non-interactive destruction requires explicit `-Yes`.
- Removed destructive `robocopy /MIR`; runtime copy now uses non-deleting `/E` into the validated private runtime directory.
- Restored-profile safety copy is no longer deleted immediately; it is retained until the restored account's official window starts successfully.

### Process safety

- Run records now include process creation time; adoption and orphan cleanup reject PID-reuse mismatches.
- Termination validates the private runtime image path and creation time before acting.
- Stop first sends a normal close request and waits up to 1.5 seconds. If official Muse only hides to tray, logs that fact and then performs a bounded forced tree cleanup.

### Reliability and trust

- Launching a second instance now restores/activates the existing MuseDeck window instead of silently exiting.
- Added C# policy tests (32 assertions) for version/update rules, process creation-time checks and owned-runtime path validation.
- Added PowerShell path-safety tests for destructive-operation guards.
- Added GitHub Actions CI definitions for Windows build/tests and tag-driven release asset builds with SHA-256. The definitions are in the source package and mirrored in `ci-templates/`; GitHub executes them once `.github/workflows/` is present on the default branch.
- Releases include `SHA256SUMS.txt`; README AI install/update prompts require checksum verification.
- Added `SECURITY.md`, changelog and issue templates.
- Public installer default moved from `D:\AI\MuseDeck` to `%LOCALAPPDATA%\Programs\MuseDeck`; explicit non-system drive paths remain supported.

### Known follow-ups

- Authenticode signing is not yet configured.
- `LauncherForm.cs` remains large; split only after broader regression coverage exists.
- The version-pinned modified official runtime remains the largest compatibility and trust risk. A supported upstream integration or a separately governed compatibility strategy is still required.

## v2.4.0 — 2026-12-23

- Added background and manual GitHub release update checks.
- Added update dialog with Open GitHub, Remind me later (24 hours), and Skip this version.
- Added AI update prompt to README.

## v2.3.2 — 2026-12-23

- Restored hidden-to-tray official windows through the exact per-process `H.NotifyIcon` callback instead of UI Automation or raw `ShowWindow`.
- Fixed blank/light native titlebar shell after recall.

## v2.3.0 — 2026-12-23

- Added switchable Chinese/English interface and MuseDeck branding.
