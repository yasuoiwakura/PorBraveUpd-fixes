# 08 - PortableApps.com Integration

Status: Phase 1 and the deployment helper implemented; Platform launch test pending
Last updated: 2026-11-09

## 1. Summary

BravePortable is currently a **non-PAF "Other App"** inside the PortableApps.com Platform. It is not in PortableApps.com Format (PAF).

The planned feature is deliberately small:

- keep the existing non-PAF folder layout
- do not build a wrapper executable
- do not convert to full PAF
- optionally support update-on-start through a `.pap.ini` file
- document the manual install/refresh steps for other users

The goal is a clean, low-maintenance integration without adding another process that fights with taskbar or app-running detection.

### 1.1 Implemented Phase 1 (2026-11-02)

The updater GUI now has a **PortableApps...** button. It opens a small settings dialog and can write:

- `App\AppInfo\appinfo.ini`
- `appicon*.ico` and `appicon*_*.png`
- `PortableAppsUpdate-stable-x64.bat` (update-then-start entry only)
- `PortableBraveUpdater.ini`

The generator overwrites `App\AppInfo`, the generated batch and the settings file directly. A backup of the previous files is optional via the unchecked dialog option "Backup der bisherigen Dateien (nicht empfohlen)"; legacy start batches are only included in that backup and not regenerated. Icons are generated from the high-resolution icons embedded in `Brave\Brave.exe` and the updater EXE, with the Brave logo as fallback. The ICO files contain 16, 24, 32, 48, 64, 128 and 256 pixel frames at 32-bit color; the PNG sidecars are 32-bit. No raster files need to be shipped in the package.

The dialog exposes three menu entries:

- `Portable Brave Updater` -> `Portable Brave Updater.exe` -> `Start1`, `Name1`
- `Brave` -> `Brave Launcher.exe` -> `Start2`, `Name2`
- `Brave (newest stable)` -> `PortableAppsUpdate-stable-x64.bat` -> `Start3`, `Name3`

The `Brave (newest ...)` name is derived from `Edition`; the current build is `stable:x64`, producing `Brave (newest stable)`.

`Start` is the main app entry. When the Brave entry is selected, `Start` uses the Brave launcher; otherwise the first selected entry is used. `Icons` equals the number of selected menu entries, and `appicon1..N` correspond to `Start1..N`.

With all three selected, `appicon` is Brave for the main entry, `appicon1` is the updater icon, `appicon2` is Brave, and `appicon3` is the selected update icon.

Per-entry descriptions avoid suggesting that the Brave entries have the updater version:

- `Brave` -> `DescriptionN=stable, x64`
- `Brave (newest stable)` -> `DescriptionN=Update Brave, then start Brave`

The updater entry has no extra description; its version display is the updater version.

The update entry icon is selectable in the dialog:

- `Updater icon`
- `Brave icon`

The choice is stored as `UpdateIcon=updater|brave` in `PortableBraveUpdater.ini`.

Background: `appinfo.ini` `Start` is treated as a plain path by the Platform. The PAF 3.9 spec forbids double quotes in `[Control]` fields, and command-line arguments are not supported. Unquoted `Start` values may contain spaces (revalidated against the PAF 3.9 spec and the live test on 2026-11-06; the earlier failure was caused by quotes and arguments, not spaces). Since 1.4.10 the argument-free entries point directly at the EXEs; only the update-then-start entry needs a batch to pass arguments. The earlier no-space batches are backed up and not regenerated.

Live deployment on 2026-11-02 uses the interim `1.33.7` build, withdrawn and released as `1.4.10`. The generated `appinfo.ini` has `PackageVersion=1.33.7.0` (regenerating with `1.4.10` yields `1.4.10`); `DisplayVersion` is intentionally omitted so the Platform does not show the updater version next to the Brave entries. `PackageVersion` remains for PAF/installer versioning. The ICO files were regenerated with 16, 24, 32, 48, 64, 128 and 256 pixel 32-bit frames. Backup before final 1.33.7 regeneration: `PortableApps-backup-20261106-104018-797`; previous EXE backup: `Portable Brave Updater.exe.bak-20261106-104018`. Current live settings: `IncludeUpdaterApp=true`, `IncludeLauncher=true`, `IncludeUpdater=true`, `UpdateIcon=updater`.

### 1.2 Earlier manual prototype

A minimal metadata-only PAF wrapper was created in the live folder:

```text
P:\PA\PortableApps\BravePortable\App\AppInfo\
```

It contains:

- `appinfo.ini`
- `appicon.ico`, `appicon1.ico`, `appicon2.ico`
- `appicon_16/32/75/128/256.png`
- `appicon1_16/32/75/128/256.png`
- `appicon2_16/32/75/128/256.png`

The earlier manual prototype exposed two Start entries:

- `Brave (Launcher)` -> `Brave Launcher.exe`
- `Brave (Update then Start)` -> a temporary `PortableAppsUpdate.bat`

The first attempt used quoted `Start` values with arguments. The Platform treated the quotes as part of the path and did not parse the arguments, so the entries failed with "Could not find". The prototype was corrected to:

- an unquoted launcher path for Start1
- a no-space batch file for Start2, because `appinfo.ini` `Start` does not support command-line arguments reliably

The temporary `PortableAppsUpdate.bat` was replaced by the app-generated `PortableAppsUpdate-stable-x64.bat`. The app also generates `PortableAppsStart-stable-x64.bat` for the launcher entry. The generated update batch calls:

```bat
"Portable Brave Updater.exe" --update=existing --launch-brave=stable:x64 --quit-after --log "%~dp0PortableAppsUpdate.log" -- %*
```

The batch itself was tested directly from the live folder: it detected the current Brave installation, launched `Brave Launcher.exe`, and exited with code 0. The Platform entry test is still pending.

If the Platform also rejects the batch as a Start target, the fallback is a no-space EXE shim or the non-PAF `.pap.ini` route.

## 2. Initial local state (before Phase 1)

Inspection findings from `P:\PA\PortableApps\BravePortable` before the integration:

- No `App\AppInfo\appinfo.ini`
- No `App\AppInfo\appicon.ico` or `appicon_*.png`
- No `App\AppInfo\Launcher\*.ini`
- No `Data\`, `Other\` or `help.html`
- No root `BravePortable.exe`
- Root executables exist:
  - `Brave Launcher.exe` (v1.3.3.7)
  - `Portable Brave Updater.exe` (v1.3.3.37)
  - `Portable Brave Updater.exe.org` (v1.3.0.0 legacy copy)
- Browser payload: `Brave\Brave.exe` (v156.1.98.63)
- Version folder: `Brave\156.1.98.63\`
- Version record: `Brave\updates\Version.log` = `156.1.98.63|Stable|x64`
- Profile: `profile\`, referenced by `Brave\Profile.txt` = `--user-data-dir="profile"`

The PortableApps.com Platform menu configuration contains residual Brave records:

```ini
[AppsFavorite]
braveportable\brave-portable.exe=1
braveportable\brave launcher.exe=1

[TimesRun]
braveportable\brave launcher.exe=121
```

These are per-executable menu statistics, **not** PAF app registration. `brave-portable.exe` does not exist; the entry is stale.

Conclusion: the Platform currently recognizes BravePortable as an "Other App" through root-level EXEs. No PAF metadata or icon is present.

## 3. Official PortableApps.com behavior

Relevant official rules:

- PAF apps are discovered through `App\AppInfo\appinfo.ini`.
- The Platform reads at least `Name`, `AppID` and `Start` from that file.
- The Platform menu icon for PAF apps is `App\AppInfo\appicon_16.png`.
- Non-PAF "Other Apps" are discovered through EXEs in the **first-level app folder only**.
- The Platform does **not** recursively scan subdirectories for non-PAF apps.
- The Platform does **not** treat `.lnk` shortcuts as apps.
- Manually added apps require **Apps > Refresh App Icons** or a Platform restart.
- There is no documented external CLI/API to trigger that refresh.
- A custom `AppID` that is not in the PortableApps.com App Store is **not** updated by the Platform updater.

Sources:

- PAF 3.9: https://portableapps.com/development/portableapps.com_format
- appinfo.ini: https://portableapps.com/manuals/PortableApps.comLauncher/ref/paf/appinfo.html
- Adding Other Apps: https://portableapps.com/support/platform#addingotherapps
- Root-only EXE scanning: https://portableapps.com/node/71581
- No external refresh: https://portableapps.com/node/57529

## 4. Can Brave update itself in this layout?

No reliable self-update was found in this portable extraction.

Inspection of `Brave\` and `Brave\156.1.98.63\` found:

- no `BraveUpdate.exe` or `BraveSoftwareUpdate.exe`
- no Omaha/GoogleUpdate components
- no Brave/Google update services
- no Brave/Google scheduled tasks
- no update-related strings in `Brave.exe`

Normal Brave installations use a separate updater component. This portable package does not include or register it. The custom Portable Brave Updater is therefore the intended update path.

## 5. Options considered

| Option | Description | Assessment |
|---|---|---|
| A. Other App + `Brave Launcher.exe` | Keep current non-PAF layout; Platform launches the existing Brave launcher | Simplest; recommended default |
| B. Other App + updater + `.pap.ini` | Platform launches `Portable Brave Updater.exe` with update/launch parameters | Optional update-on-start; no wrapper; recommended as optional mode |
| C. Metadata-only PAF | Add `App\AppInfo\appinfo.ini` and icons in place, keep binaries/data in root | Cosmetic only; not PAF-compliant; not planned |
| D. Full PAF | Move binaries to `App\`, profile to `Data\`, add root launcher, help, metadata | Not planned; conflicts with updater path layout |
| E. Wrapper `BravePortable.exe` | Extra executable that updates then starts Brave | Rejected; taskbar/process-tracking complexity |

## 6. Planned feature

### 6.1 Goal

Provide a documented, low-risk PortableApps.com integration for BravePortable without PAF conversion and without a wrapper executable.

### 6.2 Default mode

- The user copies the BravePortable folder to `P:\PA\PortableApps\BravePortable`.
- The Platform detects the root `Brave Launcher.exe` as an Other App after refresh/restart.
- No `.ini` or `.ico` is required for this basic recognition.
- `Brave Launcher.exe` remains the default Platform entry.
- The updater remains available as a separate root executable.

### 6.3 Optional update-on-start mode

Add next to `Portable Brave Updater.exe`:

```text
Portable Brave Updater.exe.pap.ini
```

Content:

```ini
[PortableApps.comPlatform]
Parameters=--update=existing --launch-brave --quit-after
```

For multiple installed editions, use an explicit edition:

```ini
[PortableApps.comPlatform]
Parameters=--update=existing --launch-brave=stable:x64 --quit-after
```

Encoding must be ANSI or UTF-16 LE with BOM.

Result:

1. The Platform starts the updater.
2. The updater updates installed Brave editions.
3. The updater starts Brave.
4. The updater exits; Brave continues running.

Known limitation: the Platform sees the updater process as ended. It does not track the child Brave process. This is already true for the current `Brave Launcher.exe`, which also exits after starting Brave.

### 6.4 Duplicate menu entries

Because both `Brave Launcher.exe` and `Portable Brave Updater.exe` are root EXEs, the Platform may show two entries.

Planned handling:

- keep both files on disk
- hide the unwanted entry in the Platform menu if desired
- do not remove `Brave Launcher.exe`; the updater uses it for single-folder launches

### 6.5 Deployment helper (implemented)

The PortableApps dialog and the CLI can copy the updater files into a detected
PortableApps installation. This is a deliberate semi-automatic step, not an
automatic action at startup.

Detection order:

1. Running `PortableAppsPlatform.exe`; the Apps folder is the parent of
   `PortableApps.com`.
2. Running `Start.exe` with PortableApps.com version information; the portable
   root is the EXE folder and the Apps folder is `<root>\PortableApps`.
3. An explicit path: `--portableapps-dir` or `--portableapps-start-exe`.
4. `%USERPROFILE%\PortableApps` and the current folder as read-only fallbacks.

No drive scan is performed. If multiple installations are running, the user
must select `Start.exe` or pass an explicit path.

Copy policy:

- Source is the folder that contains the running updater.
- Target is `<Apps>\<TargetName>`, default `BravePortable`.
- Copied: `Portable Brave Updater.exe`, its config, `Bin\7zr.exe`,
  `Bin\Launcher\*.exe`, README, LICENSE, third-party notice and the batch
  helpers.
- Never copied or deleted: `Brave\`, `profile\`, `App\`, `Brave Launcher.exe`,
  `PortableBraveUpdater.ini`, generated batches, logs and backups.
- Existing updater files are compared by size, timestamp and SHA256; unchanged
  files are skipped.
- Files are written through temporary files to avoid half-written targets.
- A running updater in the target and locked target files are detected before
  copying.

After copying, the existing metadata generator writes `App\AppInfo\appinfo.ini`,
icons, the optional update batch and `PortableBraveUpdater.ini` in the target.
Existing target settings are reused when present. The generator is not
duplicated; the deployment helper calls the same code as the normal dialog.

The PortableApps Platform still has to refresh its app list manually:
`Apps > Refresh App Icons` or a Platform restart.

CLI:

```text
Portable Brave Updater.exe --portableapps-install
Portable Brave Updater.exe --portableapps-install --portableapps-target BravePortable
Portable Brave Updater.exe --portableapps-install --portableapps-dir P:\PA\PortableApps
Portable Brave Updater.exe --portableapps-install --portableapps-start-exe P:\PA\Start.exe
```

`--dry-run` prints the copy plan without changing files. Missing or ambiguous
PortableApps locations use exit code 8.

The older planned `tools\Deploy-BravePortable.ps1` helper is not needed; the
function lives in the updater so the GUI and CLI share the same implementation.

### 6.6 Acceptance criteria

- BravePortable remains a non-PAF app.
- No wrapper executable is added.
- Copying the folder and refreshing the Platform shows the app.
- No `.ini`/`.ico` is required for basic Other App recognition.
- Optional `.pap.ini` starts the updater with the documented parameters and launches Brave.
- `profile\` and `Brave\` are not moved or modified by the integration.
- The Platform is not modified programmatically.
- Documentation explains that the Platform does not auto-update custom `AppID`s.
- Deployment copies only updater-owned files and preserves `Brave\`, `profile\` and `App\AppInfo`.
- Deployment never runs automatically at updater startup.
- Missing or ambiguous PortableApps locations do not cause writes.

### 6.7 Non-goals

- Full PAF conversion
- PortableApps.com App Store publication
- Platform-managed updates for a custom AppID
- Platform backup of `profile\`
- Wrapper executable
- Automatic Platform refresh

## 7. Rejected alternatives

### 7.1 Wrapper executable

Rejected because:

- A persistent wrapper adds a second process and can interfere with taskbar behavior.
- A wrapper that exits makes the Platform believe the app has closed.
- The Platform does not track the child Brave process for non-PAF apps.
- The existing `Brave Launcher.exe` already exits after starting Brave, so a wrapper does not solve process tracking.
- A clean solution would require PAF plus the PortableApps.com Launcher (`WaitForProgram`), which conflicts with the current updater layout.

### 7.2 Metadata-only PAF

Rejected for now because:

- It is cosmetic: the Platform would read `appinfo.ini` and show a name/icon.
- It is not PAF-compliant: binaries are outside `App\` and data is outside `Data\`.
- It creates false expectations about Platform backup and Platform updates.
- It adds maintenance without solving updates.

### 7.3 Full PAF

Rejected for now because:

- `Brave\` would need to move under `App\`.
- `profile\` (about 5.66 GiB) would need to move under `Data\`.
- The updater expects `Brave\`, `Bin\` and `profile\` relative to the app root.
- Moving the layout would require updater path changes or junctions.
- The Platform would still not update a custom `AppID`.
- The effort and risk are disproportionate for a small launcher.

## 8. Learned insights

- The current Platform recognition is based on root-level EXEs, not `appinfo.ini`.
- No `.ini` or `.ico` was required for the current non-PAF recognition.
- The Brave entries in `PortableAppsMenu.ini` are historical favorites/run statistics, not app registration.
- The Platform scans only the first level for non-PAF apps and ignores `.lnk` files.
- A custom `AppID` does not receive Platform App Store updates.
- PAF only provides app-data backup when data is under `Data\`.
- The Platform refresh cannot be triggered externally in a documented way.
- Brave in this portable extraction has no updater components and cannot reliably update itself.
- The custom updater is required for Brave updates in this layout.
- PAF would mainly be a one-time installation/menu helper for other users, not an update mechanism.
- A wrapper executable is not worth the taskbar/process-tracking complexity.
- `appinfo.ini` `Start` is treated as a plain path; the PAF 3.9 spec forbids double quotes in `[Control]` fields and arguments are not supported. Unquoted values with spaces work; a batch/shim is only needed to pass arguments.
- The official `.pap.ini` parameter mechanism is the reliable way to pass arguments to a non-PAF app, but it cannot select between two Start entries.
- The running `PortableAppsPlatform.exe` process is a reliable source for the installation path; `Start.exe` is only a fallback and must be validated through its version information.
- Deployment should copy only updater-owned files and reuse the existing metadata generator; copying `Brave\` or `profile\` is unnecessary and risky.

## 9. Open decisions

1. Should the default Platform entry be `Brave Launcher.exe` (fast start) or `Portable Brave Updater.exe` (update-on-start)?
2. Should the optional `.pap.ini` be included by default in the package or only documented?
3. Should duplicate Platform entries be hidden manually, or should the launcher file be moved later with updater changes?
4. ~~Should the deployment helper be implemented now or only documented?~~ Implemented as a GUI/CLI deployment helper; see 6.5.
5. Should a full PAF build and multi-launcher adapters be pursued later? See `09-PAF-FUTURE.md`.

## 10. References

- PortableApps.com Format 3.9: https://portableapps.com/development/portableapps.com_format
- PAF appinfo.ini: https://portableapps.com/manuals/PortableApps.comLauncher/ref/paf/appinfo.html
- PAF layout: https://portableapps.com/manuals/PortableApps.comLauncher/ref/paf/layout.html
- Adding Other Apps: https://portableapps.com/support/platform#addingotherapps
- Root-only EXE scanning: https://portableapps.com/node/71581
- No external Platform refresh: https://portableapps.com/node/57529
- PortableApps.com Platform support: https://portableapps.com/support/platform
