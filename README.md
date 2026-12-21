# NGA Fleet Tracker

A Windows x64 companion for World of Warships NA. Import historical battle reports, skip previously recorded matches and watch for new replays. Choose Clan Battles, Random Battles, Ranked, Brawls, Co-op or Special Events. Clan reports can update event attendance.

This repository covers the desktop app and installer. Uploads require an eligible account and a key from [NGA Fleet Command](https://nga.plajgames.com). The game and hosted service are separate. This independent project has no affiliation with Wargaming.

[MIT licence](LICENSE) | [Privacy](PRIVACY.md) | [Code signing policy](SIGNING.md) | [Third-party components](DEPENDENCIES.md) | [Security](SECURITY.md)

## Install and use

Version 2.0.2 is an unsigned release candidate. Build it below or look under GitHub Releases once published. Check the release checksum with Get-FileHash before running the installer. Windows may warn about unsigned downloads.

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
