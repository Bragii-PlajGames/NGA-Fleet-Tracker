# Dependencies and redistribution review

The companion and installer use the [MIT licence](LICENSE). No game files or hosted service implementation ship with them.

| Component | Use and evidence |
| --- | --- |
| Windows and .NET Framework 4.8 | System-provided WinForms, networking, DPAPI and Windows Script Host for shortcut creation. Build tools include PowerShell, WPF and the .NET SDK. No runtime installer is bundled. |
| [Lucide](https://lucide.dev/license), lucide-react 1.93.0 | The anchor is drawn locally in NGA colours. [ISC and included Feather MIT notice](licenses/Lucide.txt) travel with the installer. |
| [WoWS Toolkit v1.1.5](https://github.com/landaire/wows-toolkit/releases/tag/v1.1.5) | ReplayShark by Lander Brandt, MIT. Extract only replayshark.exe, game_versions.toml, LICENSE (renamed ReplayShark-LICENSE.txt) and THIRD_PARTY_NOTICES.txt. Preserve the upstream reader unchanged and unsigned. Ask upstream about signed releases. |
| RawReader | Mappings based on build 13699633 with additional compatibility checks for newer builds. Two ReplayShark passes use raw results and an empty JSON configuration. No external version dataset is included or requested. |
| GitHub Actions | Checkout, artifact upload and SignPath submission pinned to commits in the workflows. Build infrastructure only. |

## SHA-256 pins

- [wows_toolkit_tools_v1.1.5_win64.zip](https://github.com/landaire/wows-toolkit/releases/download/v1.1.5/wows_toolkit_tools_v1.1.5_win64.zip) 744ff029376c7f7304338e8b6d90676e4b7c3a2979dfee9ed403f1779ef59d1b
- replayshark.exe c5c0ebfbd99647cdf01b246a1acea23e4a14128915e7cf418858097c4249f292

## Reader audit

The [inventory](licenses/reader.tsv) records 431 package versions in the declared ReplayShark build graph, including conditional and build dependencies. Run `python audit.py` after building to compare the pinned upstream build definitions with the shipped notices. The script retrieves public build files from GitHub. It is a development check and is never installed.

The inventory includes six CC0 encoding table/test packages and 19 Unicode License v3 entries. Their presence in the graph does not prove inclusion in the Windows executable. The toolkit-wide notices also cover resources for other applications. This review is not a binary SBOM or a determination of SignPath eligibility. Request Foundation guidance on the upstream reader and its notices, the separately installed game and the restricted hosted service. Preserve both the upstream licence and notices.
