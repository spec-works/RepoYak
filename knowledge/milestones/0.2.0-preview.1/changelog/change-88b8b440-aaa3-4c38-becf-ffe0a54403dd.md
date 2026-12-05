---
type: SpecWorks Change
title: Agent Plugins distribution
description: Package the host and consumer skill as an Agent Plugins-compatible plugin
  while retaining the executable/tool distribution.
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
    commit: 672c9f9ef3f7b8de9c9c9bdfd6f001c1ef087de3
    url: https://github.com/spec-works/RepoYak/commit/672c9f9ef3f7b8de9c9c9bdfd6f001c1ef087de3
  relations: []
---

# Summary and motivation

Package the host and consumer skill as an Agent Plugins-compatible plugin while retaining the executable/tool distribution.

# Implementation and evidence

Retrospectively reconstructed from actual source snapshots/diffs, package source identities and release evidence. The recorded commits are reachable in the inspected integration line; they are not inferred from PR titles alone.

- [672c9f9ef3f7b8de9c9c9bdfd6f001c1ef087de3](https://github.com/spec-works/RepoYak/commit/672c9f9ef3f7b8de9c9c9bdfd6f001c1ef087de3) - Package AgentDock as an Agent Plugins compatible plugin.

- [plugin.json at 672c9f9ef3f7](https://github.com/spec-works/RepoYak/blob/672c9f9ef3f7b8de9c9c9bdfd6f001c1ef087de3/plugin.json).
- [scripts/pack-plugin.ps1 at 672c9f9ef3f7](https://github.com/spec-works/RepoYak/blob/672c9f9ef3f7b8de9c9c9bdfd6f001c1ef087de3/scripts/pack-plugin.ps1).

# Acceptance evidence

Source/static evidence and package ancestry were inspected during reconstruction. Historical tests and native installation were not rerun at these commits. Any test counts in linked release notes are attributed publication claims, not fresh verification. The current dirty working tree passed 223 tests on 2026-12-04; that run is not a historical acceptance test for these snapshots.

# Compatibility and migration

Plugin loading does not itself install the executable, start a host or authorize agent execution.

# Relationships

Part: [RepoYak](../../../part.md). Shipping membership is recorded only on the Release concepts, not duplicated here.

Milestone: [0.2.0-preview.1](../milestone.md).
