# Releasing Chatlet

Everywhere loads a managed `net11.0` entry marked `universal` in `mod.json`. The host supplies the native libraries. All three desktop platforms use the same `posyra.chatlet-X.Y.Z.zip`. Each release also has a small text file containing its SHA-256 checksum.

## Verify a download

Download both files from the [same release](https://github.com/Posyra/chatlet/releases) to one folder. Replace the example version with the one you downloaded. Import only the ZIP in **Mods → … → Import package (.zip)**.

On macOS or Linux, run the following in that folder.

```sh
shasum -a 256 -c posyra.chatlet-1.0.0.zip.sha256
```

On Windows, use PowerShell.

```powershell
$zip = 'posyra.chatlet-1.0.0.zip'
$expected = (Get-Content -LiteralPath "$zip.sha256" -Raw).Split(' ')[0]
if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $expected) { throw 'Checksum mismatch' }
```

To check the origin of the ZIP, use the [GitHub CLI](https://cli.github.com/) with the repository and workflow identity. Each release includes a ready-to-run command with `--source-digest` set to the tested commit. Use it to verify the exact revision as well.

```sh
gh attestation verify posyra.chatlet-1.0.0.zip --repo Posyra/chatlet --signer-workflow Posyra/chatlet/.github/workflows/release.yml --source-ref refs/heads/main --deny-self-hosted-runners
```

## Prepare a version commit

Start on `main` with the changes to ship already committed. Use Python 3.10 or newer, Git and .NET 11. The scripts use the Python standard library. Fetch the tags and check that your branch includes `origin/main` before generating the changelog.

```sh
git fetch origin --tags
git status --short --branch
git merge-base --is-ancestor origin/main HEAD
python3 -m build.version bump patch
git diff -- Chatlet.csproj CHANGELOG.md
```

`patch`, `minor`, `major` and a higher `X.Y.Z` are supported. The script reads the single `<Version>` in `Chatlet.csproj` and groups commit subjects since the highest preceding stable tag merged into `HEAD`. Release commits are omitted. Review the generated entry, especially any upgrade steps or breaking changes. For a curated entry, pass `--notes PATH` to `bump` and use headings at level three or deeper. The script supplies the version heading and the date in UTC+8.

```sh
python3 -m unittest discover -s tests/automation -v
python3 -m build.ci
git diff --check
git add -- Chatlet.csproj CHANGELOG.md
git diff --cached --check
git diff --cached
```

Check that only those two files are staged. Use the actual new version in the commit message. Push once per version. The workflow creates the tag at the pushed commit after all checks pass.

```sh
git commit -m '🚀 deploy(release): 发布浮语 vX.Y.Z'
git push origin main
```

## What the workflow checks

- [Pull requests and pushes to main](../.github/workflows/release.yml) test the tools, compile the mod and run the isolated Everywhere test suite. The Linux x64 runner packages one ZIP, normalizes entry order and timestamps, and verifies its manifest, resources and source revision. Windows x64 and macOS arm64 load the same bytes and run their own host checks. All three jobs verify the [pinned Framelet and Context Insight packages](../tests/fixtures/companions.json) and load them alongside the release candidate. Windows runs the joint checks in English. Linux and macOS run them in Simplified Chinese. No personal chat database or local mod settings are required.
- The official host archives and their SHA-256 values are pinned together in [build/ci.py](../build/ci.py). Update them together when changing the baseline. `python3 -m build.ci --host /path/to/host-directory` uses a local installation. `--archive PATH` checks an already downloaded official archive against its pinned digest. A successful local build can preview the release with `python3 -m build.publish` at the same commit.
- A version increase on the upstream `main` branch enables the publishing job. The comparison covers the entire push. Pull requests, forks, forced pushes and ordinary edits cannot trigger automatic publication. Only the Linux build job can request OIDC and publish attestations. It uses the [official registry’s build provenance workflow](https://github.com/Sylinko/everywhere-mod-registry/blob/main/docs/autoupdate-and-provenance.md) with `actions/attest-build-provenance` v4 pinned to a commit. The action signs the normalized release ZIP before upload. This workflow does not create container storage records. The publishing job has read-only attestation access and verifies the remote record against the exact file, repository, workflow, branch and commit. No personal token is needed.
- Every platform runs the SDK's `build-index` on the actual package in a temporary directory. The format-2 check covers the external icon, localized guides, stable channel, host range, file length and SHA-256. This does not submit an entry to the [official registry](https://github.com/Sylinko/everywhere-mod-registry).
- The job verifies the artifact again and checks GitHub's build provenance against the workflow, source branch and commit. It prepares a draft with the matching changelog section, falling back to grouped commits when necessary. Both uploaded file sizes and digests must match before publication. The final step fetches both public links without authentication and compares the downloads byte for byte.

## Recover from a failed run

Inspect the [workflow run](https://github.com/Posyra/chatlet/actions/workflows/release.yml) first. Retry transient failures on that run. If the candidate has expired, rerun all jobs. A matching draft can resume an interrupted upload. An already published tag with identical files is left untouched. Conflicting tags, changed drafts or unexpected assets require review.

If a fix has landed on `main` and the version is still unpublished, use **Run workflow** on `main` and enable **Publish the tested version on main after a failed release**. The default is test only. The manual run still requires all three host checks. Use a new version to correct a public release.

## Native window and upgrade checks

`./proof.sh --integration --bundle` checks the test host, the packaged gallery and the platform executable in a temporary profile. Set `CHATLET_PROOF_PACKAGE` to point the suite at the exact public ZIP. `./proof.sh --companions` also verifies both companion hashes, starts them together, drives Framelet and the Context Insight drawer, then checks hot deactivation. Pass `--english` to run the second language. The suite exercises live composer contributions, restoration of a closed tab, history paste with a selection and capture to the current draft. It also opens all three native launchers, attaches a color at minimum width and follows a two-turn subagent through the bubble’s inspector. Each package is removed in turn while the native start page is open. Saved attachments are then reloaded from SQLite and compared with the offline request. It also renders `proof-out/framelet-actions*.png` for the bilingual guides. These checks use a synthetic image, virtual pickers and an offline transport.

`./proof.sh --native-window` runs in a separate process on macOS or Windows. On Linux, use `xvfb-run -a env CHATLET_TEST_XVFB=isolated ./proof.sh --native-window`. The probe opens transparent, non-activating windows, tests reversal and checks the native client area after folding. It never samples the physical display. This complements manual testing with physical monitors, system input methods and different Wayland compositors.

On macOS, run `./proof.sh --mac-frames` and `CHATLET_PROBE_LEFT=1 ./proof.sh --mac-frames` to exercise both bottom corners under UI load. The probe samples only its own synthetic window by Quartz window ID. It checks the visual transform at every native move, intermediate bounds and blank frames, then closes and reopens the sheet to check for stale content. No screenshots are saved. Set `CHATLET_PROBE_CYCLES=20` for a longer run.

To exercise an update, supply the verified older archive in `CHATLET_UPGRADE_PACKAGE` and run `./proof.sh --bundle` on the newer checkout. The disposable host sets a non-default shortcut, opacity, pin, placement preference and a future field. It then checks the real upgrade, settings flush, deactivation, reactivation and removal. Never point these tests at a personal data folder.

## Repository settings

The public source repository is [Posyra/chatlet](https://github.com/Posyra/chatlet). Keep `main` as its default branch and `everywhere-mod` among its topics. The host baseline, optional dependency IDs and bilingual entry metadata live in [Chatlet.csproj](../Chatlet.csproj). The package contains a standalone SVG, LICENSE, NOTICE, local guides and example images. Keep videos and test fixtures out of the ZIP. The [official registry](https://github.com/Sylinko/everywhere-mod-registry) handles inclusion separately from the release workflow.

## Distribution after a release

The [independent author source](https://github.com/Posyra/chatlet/tree/mod-source) lives on the isolated `mod-source` branch. Its stable [index](https://raw.githubusercontent.com/Posyra/chatlet/mod-source/index.json) serves the install and subscription badges. Only packages downloaded from verified public releases belong there. The signing key stays outside Git. Follow the maintenance steps on that branch after publishing any of the three companion mods.

Submit a separate [registry PR](https://github.com/Sylinko/everywhere-mod-registry) for each published mod. Keep the immutable release URL and the verified digest. Include the GitHub build attestation and preserve safe prior versions. A released ZIP or a signed independent index does not imply official listing.

## Investigate a retained window

The integration test deliberately holds the native transcript scroller while disabling a live bubble. This catches desktop themes that remember a scrollbar through shared grid definitions. The mod must release the host editor and its own window even when the detached scroller survives.

If that assertion fails on a development machine, `CHATLET_TEST_UI_GRAPH=failure ./proof.sh --integration` runs an opt-in [fixture diagnostic](../tests/retention/report.py). `CHATLET_TEST_UI_GRAPH=active` shows a baseline while the bubble is open. The tool installs a fixed version of `dotnet-gcdump` into a temporary directory and reads the managed object graph of the calling test fixture. It prints retaining type names only. The temporary graph is removed when the script exits. Neither the mod nor regular CI enables diagnostics.
