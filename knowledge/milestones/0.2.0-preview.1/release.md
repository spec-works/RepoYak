---
type: SpecWorks Release
title: SpecWorks.RepoAgentHost.Cli 0.2.0-preview.1
description: Verified historical manifest-package publication with reconstructed change
  membership.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.1/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: published
  version: 0.2.0-preview.1
  components:
  - SpecWorks.RepoAgentHost.Cli
  changes:
  - milestones/0.2.0-preview.1/changelog/change-56f86aeb-5063-4651-9fb2-eac29bae37df
  - milestones/0.2.0-preview.1/changelog/change-88b8b440-aaa3-4c38-becf-ffe0a54403dd
  - milestones/0.2.0-preview.1/changelog/change-86379ba0-87d3-4b7b-97e5-4d54979a12fd
  repository: https://github.com/spec-works/RepoYak
  commit: 01af3b712eefa65cb9f457c125fd1d3da89871cf
  published_at: '2026-11-04T23:59:23.263+00:00'
  publication:
  - https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoagenthost.cli/0.2.0-preview.1.json
  - https://www.nuget.org/packages/SpecWorks.RepoAgentHost.Cli/0.2.0-preview.1
  relations:
  - relation: includes
    target: milestones/0.2.0-preview.1/changelog/change-56f86aeb-5063-4651-9fb2-eac29bae37df
  - relation: includes
    target: milestones/0.2.0-preview.1/changelog/change-88b8b440-aaa3-4c38-becf-ffe0a54403dd
  - relation: includes
    target: milestones/0.2.0-preview.1/changelog/change-86379ba0-87d3-4b7b-97e5-4d54979a12fd
  artifacts:
  - package: SpecWorks.RepoAgentHost.Cli@0.2.0-preview.1
    url: https://api.nuget.org/v3-flatcontainer/specworks.repoagenthost.cli/0.2.0-preview.1/specworks.repoagenthost.cli.0.2.0-preview.1.nupkg
    repository: https://github.com/spec-works/RepoAgentHost
    commit: 01af3b712eefa65cb9f457c125fd1d3da89871cf
---

# Summary

Published `SpecWorks.RepoAgentHost.Cli` version `0.2.0-preview.1`, verified through official NuGet metadata and the package manifest source identity. Publication time below is the manifest package publication, not an inferred tag/commit time or a coordinated all-RID completion time.

# Included changes

- [Workspace-grounded multi-agent A2A hosting](changelog/change-56f86aeb-5063-4651-9fb2-eac29bae37df.md).
- [Agent Plugins distribution](changelog/change-88b8b440-aaa3-4c38-becf-ffe0a54403dd.md).
- [RepoAgentHost package and internal naming](changelog/change-86379ba0-87d3-4b7b-97e5-4d54979a12fd.md).

Membership records the meaningful changes introduced by this publication step, not every inherited feature in its source snapshot. It is the authoritative membership for this reconstructed changelog.

# Compatibility and migration

The first verified publication uses SpecWorks.RepoAgentHost.Cli and the rahcli command, with Windows x64/ARM64 packaging. Earlier AgentDock-named source is inherited, but a separate AgentDock package publication is not established. Legacy host/session state naming remains compatible.

# Publication and source evidence

- Manifest published: `2026-11-04T23:59:23.263+00:00`.
- [NuGet registration evidence](https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoagenthost.cli/0.2.0-preview.1.json).
- [Versioned package](https://api.nuget.org/v3-flatcontainer/specworks.repoagenthost.cli/0.2.0-preview.1/specworks.repoagenthost.cli.0.2.0-preview.1.nupkg).
- [Immutable source commit 01af3b712eefa65cb9f457c125fd1d3da89871cf](https://github.com/spec-works/RepoYak/commit/01af3b712eefa65cb9f457c125fd1d3da89871cf).
- Package manifest repository: `https://github.com/spec-works/RepoAgentHost`; commit: `01af3b712eefa65cb9f457c125fd1d3da89871cf`. The older repository URL is the same renamed project; local Git resolves the source identity.
- Each included implementation commit was verified as an ancestor of this release commit. Source/diff inspection found the recorded behavior; no historical runtime/native test rerun is claimed.
- RID package assets, historical installations and package digests are not independently validated by this reconstruction.

No GitHub Release record or tag was returned for this version; NuGet and its embedded source commit establish publication.

# Relationships

Part: [RepoYak](../../part.md).

Milestone: [0.2.0-preview.1](milestone.md).
