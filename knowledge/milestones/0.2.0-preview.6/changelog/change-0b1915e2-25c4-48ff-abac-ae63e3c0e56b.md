---
type: SpecWorks Change
title: Physical session registry and public history projections
description: Persist session lifecycle, predecessor links, task execution binding
  and sanitized public message projections.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.6/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: shipped
  change_kind: added
  breaking: true
  commits:
  - repository: https://github.com/spec-works/RepoYak
    commit: 708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75
    url: https://github.com/spec-works/RepoYak/commit/708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75
  relations: []
---

# Summary and motivation

Persist session lifecycle, predecessor links, task execution binding and sanitized public message projections.

# Implementation and evidence

Retrospectively reconstructed from actual source snapshots/diffs, package source identities and release evidence. The recorded commits are reachable in the inspected integration line; they are not inferred from PR titles alone.

- [708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75](https://github.com/spec-works/RepoYak/commit/708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75) - Register physical sessions and prepare RepoYak preview.6.

- [src/RepoYak.Api/SessionHistoryStore.cs at 708bc0d6e048](https://github.com/spec-works/RepoYak/blob/708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75/src/RepoYak.Api/SessionHistoryStore.cs).
- [tests/RepoYak.Api.Tests/SessionHistoryStoreTests.cs at 708bc0d6e048](https://github.com/spec-works/RepoYak/blob/708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75/tests/RepoYak.Api.Tests/SessionHistoryStoreTests.cs).

# Acceptance evidence

Source/static evidence and package ancestry were inspected during reconstruction. Historical tests and native installation were not rerun at these commits. Any test counts in linked release notes are attributed publication claims, not fresh verification. The current dirty working tree passed 223 tests on 2026-12-04; that run is not a historical acceptance test for these snapshots.

# Compatibility and migration

Schema 2 is not readable by older versions: back up stopped state before upgrade. Failed resume preserves the selected conversation; this is not a full SDK transcript archive.

# Relationships

Part: [RepoYak](../../../part.md). Shipping membership is recorded only on the Release concepts, not duplicated here.

Milestone: [0.2.0-preview.6](../milestone.md).
