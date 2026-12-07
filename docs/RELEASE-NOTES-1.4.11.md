# Portable Brave Updater 1.4.11

Incremental release on top of `1.4.10`.

## Highlights

- Full package repair / bootstrap: if only `Portable Brave Updater.exe` is present, the updater can download the complete package, verify it against `SHA256SUMS.txt` and restore `Bin\7zr.exe`, all launchers and the support files.
- The GUI offers the repair when runtime files are missing. The CLI uses the new `--repair` option; without it, missing runtime files still exit with code `7`.
- New release assets: `Portable.Brave.Updater.v<version>.zip` (recommended for manual download), the existing `.7z` for self-update and backward compatibility, and a bootstrap `Portable.Brave.Updater.v<version>.exe`.
- ZIP extraction uses the built-in .NET `System.IO.Compression.ZipFile`, so no external tool is required for repair.
- Fix: generated `Update.cmd` uses `exit /b` (not `exit`) so a calling parent batch can continue.

## Validation

- Local build passed; `FileVersion` is `1.4.11`.
- Repair smoke tests passed: successful restore from a lone EXE, SHA256 mismatch abort, missing files without `--repair` (exit 7) and unavailable release (exit 1).
- A real update download and a real Brave launch remain manual tests.

## Notes

- Updater version is `1.4.11`.
- Launchers remain at `1.3.3.7`; `Launcher.7z` is unchanged.
- Self-update continues to use the `.7z` asset and `Bin\7zr.exe`.
- No code signing; self-update without hash verification. Repair downloads are verified against `SHA256SUMS.txt`.

## Package

- Portable Brave Updater `1.4.11`
- `Bin/7zr.exe`
- `Bin/Launcher/*.exe` (`1.3.3.7`)
- `README.md`, `LICENSE`, `THIRD-PARTY-NOTICES.txt`
- `update_and_close.bat`, `update_and_run_brave.bat`

## Release assets

- `Portable.Brave.Updater.v1.4.11.zip`
- `Portable.Brave.Updater.v1.4.11.7z`
- `Portable.Brave.Updater.v1.4.11.exe`
- `SHA256SUMS.txt`
