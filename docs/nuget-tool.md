# NuGet tool packaging and release

## Package contract

- Package ID: `SpecWorks.RepoYak.Cli`
- Command: `repoyak`
- Installer: .NET SDK 10 or later
- Platforms: `win-x64`, `win-arm64`, `osx-x64`, and `osx-arm64`
- Deployment: self-contained, including ASP.NET Core and the SDK-bundled Copilot runtime

`dotnet pack` uses .NET 10's platform-specific tool packaging: one manifest NuGet package points
to four RID-specific packages of the same version. There is no platform-agnostic fallback: a
Windows Copilot runtime must not be selected on another OS. Keep every generated package in the
same feed. The .NET installer selects the matching implementation.

The SDK's version-pinned, checksum-verified build targets acquire and register Copilot assets
for each RID. Tool packaging preserves that publish layout, including hidden plugin marker files,
the consumer skill, MIT license, and specification linkset. Builds need NuGet.org and the SDK's
configured runtime download source; installed execution does not download a replacement runtime.

## Local build and verification

From the repository root in PowerShell:

```powershell
dotnet test .\RepoYak.sln -c Release
dotnet pack .\src\RepoYak.Api\RepoYak.Api.csproj -c Release `
  -p:Version=0.2.0-preview.8 --output .\artifacts\packages
.\scripts\verify-tool.ps1 -PackageDirectory .\artifacts\packages -Version 0.2.0-preview.8
```

The verification script checks the matching package's required assets, installs the manifest
into a disposable tool directory, and exercises `repoyak --version` and `--help`. It then
starts the installed Copilot runtime through the SDK and checks a RPC ping without running tools
or invoking a model for the ping. It also invokes `ask_user` directly through the SDK to verify
both user-input and structured elicitation callbacks without model inference.
It reproduces the standalone extension-initializer failure in an isolated experimental profile and
verifies that `RequestExtensions = false` avoids it. Create/resume flag serialization is additionally
checked by the fake-runtime service tests; the native check does not perform authenticated inference
or saved-session resume.
It uses isolated runtime state and disables logged-in
user authentication. It does not alter the real RepoYak host, registrations, or conversations.
It also launches the installed host on a temporary loopback port with a new registry, checks health
and catalog HTTP responses, and terminates that helper process.
It also checks same-user CLI registration, listing, removal, shutdown, and persistence after
restarting the host. A disposable non-Git folder is registered and two `/new-session` requests verify
physical session creation/rotation and the retained SQLite active reference after restart, with
experimental mode enabled in an isolated Copilot profile, without inference.
Temporary installation/state files are cleaned up.

On macOS, use a physical temporary directory: `/var` is a symlink to `/private/var`, and the
host deliberately rejects workspace paths through symlinks. From the repository root:

```bash
export TMPDIR="$(cd "${TMPDIR:-/tmp}" && pwd -P)/"
dotnet test RepoYak.sln -c Release
dotnet pack src/RepoYak.Api/RepoYak.Api.csproj -c Release \
  -p:Version=0.2.0-preview.8 --output artifacts/packages
pwsh -File scripts/verify-tool.ps1 \
  -PackageDirectory artifacts/packages -Version 0.2.0-preview.8
```

Use a native ARM64 SDK for `osx-arm64` or a native x64 SDK for `osx-x64`. The verifier checks
the installed Mac executable and shared-library names, plugin marker files, and executable
permissions before exercising the runtime and host. macOS `start` is foreground-only; use a
second terminal for management commands. No launch agent or system service is installed.

An optional `-RuntimeIdentifier` declares one of the four packages expected by the check.
Use a matching-architecture SDK: .NET 10's manifest selection can follow the installer architecture
even when `--arch` is supplied. For example, on Windows ARM64 with an x64 SDK installed:

```powershell
.\scripts\verify-tool.ps1 -PackageDirectory .\artifacts\packages -Version 0.2.0-preview.8 `
  -RuntimeIdentifier win-x64 -DotNetExecutable "C:\Program Files\dotnet\x64\dotnet.exe"
```

That x64 verification runs under Windows emulation; it is not a native x64 CI result.
NuGet.org remains available during local installation for the .NET installer's apphost package.
If that endpoint is unavailable, `-NuGetSource <approved-feed>` selects an alternative feed for
that dependency; the RepoYak packages still come from `-PackageDirectory`.

## Gated GitHub workflow

`.github/workflows/nuget-tool.yml` is manually dispatched with a required version and an optional
`publish` boolean, defaulting to false:

1. Test and pack all four implementations.
2. Install and verify packages on native Windows and macOS x64 and ARM64 runners.
3. Upload the five `.nupkg` files as the `nuget-tool` artifact.
4. Only when explicitly requested, enter the `nuget` environment and push RID packages first,
   then the manifest, to NuGet.org.

Packing runs on macOS to preserve Unix executable permissions in the Mac packages.
Windows packages are cross-built there and still require native Windows verification.

The workflow must be committed/pushed before it is available in Actions; preparing it locally is
not a completed CI or publication run. A failed smoke check blocks publishing. Partial publication
is possible if a later push fails; inspect NuGet before retrying. `--skip-duplicate` permits
retrying already-published versions but cannot replace immutable packages.

### One-time publisher setup

- Confirm access to the `SpecWorks.RepoYak.Cli` package ID and RID-suffixed IDs with the chosen
  NuGet.org account. Project affiliation does not establish NuGet prefix ownership.
- Create the repository's `nuget` environment with required reviewers and restrict allowed branches
  to the intended release branch. Repository plan/visibility may limit environment protection;
  confirm those controls are available rather than assuming they work.
- Configure environment secret `NUGET_API_KEY` with the smallest package push scope covering the
  five IDs. Never put its value in source, instructions, or command examples.
- Confirm the repository can run `windows-11-arm` hosted jobs; if unavailable, use an approved
  native Windows ARM64 runner rather than deleting the verification gate.
- Confirm native Mac x64 and ARM64 runners are available. Cross-compilation or Rosetta execution
  alone does not verify native support. Direct downloadable Mac distributions additionally need
  an appropriate signing/notarization strategy before public release.
- Review bundled dependencies' redistribution terms and private-source/metadata exposure before
  approving the first public package.

The workflow does not create feed credentials, change repository visibility, or publish from
tag pushes. Public package publication requires an explicit dispatch with `publish: true`.

## Updating an installed tool

After publication, stop the host before updating its installed files:

Preview.6 migrates persistent `history.db` files to schema version 2 for physical-session history.
Back up the stopped host's configuration and state directory before upgrading. Older versions
cannot read schema version 2; rollback requires the pre-upgrade backup and will lose any history
recorded after that backup. Saved registrations, agent IDs, and conversations are not renamed.

Source builds with daily rotation/memory synthesis migrate to schema version 3. Preview.6 cannot
read schema 3; back up stopped state before that future upgrade. These changes are not part of
the published Preview.6 package or the command below.

```powershell
repoyak stop
dotnet tool update --global SpecWorks.RepoYak.Cli --version 0.2.0-preview.8
```

`repoyak stop` shuts down the host and preserves registrations. Ctrl+C also stops a foreground
`start` process. `repoyak remove <id>` unregisters just that agent. NuGet-tool and self-contained executable installations share the
normal host state, so never run two instances on the same port/state directory.

## Migrating from RepoAgentHost

RepoYak uses a new package ID and command; `dotnet tool update` on the old package does not
perform the rename. The renamed package is not published by this source change. Once a
RepoYak version is available from your approved feed:

```powershell
rahcli stop
dotnet tool uninstall --global SpecWorks.RepoAgentHost.Cli
dotnet tool install --global SpecWorks.RepoYak.Cli --version <approved-version>
repoyak start
```

Use the same `--config` and `--port` options when stopping and restarting a configured host.
For a local feed, add `--add-source <package-directory>` to the install command and keep all
five matching packages together. If using standalone binaries, stop the old host and use the
new `repoyak` executable rather than uninstalling a .NET tool.

Saved registrations, catalog memberships, and Copilot session references remain in their
existing locations. The legacy `AgentDock` state directory, management pipe names,
catalog host `urn:agentdock:host:` identifiers, `REPOSITORY_AGENT_*`, and `REPOAGENT_*` environment variables
are intentionally unchanged. No `rahcli` alias is installed. The plugin/skill names also change
to `repoyak`/`repoyak-cli`; replace old consumer installations explicitly.

Agent catalog entries now use `urn:air:{hostId}.localhost:{agentId}` without a kind suffix,
replacing `urn:agentdock:{hostId}:agent:{agentId}`. Refresh cached catalogs and stored entry
references after upgrading. Registration IDs, card routes, and saved runtime sessions are unchanged.
