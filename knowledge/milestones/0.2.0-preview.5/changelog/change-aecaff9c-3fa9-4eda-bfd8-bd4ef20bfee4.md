---
type: SpecWorks Change
title: Durable task history with explicit volatile opt-out
description: Persist owner-scoped tasks, transitions and sanitized public snapshots
  in SQLite and reconcile interrupted work without replay.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.5/milestone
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
    commit: 703f63c80b22ad34a8a5afa8845b90b4a8690405
    url: https://github.com/spec-works/RepoYak/commit/703f63c80b22ad34a8a5afa8845b90b4a8690405
  relations: []
---

# Summary and motivation

Persist owner-scoped tasks, transitions and sanitized public snapshots in SQLite and reconcile interrupted work without replay.

# Implementation and evidence

Retrospectively reconstructed from actual source snapshots/diffs, package source identities and release evidence. The recorded commits are reachable in the inspected integration line; they are not inferred from PR titles alone.

- [703f63c80b22ad34a8a5afa8845b90b4a8690405](https://github.com/spec-works/RepoYak/commit/703f63c80b22ad34a8a5afa8845b90b4a8690405) - Persist task history and reserve session policies.

- [src/RepoYak.Api/SqliteTaskStore.cs at 703f63c80b22](https://github.com/spec-works/RepoYak/blob/703f63c80b22ad34a8a5afa8845b90b4a8690405/src/RepoYak.Api/SqliteTaskStore.cs).
- [tests/RepoYak.Api.Tests/SqliteTaskStoreTests.cs at 703f63c80b22](https://github.com/spec-works/RepoYak/blob/703f63c80b22ad34a8a5afa8845b90b4a8690405/tests/RepoYak.Api.Tests/SqliteTaskStoreTests.cs).

# Acceptance evidence

Source/static evidence and package ancestry were inspected during reconstruction. Historical tests and native installation were not rerun at these commits. Any test counts in linked release notes are attributed publication claims, not fresh verification. The current dirty working tree passed 223 tests on 2026-12-04; that run is not a historical acceptance test for these snapshots.

# Compatibility and migration

Schema 1 adds durable host state. --no-persistent-tasks retains volatile behavior. Session-mode settings are reserved; daily compaction is not implemented in Preview.5.

# Relationships

Part: [RepoYak](../../../part.md). Shipping membership is recorded only on the Release concepts, not duplicated here.

Milestone: [0.2.0-preview.5](../milestone.md).
