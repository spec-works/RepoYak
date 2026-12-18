---
type: SpecWorks Change
title: Workspace-grounded multi-agent A2A hosting
description: Introduce the workspace-grounded A2A host, independently registered agents,
  discovery and Windows tool distribution.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.1/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: shipped
  change_kind: added
  breaking: false
  commits:
  - repository: https://github.com/spec-works/RepoYak
    commit: 58690ea725067cf71e8c225fb713cb71f38e05e2
    url: https://github.com/spec-works/RepoYak/commit/58690ea725067cf71e8c225fb713cb71f38e05e2
  - repository: https://github.com/spec-works/RepoYak
    commit: cc24d448520af3596feed670a67a5193a8b2d13f
    url: https://github.com/spec-works/RepoYak/commit/cc24d448520af3596feed670a67a5193a8b2d13f
  relations: []
---

# Summary and motivation

Introduce the workspace-grounded A2A host, independently registered agents, discovery and Windows tool distribution.

# Implementation and evidence

Retrospectively reconstructed from actual source snapshots/diffs, package source identities and release evidence. The recorded commits are reachable in the inspected integration line; they are not inferred from PR titles alone.

- [58690ea725067cf71e8c225fb713cb71f38e05e2](https://github.com/spec-works/RepoYak/commit/58690ea725067cf71e8c225fb713cb71f38e05e2) - Build generic repository A2A agent.
- [cc24d448520af3596feed670a67a5193a8b2d13f](https://github.com/spec-works/RepoYak/commit/cc24d448520af3596feed670a67a5193a8b2d13f) - Build AgentDock multi-agent host and NuGet tool distribution.

- [src/PortfolioAgent.Api/AgentRegistry.cs at cc24d448520a](https://github.com/spec-works/RepoYak/blob/cc24d448520af3596feed670a67a5193a8b2d13f/src/PortfolioAgent.Api/AgentRegistry.cs).
- [tests/PortfolioAgent.Api.Tests/AgentRegistryTests.cs at cc24d448520a](https://github.com/spec-works/RepoYak/blob/cc24d448520af3596feed670a67a5193a8b2d13f/tests/PortfolioAgent.Api.Tests/AgentRegistryTests.cs).

# Acceptance evidence

Source/static evidence and package ancestry were inspected during reconstruction. Historical tests and native installation were not rerun at these commits. Any test counts in linked release notes are attributed publication claims, not fresh verification. The current dirty working tree passed 223 tests on 2026-12-04; that run is not a historical acceptance test for these snapshots.

# Compatibility and migration

Early AgentDock naming and Windows-only RID packages precede the later product/package renames. Loopback callers remain trusted local processes, not authenticated identities.

# Relationships

Part: [RepoYak](../../../part.md). Shipping membership is recorded only on the Release concepts, not duplicated here.

Milestone: [0.2.0-preview.1](../milestone.md).
