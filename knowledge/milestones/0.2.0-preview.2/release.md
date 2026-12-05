---
type: SpecWorks Release
title: SpecWorks.RepoAgentHost.Cli 0.2.0-preview.2
description: Verified historical manifest-package publication with reconstructed change
  membership.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.2/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: published
  version: 0.2.0-preview.2
  components:
  - SpecWorks.RepoAgentHost.Cli
  changes:
  - milestones/0.2.0-preview.2/changelog/change-c241f164-119b-4e84-9dcf-f823ca4ef09e
  repository: https://github.com/spec-works/RepoYak
  commit: 6966b49d20a7044c4eed2cf5e72f8916283fcb4b
  published_at: '2026-11-07T15:20:21.847+00:00'
  publication:
  - https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoagenthost.cli/0.2.0-preview.2.json
  - https://www.nuget.org/packages/SpecWorks.RepoAgentHost.Cli/0.2.0-preview.2
  relations:
  - relation: includes
    target: milestones/0.2.0-preview.2/changelog/change-c241f164-119b-4e84-9dcf-f823ca4ef09e
  - relation: supersedes
    target: milestones/0.2.0-preview.1/release
  artifacts:
  - package: SpecWorks.RepoAgentHost.Cli@0.2.0-preview.2
    url: https://api.nuget.org/v3-flatcontainer/specworks.repoagenthost.cli/0.2.0-preview.2/specworks.repoagenthost.cli.0.2.0-preview.2.nupkg
    repository: https://github.com/spec-works/RepoAgentHost
    commit: 6966b49d20a7044c4eed2cf5e72f8916283fcb4b
---

# Summary

Published `SpecWorks.RepoAgentHost.Cli` version `0.2.0-preview.2`, verified through official NuGet metadata and the package manifest source identity. Publication time below is the manifest package publication, not an inferred tag/commit time or a coordinated all-RID completion time.

# Included changes

- [Separate host startup from agent registration](changelog/change-c241f164-119b-4e84-9dcf-f823ca4ef09e.md).

Membership records the meaningful changes introduced by this publication step, not every inherited feature in its source snapshot. It is the authoritative membership for this reconstructed changelog.

# Compatibility and migration

Host startup and agent registration are separate. An empty host has no implicit root/default agent; clients discover registered agent endpoints. Failed execution must remain a failed task, not a successful plain response.

# Publication and source evidence

- Manifest published: `2026-11-07T15:20:21.847+00:00`.
- [NuGet registration evidence](https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoagenthost.cli/0.2.0-preview.2.json).
- [Versioned package](https://api.nuget.org/v3-flatcontainer/specworks.repoagenthost.cli/0.2.0-preview.2/specworks.repoagenthost.cli.0.2.0-preview.2.nupkg).
- [Immutable source commit 6966b49d20a7044c4eed2cf5e72f8916283fcb4b](https://github.com/spec-works/RepoYak/commit/6966b49d20a7044c4eed2cf5e72f8916283fcb4b).
- Package manifest repository: `https://github.com/spec-works/RepoAgentHost`; commit: `6966b49d20a7044c4eed2cf5e72f8916283fcb4b`. The older repository URL is the same renamed project; local Git resolves the source identity.
- Each included implementation commit was verified as an ancestor of this release commit. Source/diff inspection found the recorded behavior; no historical runtime/native test rerun is claimed.
- RID package assets, historical installations and package digests are not independently validated by this reconstruction.

No GitHub Release record or tag was returned for this version; NuGet and its embedded source commit establish publication.

# Relationships

Part: [RepoYak](../../part.md).

Supersedes [0.2.0-preview.1](../0.2.0-preview.1/release.md) on the same package line.

Milestone: [0.2.0-preview.2](milestone.md).
