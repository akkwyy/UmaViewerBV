# Contributing

This repository is a personal fork of [Yuweisha/UmaViewerBV](https://github.com/Yuweisha/UmaViewerBV). It is not the upstream project, and it does not relicense upstream code or bundled third-party assets.

## Branches

- `master` tracks the upstream project and should not receive fork-specific changes directly.
- `local/ios` contains the experimental iOS port. Open pull requests against this branch unless the change is specifically intended for upstream.
- Keep platform-specific changes isolated and preserve existing Windows and Android behavior.

## Reporting issues

Use the iOS issue template and include:

- The commit hash you tested.
- Unity editor version and the installed build-support modules.
- The exact build command or workflow run.
- The relevant error excerpt or crash report.
- Device model, iOS version, and whether the build was installed through TrollStore, LiveContainer, or another signer.

Do not paste tokens, passwords, Unity license data, signing certificates, keystores, proprietary databases, game resources, or complete IPAs into an issue.

## Pull requests

- Keep changes focused and explain the user-visible effect.
- Update the relevant Markdown documentation when build steps or limitations change.
- Do not add a new license file. Upstream licensing is unresolved and must not be invented here.
- Do not publish IPA files, game resources, `meta` databases, `master.mdb`, keys, or signing material.
- By submitting a contribution, you confirm that you have the right to provide it and that it can be distributed under the terms that already apply to the corresponding upstream or third-party code.

## Security

Do not disclose credentials or exploitable details in a public issue. First open a minimal issue without sensitive information and ask the maintainer for a private contact channel.