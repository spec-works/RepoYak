---
type: SpecWorks Change
title: Bounded history recall and deterministic analytics
description: Add owner-scoped public-history tools with date policy, source provenance and bounded results.
status: draft
tags: [history, recall]
specworks:
  milestone: milestones/0.2.0-preview.7/milestone
  profile_version: "0.1"
  scope: implementation
  part: part
  visibility: public
  origin: native
  state: proposed
  change_kind: added
  breaking: false
  commits: []
  created_at: "2026-12-04T07:38:46.0646042-05:00"
  relations:
    - relation: resolves
      target: milestones/0.2.0-preview.7/issue-43a642a1-0be8-4b3b-b0cd-09604da19461
---

# Summary and motivation

Persistent agents gain four read-only tools for listing sessions, searching/reading public task
history and counting observed work. Queries use saved timezone/cutoff policy, bounded pages and
excerpts, stable provenance and owner scope. They do not resume old SDK conversations or treat
historical commitments as new authorization.

# Implementation and evidence

Proposed: code exists in the uncommitted working tree. No integrated implementation commit is
established, so `commits` is intentionally empty. The inspected baseline is
`f09f1d06095d931aa420d3ab053075eee44ec3a4` in `https://github.com/spec-works/RepoYak`; it is not
the commit delivering this behavior.

See [tools](../../src/RepoYak.Api/SessionHistoryTools.cs),
[queries](../../src/RepoYak.Api/HistoryQueries.cs), [date policy](../../src/RepoYak.Api/HistoryQueryPolicy.cs),
[query tests](../../tests/RepoYak.Api.Tests/HistoryQueriesTests.cs), and
[policy tests](../../tests/RepoYak.Api.Tests/HistoryQueryPolicyTests.cs).

# Acceptance evidence

On 2026-12-04, `dotnet test .\RepoYak.sln --no-restore --verbosity minimal` passed 223 tests on
that dirty working tree. Inspected tests cover isolation, sanitized disk reads, actual observed
activity, literal retained projections, DST/date boundaries, pagination and tool invocation.
This is mutable source evidence, not release or live-inference evidence.

# Compatibility and migration

The tools are additive and absent for volatile agents. Recall exposes sanitized public evidence,
not full SDK transcripts, hidden reasoning, live authentication links or pre-upgrade backfill.
Current source also contains the separate schema 3 daily-memory change; deployment must honor
its backup/rollback requirements rather than assuming this dirty working tree is schema-neutral.

# Relationships

Part: [RepoYak](../part.md). Intended to resolve
[agent-accessible history recall](../milestones/0.2.0-preview.7/issue-43a642a1-0be8-4b3b-b0cd-09604da19461.md)
after integration evidence is established. Delivery is tracked by the
[release issue](../milestones/0.2.0-preview.7/issue-89c437f4-779d-4d92-861b-6b90e7db6476.md).

Milestone: [0.2.0-preview.7](../milestones/0.2.0-preview.7/milestone.md).
