# Dependencies and redistribution review

The companion and installer use the [MIT licence](LICENSE). No game files or hosted service implementation ship with them.

| Component | Use and evidence |
| --- | --- |
| Windows and .NET Framework 4.8 | System-provided WinForms, networking, DPAPI and Windows Script Host for shortcut creation. Build tools include PowerShell, WPF and the .NET SDK. No runtime installer is bundled. |
| [Lucide](https://lucide.dev/license), lucide-react 1.93.0 | The anchor is drawn locally in NGA colours. [ISC and included Feather MIT notice](licenses/Lucide.txt) travel with the installer. |
| [WoWS Toolkit v1.1.5](https://github.com/landaire/wows-toolkit/releases/tag/v1.1.5) | ReplayShark by Lander Brandt, MIT. Extract only replayshark.exe, game_versions.toml, LICENSE (renamed ReplayShark-LICENSE.txt) and THIRD_PARTY_NOTICES.txt. Preserve the upstream reader unchanged and unsigned. Ask upstream about signed releases. |
| [wows-constants](https://github.com/padtrack/wows-constants) | Runtime JSON by game build, cached locally. No explicit licence located. No dataset included. Confirm permission and provenance before relying on it for an approved release. |
| GitHub Actions | Checkout, artifact upload and SignPath submission pinned to commits in the workflows. Build infrastructure only. |

## SHA-256 pins

- [wows_toolkit_tools_v1.1.5_win64.zip](https://github.com/landaire/wows-toolkit/releases/download/v1.1.5/wows_toolkit_tools_v1.1.5_win64.zip) 744ff029376c7f7304338e8b6d90676e4b7c3a2979dfee9ed403f1779ef59d1b
- replayshark.exe c5c0ebfbd99647cdf01b246a1acea23e4a14128915e7cf418858097c4249f292

## Open review items

The upstream notices cover the toolkit as a whole. They include permissive code licences and separate font, artwork and public-domain terms including OFL, Bitstream Vera, CC BY, CC0 and SQLite's blessing. Those notices alone cannot establish which assets or dependencies are inside this particular executable. Obtain a reader-specific dependency inventory or review a corresponding source build before claiming full compliance. Ask the Foundation about the bundled reader, external version data, separately installed game and reliance on a restricted online service. A matching hash establishes file identity only.
