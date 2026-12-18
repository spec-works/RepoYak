---
type: SpecWorks Issue
title: Update repoyak-cli skill to omit caller-supplied context IDs by default
description: Public GitHub issue snapshot with preserved source state and discussion.
status: draft
tags: []
sources:
- id: github-issue-6
  resource: https://github.com/spec-works/RepoYak/issues/6
specworks:
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: imported
  created_at: '2026-11-09T18:23:05Z'
  kind: task
  state: open
  updated_at: '2026-11-09T18:23:05Z'
  author: human:darrelmiller
  assignees: []
  external_refs:
  - system: github
    scope: spec-works/RepoYak
    id: '6'
    url: https://github.com/spec-works/RepoYak/issues/6
  import:
    observed_at: '2026-12-04T12:43:28.572596+00:00'
    completeness: All 4 public issues, all current bodies, 1 visible comment and all
      available timeline pages captured; prior body revisions, deleted/redacted content
      and attachment bytes are not available/imported.
    authority: external
---

# Context and acceptance criteria

Imported snapshot of [spec-works/RepoYak#6](https://github.com/spec-works/RepoYak/issues/6). Source state: `OPEN`; reason: `not supplied`; last updated: 2026-11-09T18:23:05Z. The original context and acceptance criteria follow verbatim. Fencing preserves original relative links and issue mentions without treating them as local bundle links or instructions.

````markdown
## Problem
The repoyak-cli skill currently instructs callers to retain caller context IDs and includes --context-id in ordinary request examples. This led to explicitly supplying a context ID for a simple repository-status request, which the user did not want.

## Requested change
- Remove --context-id from default send and streaming examples.
- Stop requiring callers to provide or retain context IDs for routine requests; let the server generate them.
- Keep task IDs and agent URLs for tracking existing tasks.
- Explain context IDs only as an optional advanced mechanism when explicitly requested or needed by a protocol continuation.
- Preserve the distinction between A2A contexts and RepoYak persistent per-agent Copilot sessions: omitting a context ID does not reset agent history.
- Sync the updated skill to the Spec-Works plugin distribution.

## Acceptance criteria
Following the skill for a normal request produces an A2A command without --context-id, without asking the user to supply one.
````

# Relationships

Part: [RepoYak](../part.md). External provenance is not a second local issue identity; locate this record by its external key before importing again.

# Discussion and history

- **github-issue-6-created** | 2026-11-09T18:23:05Z | Actor: `darrelmiller`. Source issue created.

- **github-issue-6-snapshot-20261204** | 2026-12-04T12:47:50.820190+00:00 | Actor: GitHub Copilot. Captured the current public issue and available discussion/timeline without changing the source. No external-to-local cutover has been authorized.
