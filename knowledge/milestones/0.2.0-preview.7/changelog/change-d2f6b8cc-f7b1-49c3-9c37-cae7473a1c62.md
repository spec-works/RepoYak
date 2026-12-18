---
type: SpecWorks Change
title: Bounded history recall and deterministic analytics
description: Add owner-scoped public-history tools with date policy, source provenance
  and bounded results.
status: stable
tags:
- history
- recall
specworks:
  milestone: milestones/0.2.0-preview.7/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: native
  state: merged
  change_kind: added
  breaking: false
  commits:
  - repository: https://github.com/spec-works/RepoYak
    commit: 9ce7cf3dcce648f0cb08b21b3c2b4e9f9d5087d8
    url: https://github.com/spec-works/RepoYak/commit/9ce7cf3dcce648f0cb08b21b3c2b4e9f9d5087d8
  created_at: '2026-12-04T07:38:46.0646042-05:00'
  relations:
  - relation: resolves
    target: milestones/0.2.0-preview.7/issue-43a642a1-0be8-4b3b-b0cd-09604da19461
  updated_at: '2026-12-05T15:28:33.947672+00:00'
---

# Summary and motivation

Persistent agents gain four read-only tools for listing sessions, searching/reading public task
history and counting observed work. Queries use saved timezone/cutoff policy, bounded pages and
excerpts, stable provenance and owner scope. They do not resume old SDK conversations or treat
historical commitments as new authorization.

# Implementation and evidence

Integrated in [9ce7cf3dcce648f0cb08b21b3c2b4e9f9d5087d8](https://github.com/spec-works/RepoYak/commit/9ce7cf3dcce648f0cb08b21b3c2b4e9f9d5087d8) on the local main integration line. The commit contains the recorded implementation and regression tests; its parent baseline did not contain these changes. Publication and installed-host upgrade are not established by this integration.

See [tools](../../../../src/RepoYak.Api/SessionHistoryTools.cs),
[queries](../../../../src/RepoYak.Api/HistoryQueries.cs), [date policy](../../../../src/RepoYak.Api/HistoryQueryPolicy.cs),
[query tests](../../../../tests/RepoYak.Api.Tests/HistoryQueriesTests.cs), and
[policy tests](../../../../tests/RepoYak.Api.Tests/HistoryQueryPolicyTests.cs).

# Acceptance evidence

On 2026-12-05, `dotnet test .\RepoYak.sln --no-restore --verbosity minimal` passed all 223 tests immediately before committing this implementation. The acceptance criteria and source/test changes were inspected before closing the linked Issue. These checks use fake inference/synthetic evidence; native packaged verification, real-model summary quality and publication remain separate Preview.7 delivery work.

# Compatibility and migration

The tools are additive and absent for volatile agents. Recall exposes sanitized public evidence,
not full SDK transcripts, hidden reasoning, live authentication links or pre-upgrade backfill.
Current source also contains the separate schema 3 daily-memory change; deployment must honor
its backup/rollback requirements rather than assuming the combined implementation is schema-neutral.

# Relationships

Part: [RepoYak](../../../part.md). Resolves
[agent-accessible history recall](../issue-43a642a1-0be8-4b3b-b0cd-09604da19461.md)
Delivery is tracked by the
[release issue](../issue-89c437f4-779d-4d92-861b-6b90e7db6476.md).

Milestone: [0.2.0-preview.7](../milestone.md).
