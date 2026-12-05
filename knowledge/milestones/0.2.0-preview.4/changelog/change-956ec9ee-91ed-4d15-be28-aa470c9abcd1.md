---
type: SpecWorks Change
title: RepoYak product, command and package identity
description: Rename RepoAgentHost to RepoYak, change the command to repoyak and publish
  SpecWorks.RepoYak.Cli.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.4/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: shipped
  change_kind: changed
  breaking: true
  commits:
  - repository: https://github.com/spec-works/RepoYak
    commit: 80b3460089a7d0641e4405eb00d704f0ccbbe861
    url: https://github.com/spec-works/RepoYak/commit/80b3460089a7d0641e4405eb00d704f0ccbbe861
  relations: []
---

# Summary and motivation

Rename RepoAgentHost to RepoYak, change the command to repoyak and publish SpecWorks.RepoYak.Cli.

# Implementation and evidence

Retrospectively reconstructed from actual source snapshots/diffs, package source identities and release evidence. The recorded commits are reachable in the inspected integration line; they are not inferred from PR titles alone.

- [80b3460089a7d0641e4405eb00d704f0ccbbe861](https://github.com/spec-works/RepoYak/commit/80b3460089a7d0641e4405eb00d704f0ccbbe861) - Merge PR #5: Rename to RepoYak and release preview.4.

- [src/RepoYak.Api/RepoYak.Api.csproj at 80b3460089a7](https://github.com/spec-works/RepoYak/blob/80b3460089a7d0641e4405eb00d704f0ccbbe861/src/RepoYak.Api/RepoYak.Api.csproj).
- [skills/repoyak-cli/SKILL.md at 80b3460089a7](https://github.com/spec-works/RepoYak/blob/80b3460089a7d0641e4405eb00d704f0ccbbe861/skills/repoyak-cli/SKILL.md).

# Acceptance evidence

Source/static evidence and package ancestry were inspected during reconstruction. Historical tests and native installation were not rerun at these commits. Any test counts in linked release notes are attributed publication claims, not fresh verification. The current dirty working tree passed 223 tests on 2026-12-04; that run is not a historical acceptance test for these snapshots.

# Compatibility and migration

Install the new package rather than updating SpecWorks.RepoAgentHost.Cli. Legacy state paths and saved identities remain compatible; no rahcli alias is shipped.

# Relationships

Part: [RepoYak](../../../part.md). Shipping membership is recorded only on the Release concepts, not duplicated here.

Milestone: [0.2.0-preview.4](../milestone.md).
