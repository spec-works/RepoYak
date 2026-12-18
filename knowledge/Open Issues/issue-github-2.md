---
type: SpecWorks Issue
title: Add opt-in authentication for local A2A caller provenance
description: Public GitHub issue snapshot with preserved source state and discussion.
status: draft
tags: []
sources:
- id: github-issue-2
  resource: https://github.com/spec-works/RepoYak/issues/2
specworks:
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: imported
  created_at: '2026-11-04T23:32:19Z'
  kind: feature
  state: open
  updated_at: '2026-11-05T00:28:15Z'
  author: human:markweitzel
  assignees: []
  external_refs:
  - system: github
    scope: spec-works/RepoYak
    id: '2'
    url: https://github.com/spec-works/RepoYak/issues/2
  import:
    observed_at: '2026-12-04T12:43:28.572596+00:00'
    completeness: All 4 public issues, all current bodies, 1 visible comment and all
      available timeline pages captured; prior body revisions, deleted/redacted content
      and attachment bytes are not available/imported.
    authority: external
---

# Context and acceptance criteria

Imported snapshot of [spec-works/RepoYak#2](https://github.com/spec-works/RepoYak/issues/2). Source state: `OPEN`; reason: `not supplied`; last updated: 2026-11-05T00:28:15Z. The original context and acceptance criteria follow verbatim. Fencing preserves original relative links and issue mentions without treating them as local bundle links or instructions.

````markdown
## Problem
RepoAgentHost binds its A2A endpoints to loopback, but the HTTP requests are unauthenticated. The hosted agent receives the task and message text without a verified caller identity, so downstream agents cannot distinguish a user-authorized request from another local process or a relayed agent request. Provenance-sensitive actions such as issue writeback must not infer identity from client-supplied message metadata.

## Proposed outcome
Add a simple operator-controlled opt-in for authenticated local callers and expose only host-verified caller provenance to the agent. Preserve the current behavior when the opt-in is disabled.

## Acceptance criteria
- When enabled, requests without valid caller authentication are rejected before agent execution.
- The agent can distinguish authenticated caller context from untrusted request content.
- Tests cover enabled/disabled modes and invalid credentials.
- The host contract documents the trust boundary and opt-in behavior.

## Downstream provenance handoff
- After caller authentication, provide a host-originated, non-forgeable handoff for downstream AgenticMemory intent binding, containing the exact accepted user request and stable host/task identifiers.
- Downstream consumers must reject caller-supplied or relayed metadata when the host-originated handoff is absent or invalid; this is the follow-on to the broader default-off local trust option tracked in markweitzel/AgenticMemory#47.
- Keep the handoff and any caller-authentication opt-in disabled by default; do not imply that loopback binding alone proves caller identity.
````

# Relationships

Part: [RepoYak](../part.md). External provenance is not a second local issue identity; locate this record by its external key before importing again.

# Discussion and history

- **github-issue-2-created** | 2026-11-04T23:32:19Z | Actor: `markweitzel`. Source issue created.

- **github-issue-2-snapshot-20261204** | 2026-12-04T12:47:50.820190+00:00 | Actor: GitHub Copilot. Captured the current public issue and available discussion/timeline without changing the source. No external-to-local cutover has been authorized.
