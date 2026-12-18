---
type: SpecWorks Release
title: SpecWorks.RepoAgentHost.Cli 0.2.0-preview.3
description: Verified historical manifest-package publication with reconstructed change
  membership.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.3/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: published
  version: 0.2.0-preview.3
  components:
  - SpecWorks.RepoAgentHost.Cli
  changes:
  - milestones/0.2.0-preview.3/changelog/change-7ac20799-80b2-44b1-b3da-9a3a4a49dd89
  repository: https://github.com/spec-works/RepoYak
  commit: d933a948f9fc52edac9112b7090ce268532693cb
  published_at: '2026-11-07T20:46:44.79+00:00'
  publication:
  - https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoagenthost.cli/0.2.0-preview.3.json
  - https://www.nuget.org/packages/SpecWorks.RepoAgentHost.Cli/0.2.0-preview.3
  relations:
  - relation: includes
    target: milestones/0.2.0-preview.3/changelog/change-7ac20799-80b2-44b1-b3da-9a3a4a49dd89
  - relation: supersedes
    target: milestones/0.2.0-preview.2/release
  artifacts:
  - package: SpecWorks.RepoAgentHost.Cli@0.2.0-preview.3
    url: https://api.nuget.org/v3-flatcontainer/specworks.repoagenthost.cli/0.2.0-preview.3/specworks.repoagenthost.cli.0.2.0-preview.3.nupkg
    repository: https://github.com/spec-works/RepoAgentHost
    commit: d933a948f9fc52edac9112b7090ce268532693cb
---

# Summary

Published `SpecWorks.RepoAgentHost.Cli` version `0.2.0-preview.3`, verified through official NuGet metadata and the package manifest source identity. Publication time below is the manifest package publication, not an inferred tag/commit time or a coordinated all-RID completion time.

# Included changes

- [Named catalogs and explicit host configurations](changelog/change-7ac20799-80b2-44b1-b3da-9a3a4a49dd89.md).

Membership records the meaningful changes introduced by this publication step, not every inherited feature in its source snapshot. It is the authoritative membership for this reconstructed changelog.

# Compatibility and migration

Use the same explicit configuration path for all commands managing a host. Catalogs share host-wide agents and sessions; membership is not authentication or an access boundary. Legacy default catalog behavior remains available.

# Publication and source evidence

- Manifest published: `2026-11-07T20:46:44.79+00:00`.
- [NuGet registration evidence](https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoagenthost.cli/0.2.0-preview.3.json).
- [Versioned package](https://api.nuget.org/v3-flatcontainer/specworks.repoagenthost.cli/0.2.0-preview.3/specworks.repoagenthost.cli.0.2.0-preview.3.nupkg).
- [Immutable source commit d933a948f9fc52edac9112b7090ce268532693cb](https://github.com/spec-works/RepoYak/commit/d933a948f9fc52edac9112b7090ce268532693cb).
- Package manifest repository: `https://github.com/spec-works/RepoAgentHost`; commit: `d933a948f9fc52edac9112b7090ce268532693cb`. The older repository URL is the same renamed project; local Git resolves the source identity.
- Each included implementation commit was verified as an ancestor of this release commit. Source/diff inspection found the recorded behavior; no historical runtime/native test rerun is claimed.
- RID package assets, historical installations and package digests are not independently validated by this reconstruction.

No GitHub Release record or tag was returned for this version; NuGet and its embedded source commit establish publication.

# Relationships

Part: [RepoYak](../../part.md).

Supersedes [0.2.0-preview.2](../0.2.0-preview.2/release.md) on the same package line.

Milestone: [0.2.0-preview.3](milestone.md).
