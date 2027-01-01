# Security policy

## Supported versions

Security fixes are provided for the latest published release only. Please reproduce on the latest [GitHub Release](https://github.com/yeye051125/musedeck/releases/latest) before reporting.

## Reporting a vulnerability

Do **not** open a public issue for a vulnerability that could delete user data, execute untrusted code, leak account data, or bypass the installer/uninstaller path guards.

Use GitHub's private vulnerability reporting on this repository:

**Security → Advisories → Report a vulnerability**

Include:

- affected version and Windows version;
- the component and exact steps to reproduce;
- expected impact;
- a minimal proof of concept if available.

Never attach real account tokens, chat content, full `data` directories, browser cookies, or unredacted backup archives. Maintainers may ask for a redacted log excerpt.

## Scope

In scope:

- MuseDeck launcher, update checker, installer and uninstaller scripts;
- path handling, backup/restore handling, and process ownership checks;
- accidental data disclosure by MuseDeck-controlled code or release artifacts.

Out of scope for this repository:

- vulnerabilities in Meta's official Muse application or Microsoft Windows;
- unsupported combinations with official Muse versions other than the pinned runtime version;
- reports that require an already fully compromised local account or administrator.

## Trust model and known limitations

- MuseDeck is a local single-user Windows tool. It does not listen on a network port, run a server, upload profiles, or send chat content.
- The update checker only reads the public GitHub Releases API over HTTPS and opens a release page in the user's browser. It does not self-replace binaries.
- The bundled `runtime-payload/Muse.Root.dll` is a version-pinned, modified official component and is **not** covered by MuseDeck's MIT license. It is required for the current multi-instance implementation, carries compatibility and supply-chain risk, and should be reviewed before use in a sensitive environment.
- Release artifacts are currently unsigned. Every release publishes a SHA-256 checksum; verify it before running. Checksums detect corruption and mismatched downloads but do not replace an independent code-signing identity review.
- Administrator rights are not required for the default per-user installation. Do not install into or recursively delete system directories, user-profile roots, junctions, or unowned folders; the scripts intentionally refuse these.
- Backups and pre-restore safety copies contain profile state and rely on Windows DPAPI for token protection. They are local-user-only and must not be shared or treated as portable credentials.

## Hardening in v2.4.2 (includes v2.4.1)

- Installer accepts only a per-user `LocalAppData\Programs\<name>` child or a dedicated folder on a non-system drive; refuses protected, system, network, junction, and non-empty unowned directories.
- Portable marker is path-bound. Uninstaller verifies ownership before touching files, rejects reparse points, shows path/size, and requires typing `REMOVE` unless `-Yes` is explicitly passed.
- Runtime copy no longer uses destructive `/MIR`; it uses `/E` into the validated private runtime directory.
- Process termination validates both the private runtime executable path and recorded process start time. Graceful close is attempted before forced tree termination.
- Pre-restore safety copy is retained until the restored account's official window starts successfully.
- CI workflow definitions build and run policy/path and fake-process tests on Windows once pushed to the default branch on GitHub (mirrored in `ci-templates/` for pushes without workflow scope); do not assume Actions has run for a release until its checks are visible on GitHub. Releases publish `SHA256SUMS.txt` covering the zip and `dist/MuseDeck.exe`.

- Closing the launcher never stops managed Muse instances by default; stopping all accounts requires an explicit second confirmation. Legacy run records without a process start time fail closed (no adoption, no forced termination), and legacy `portable` install markers no longer authorize recursive deletion.
