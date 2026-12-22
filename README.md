# NGA Fleet Tracker

A Windows x64 companion for World of Warships NA. Import historical battle reports, skip previously recorded matches and watch for new replays. Choose Clan Battles, Random Battles, Ranked, Brawls, Co-op or Special Events. Clan reports can update event attendance.

This repository covers the desktop app and installer. Uploads require an eligible account and a key from [NGA Fleet Command](https://nga.plajgames.com). The game and hosted service are separate. This independent project has no affiliation with Wargaming.

[MIT licence](LICENSE) | [Privacy](PRIVACY.md) | [Code signing policy](SIGNING.md) | [Third-party components](DEPENDENCIES.md) | [Security](SECURITY.md)

## Install and use

Version 2.1.0 is unsigned. Windows may warn about the download. Build from source below or use the signed-in profile menu on Fleet Command to download the Windows companion. Only game build 13699633 is supported. The hosted service requires approved membership.

The SHA-256 of the distributed 2.1.0 installer is `d4a293e2e92a824283551deb8306bce77ca90a26f82f38b9d53f2b1a5219a835`. Check it with Get-FileHash before running. Independently rebuilt installers can have different archive timestamps.

[Release notes](CHANGELOG.md) · [Code signing policy](SIGNING.md) · [Privacy policy](PRIVACY.md)

1. Exit any running copy. Run NGA-Fleet-Tracker-Setup.exe on 64-bit Windows with .NET Framework 4.8. Review the privacy text. Online transfers default to off. Leaving them off resets connection settings on upgrade and keeps import history.
2. Open the Start menu shortcut. Choose the game folder containing bin and replays. Only use trusted local game files.
3. Create a private upload key in Battle history and click Connect. Select modes and choose Import history or enable automatic uploads. Minimising keeps the watcher in the tray. Closing exits.
4. To uninstall, revoke the key with Disconnect on the site, exit the app, delete %LOCALAPPDATA%\NGA Fleet Tracker and remove the shortcut under shell:Programs. No administrator rights or startup service are required.

## Build and test

Use PowerShell 7.2 or newer on Windows x64, an x64 .NET SDK (8 or later) and the .NET Framework 4.8 targeting pack installed in the standard locations. Run from this repository's root.

~~~powershell
pwsh -NoProfile -File ./build.ps1 -Test
Get-FileHash ./out/NGA-Fleet-Tracker-Setup.exe
~~~

The build downloads a checksum-pinned tool archive from GitHub. For offline builds, prepopulate out/tools.zip with the verified archive in [Dependencies](DEPENDENCIES.md). The tests use simulated credentials, check that disabled transfers override saved automatic uploads, and read the installer payload without installing it. No game, private checkout or production login is required to build.

Submit changes by pull request. Exclude replays, credentials and generated files. Explain changes to data collection, signing, build inputs and network destinations. Include test results.

## Replay compatibility

Version 2.1.0 supports build 13699633. The local reader pairs raw results with an empty-configuration normalized report. Unsupported builds are skipped until their fields have been verified. After updating, use Import history to retry.
