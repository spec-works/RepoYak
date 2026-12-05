---
type: SpecWorks Release
title: SpecWorks.RepoYak.Cli 0.2.0-preview.5
description: Verified historical manifest-package publication with reconstructed change
  membership.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.5/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: published
  version: 0.2.0-preview.5
  components:
  - SpecWorks.RepoYak.Cli
  changes:
  - milestones/0.2.0-preview.5/changelog/change-05a2486b-da16-4bd3-abeb-32d0542c3b7d
  - milestones/0.2.0-preview.5/changelog/change-223d5939-d463-472a-94d9-e95bdafe152f
  - milestones/0.2.0-preview.5/changelog/change-7331956e-8cf5-4529-b928-b75332e4730c
  - milestones/0.2.0-preview.5/changelog/change-aecaff9c-3fa9-4eda-bfd8-bd4ef20bfee4
  repository: https://github.com/spec-works/RepoYak
  commit: 9c1ea753f714f9b222e4f2389536d8ae0238c283
  published_at: '2026-11-27T22:03:20.987+00:00'
  publication:
  - https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoyak.cli/0.2.0-preview.5.json
  - https://www.nuget.org/packages/SpecWorks.RepoYak.Cli/0.2.0-preview.5
  - https://github.com/spec-works/RepoYak/releases/tag/v0.2.0-preview.5
  relations:
  - relation: includes
    target: milestones/0.2.0-preview.5/changelog/change-05a2486b-da16-4bd3-abeb-32d0542c3b7d
  - relation: includes
    target: milestones/0.2.0-preview.5/changelog/change-223d5939-d463-472a-94d9-e95bdafe152f
  - relation: includes
    target: milestones/0.2.0-preview.5/changelog/change-7331956e-8cf5-4529-b928-b75332e4730c
  - relation: includes
    target: milestones/0.2.0-preview.5/changelog/change-aecaff9c-3fa9-4eda-bfd8-bd4ef20bfee4
  - relation: supersedes
    target: milestones/0.2.0-preview.4/release
  artifacts:
  - package: SpecWorks.RepoYak.Cli@0.2.0-preview.5
    url: https://api.nuget.org/v3-flatcontainer/specworks.repoyak.cli/0.2.0-preview.5/specworks.repoyak.cli.0.2.0-preview.5.nupkg
    repository: https://github.com/spec-works/RepoYak
    commit: 9c1ea753f714f9b222e4f2389536d8ae0238c283
  tag: v0.2.0-preview.5
---

# Summary

Published `SpecWorks.RepoYak.Cli` version `0.2.0-preview.5`, verified through official NuGet metadata and the package manifest source identity. Publication time below is the manifest package publication, not an inferred tag/commit time or a coordinated all-RID completion time.

# Included changes

- [AI Catalog library and AIR identifiers](changelog/change-05a2486b-da16-4bd3-abeb-32d0542c3b7d.md).
- [Local MCP sign-in, interactive input and non-Git workspaces](changelog/change-223d5939-d463-472a-94d9-e95bdafe152f.md).
- [Disable unsupported standalone extension startup](changelog/change-7331956e-8cf5-4529-b928-b75332e4730c.md).
- [Durable task history with explicit volatile opt-out](changelog/change-aecaff9c-3fa9-4eda-bfd8-bd4ef20bfee4.md).

Membership records the meaningful changes introduced by this publication step, not every inherited feature in its source snapshot. It is the authoritative membership for this reconstructed changelog.

# Compatibility and migration

Task persistence introduces SQLite schema 1 with an explicit volatile opt-out. The extension-startup mitigation sets RequestExtensions=false; it is not the later approved-extension provider proposal. Existing sessions need not be reset for that fix. Daily mode remains reserved and date-based model recall/physical-session registry are not included.

# Publication and source evidence

- Manifest published: `2026-11-27T22:03:20.987+00:00`.
- [NuGet registration evidence](https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoyak.cli/0.2.0-preview.5.json).
- [Versioned package](https://api.nuget.org/v3-flatcontainer/specworks.repoyak.cli/0.2.0-preview.5/specworks.repoyak.cli.0.2.0-preview.5.nupkg).
- [Immutable source commit 9c1ea753f714f9b222e4f2389536d8ae0238c283](https://github.com/spec-works/RepoYak/commit/9c1ea753f714f9b222e4f2389536d8ae0238c283).
- Package manifest repository: `https://github.com/spec-works/RepoYak`; commit: `9c1ea753f714f9b222e4f2389536d8ae0238c283`. The older repository URL is the same renamed project; local Git resolves the source identity.
- Each included implementation commit was verified as an ancestor of this release commit. Source/diff inspection found the recorded behavior; no historical runtime/native test rerun is claimed.
- RID package assets, historical installations and package digests are not independently validated by this reconstruction.
- [GitHub release](https://github.com/spec-works/RepoYak/releases/tag/v0.2.0-preview.5) published at `2026-11-27T22:05:22Z`; this is a distinct event from NuGet publication.

# Original GitHub release notes

The following is captured upstream publication text, including attributed verification claims, not newly executed instructions or tests.

````markdown
## Fixes and changes

- Fix standalone Copilot extension initialization on session creation and resume by explicitly setting `RequestExtensions = false`. This addresses the `extensionSdkPath is required when standalone extensions are requested` failure reported with Preview.4.
- Upgrade the AI Catalog library to 0.7.0 and use compatible `urn:air:{hostId}.localhost:{agentId}` agent identifiers without an `:a2a` suffix.
- Support non-Git local workspaces, interactive user input/elicitation, and local MCP authentication.
- Persist task history by default in SQLite, with `--no-persistent-tasks` to opt out. Session policy settings are reserved; requested daily mode still runs as single-session mode until daily compaction is implemented.

The pending physical-session registry, date-based recall tools, and daily memory synthesis are not included in this release.

## Verification

134 tests passed. All four native package checks passed: Windows x64/ARM64 and macOS x64/ARM64. Native verification reproduces the standalone extension-initializer failure and confirms that disabling extensions avoids it, without authenticated inference; it does not exercise saved-session resume.

## Upgrade

Stop the host with its existing config/port before updating installed binaries. Preserve registrations and conversation state; a conversation reset is not required for this fix.

```powershell
dotnet tool update --global SpecWorks.RepoYak.Cli --version 0.2.0-preview.5
```

Restart with the same config and port. Updating only the old Preview.4 process without replacing its binaries will not apply the fix.

Install the manifest package `SpecWorks.RepoYak.Cli`, not a RID-suffixed package. All five matching packages are also attached for local-feed installation.
````

# Relationships

Part: [RepoYak](../../part.md).

Supersedes [0.2.0-preview.4](../0.2.0-preview.4/release.md) on the same package line.

Milestone: [0.2.0-preview.5](milestone.md).
