# Code signing policy

No Foundation approval or signed release is claimed. The proposed provider is [SignPath.io](https://about.signpath.io) through [SignPath Foundation](https://signpath.org). Review the [terms](https://signpath.org/terms), [privacy policy](PRIVACY.md) and [third-party components](DEPENDENCIES.md).

## Project team

[Bragii-PlajGames](https://github.com/Bragii-PlajGames) is the maintainer, author, committer, reviewer and proposed signing approver. All external contributions require maintainer review. Every team member must use MFA for both GitHub and SignPath access. Review workflows, dependencies and all changes since the last approved release. Manually approve each request in SignPath after checking the origin, reviewed commit and artifact.

## Release process

1. Keep signing disabled until eligibility and configuration are confirmed. Protect main and the signpath-release environment. Allow only reviewed main builds. Install the [SignPath GitHub integration](https://docs.signpath.io/trusted-build-systems/github) for this repository only.
2. Restrict the trusted origin to this repository and release workflow. Configure two ZIP artifact configurations named tracker and setup. Match exactly NGA-Fleet-Tracker.exe and NGA-Fleet-Tracker-Setup.exe respectively. Enforce product NGA Fleet Tracker, the same product version on both files and the corresponding file descriptions. Sign only those first-party files. Never recursively sign installer resources.
3. Create environment secret SIGNPATH_API_TOKEN with submit-only privileges. Set SIGNPATH_ORGANIZATION_ID, SIGNPATH_PROJECT_SLUG and SIGNPATH_POLICY_SLUG as environment variables in GitHub's configuration variables section. Require manual approval in SignPath. Set repository variable SIGNPATH_ENABLED to true only after review.
4. Run Request release signatures from main. Approve the tracker, then the installer containing that signed tracker. The workflow verifies both signatures and saves a release candidate artifact for review. GitHub artifact visibility follows repository permissions. No release is published automatically.
5. Before release, independently check the publisher, timestamp, packaged tracker signature, reader checksum and privacy choices on a clean Windows machine. Publish the corresponding source tag, installer and SHA-256 checksum together. Link this policy and privacy policy on download pages and release notes.

For approved releases only, include the following acknowledgement on project and release pages.

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).
