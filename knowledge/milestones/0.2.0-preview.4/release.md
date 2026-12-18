---
type: SpecWorks Release
title: SpecWorks.RepoYak.Cli 0.2.0-preview.4
description: Verified historical manifest-package publication with reconstructed change
  membership.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.4/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: published
  version: 0.2.0-preview.4
  components:
  - SpecWorks.RepoYak.Cli
  changes:
  - milestones/0.2.0-preview.4/changelog/change-bc46fc60-e592-454a-b537-0a7f994bad48
  - milestones/0.2.0-preview.4/changelog/change-8ea01aa5-5053-4989-87f2-ea350289a1b3
  - milestones/0.2.0-preview.4/changelog/change-956ec9ee-91ed-4d15-be28-aa470c9abcd1
  repository: https://github.com/spec-works/RepoYak
  commit: 80b3460089a7d0641e4405eb00d704f0ccbbe861
  published_at: '2026-11-09T02:17:28.617+00:00'
  publication:
  - https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoyak.cli/0.2.0-preview.4.json
  - https://www.nuget.org/packages/SpecWorks.RepoYak.Cli/0.2.0-preview.4
  relations:
  - relation: includes
    target: milestones/0.2.0-preview.4/changelog/change-bc46fc60-e592-454a-b537-0a7f994bad48
  - relation: includes
    target: milestones/0.2.0-preview.4/changelog/change-8ea01aa5-5053-4989-87f2-ea350289a1b3
  - relation: includes
    target: milestones/0.2.0-preview.4/changelog/change-956ec9ee-91ed-4d15-be28-aa470c9abcd1
  artifacts:
  - package: SpecWorks.RepoYak.Cli@0.2.0-preview.4
    url: https://api.nuget.org/v3-flatcontainer/specworks.repoyak.cli/0.2.0-preview.4/specworks.repoyak.cli.0.2.0-preview.4.nupkg
    repository: https://github.com/spec-works/RepoYak
    commit: 80b3460089a7d0641e4405eb00d704f0ccbbe861
---

# Summary

Published `SpecWorks.RepoYak.Cli` version `0.2.0-preview.4`, verified through official NuGet metadata and the package manifest source identity. Publication time below is the manifest package publication, not an inferred tag/commit time or a coordinated all-RID completion time.

# Included changes

- [macOS native tool packages and verification](changelog/change-bc46fc60-e592-454a-b537-0a7f994bad48.md).
- [Discover configured MCP capabilities](changelog/change-8ea01aa5-5053-4989-87f2-ea350289a1b3.md).
- [RepoYak product, command and package identity](changelog/change-956ec9ee-91ed-4d15-be28-aa470c9abcd1.md).

Membership records the meaningful changes introduced by this publication step, not every inherited feature in its source snapshot. It is the authoritative membership for this reconstructed changelog.

# Compatibility and migration

Install SpecWorks.RepoYak.Cli and invoke repoyak rather than updating the old RepoAgentHost package. No rahcli alias is shipped. Legacy state paths and saved IDs are retained. macOS x64/ARM64 foreground packages are added; managed macOS background hosting is not included. Configured MCP discovery can launch trusted local commands or contact services.

# Publication and source evidence

- Manifest published: `2026-11-09T02:17:28.617+00:00`.
- [NuGet registration evidence](https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoyak.cli/0.2.0-preview.4.json).
- [Versioned package](https://api.nuget.org/v3-flatcontainer/specworks.repoyak.cli/0.2.0-preview.4/specworks.repoyak.cli.0.2.0-preview.4.nupkg).
- [Immutable source commit 80b3460089a7d0641e4405eb00d704f0ccbbe861](https://github.com/spec-works/RepoYak/commit/80b3460089a7d0641e4405eb00d704f0ccbbe861).
- Package manifest repository: `https://github.com/spec-works/RepoYak`; commit: `80b3460089a7d0641e4405eb00d704f0ccbbe861`. The older repository URL is the same renamed project; local Git resolves the source identity.
- Each included implementation commit was verified as an ancestor of this release commit. Source/diff inspection found the recorded behavior; no historical runtime/native test rerun is claimed.
- RID package assets, historical installations and package digests are not independently validated by this reconstruction.

No GitHub Release record or tag was returned for this version; NuGet and its embedded source commit establish publication.

# Relationships

Part: [RepoYak](../../part.md).

Milestone: [0.2.0-preview.4](milestone.md).
