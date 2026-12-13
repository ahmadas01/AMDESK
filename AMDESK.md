# AMDESK

AMDESK is an AM.NET branded Windows x64 build of RustDesk. The same AMDESK.exe runs on the operator laptop and the customer's laptop.

## Use

Download **AMDESK.exe** from [AMDESK Releases](https://github.com/ahmadas01/AMDESK/releases/latest). Run it on both laptops. It installs into the current user's LocalAppData folder and creates Desktop and Start Menu shortcuts; administrator access is not required. Keep AMDESK running on the customer laptop, enter the customer's ID on the operator laptop, and have the customer approve the session. No permanent access password is preconfigured.

Server: `43.129.43.226:21116`. Relay: `43.129.43.226:21117`.

Public server key: `yRydmq3bBjIqN4NkFZfrn0LesTj7y+nXiIq713hG7E8=`.

No VPN is required for RustDesk connections. SSH and existing AM.NET services remain separate.

## Updates

GitHub Actions checks the latest stable upstream RustDesk release daily at approximately 09:15 Asia/Singapore. If no AMDESK release exists for that version, the workflow checks out that release and builds Windows x64 with AMDESK branding and the VPS defaults. It publishes only after compilation and updater tests pass. Upstream prereleases and nightly builds are excluded. If upstream code changes break the branding patch or build, the workflow fails and leaves the last published AMDESK release available.

The launcher checks for a newer AMDESK release when opened, at most once per 24 hours. It uses HTTPS, restricts downloads to this repository, verifies the SHA-256 digest supplied by GitHub, checks the package identity and server preset, and extracts into a version-specific directory. A downloaded update becomes current on the **next launch**. The running remote session is not terminated. Offline or failed update checks leave the existing version usable. Keep using the AMDESK Desktop/Start Menu shortcut so the launcher performs these checks.

This is a per-user portable installation. The Windows service/system-wide installer is hidden to keep the launcher and update path consistent. Remote control of UAC/secure desktop is not promised by this portable build; unattended or elevated access requires separate setup and testing.

Builds are unsigned unless an AM.NET code-signing certificate is added later. The workflow does not disable Windows security protections.

## Source and license

RustDesk copyright notices and the AGPL-3.0 license are retained. Every release includes **AMDESK-source.zip**, containing the corresponding modified sources (including hbb_common, generated bridge sources, and the update launcher). AMDESK branding does not imply that this is an official RustDesk release. The branding patch is embedded in `.github/workflows/amdesk-windows.yml`; the original upstream tree in this fork is a reference snapshot.

## Changes and verification

The build changes app identity and server/key defaults in `libs/hbb_common/src/config.rs`; client presets, portable-mode policy, and upstream update suppression in `src/common.rs`; the fallback Windows title in `flutter/windows/runner/main.cpp`; version-resource display strings in `Runner.rc`; and app/tray icon resources. RustDesk protocol, approval flow, and remote-control implementation are retained. The launcher is new and manages only per-user packages, shortcuts, and the current-version pointer.

Checks include exact-match branding patch assertions, executable version verification, launcher compilation, release metadata parsing, checksum rejection, archive traversal rejection, VPS-identity rejection, and valid-package extraction. An interactive session between two real laptops remains a separate end-to-end check.
