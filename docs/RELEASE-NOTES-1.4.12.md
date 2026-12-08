# Portable Brave Updater 1.4.12

Incremental release on top of `1.4.11`.

## Highlights

- Fix release packaging: GitHub release now uploads `.zip`, `.7z`, bootstrap `.exe` and `SHA256SUMS.txt` as a consistent set.
- This restores self-repair/bootstrap for releases, because `--repair` downloads the `.zip` asset and verifies it against `SHA256SUMS.txt`.

## Validation

- CI build/release workflow must publish all four assets for this tag.
- Self-repair should be smoke-tested after the release is published (ZIP URL must not be 404).

## Notes

- Updater version is `1.4.12`.
- Launchers remain at `1.3.3.7`; `Launcher.7z` is unchanged.
- Self-update continues to use the `.7z` asset and `Bin\7zr.exe`.
- No code signing; self-update without hash verification. Repair downloads are verified against `SHA256SUMS.txt`.

## Package

- Portable Brave Updater `1.4.12`
- `Bin/7zr.exe`
- `Bin/Launcher/*.exe` (`1.3.3.7`)
- `README.md`, `LICENSE`, `THIRD-PARTY-NOTICES.txt`
- `update_and_close.bat`, `update_and_run_brave.bat`

## Release assets

- `Portable.Brave.Updater.v1.4.12.zip`
- `Portable.Brave.Updater.v1.4.12.7z`
- `Portable.Brave.Updater.v1.4.12.exe`
- `SHA256SUMS.txt`
