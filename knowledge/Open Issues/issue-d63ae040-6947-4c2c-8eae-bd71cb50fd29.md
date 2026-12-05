---
type: SpecWorks Issue
title: Decide caller control of shared session resets
description: Resolve whether clients should be able to reset an agent's shared conversation and define any operator recovery path.
status: draft
tags: [sessions, design]
specworks:
  profile_version: "0.1"
  scope: part
  part: part
  visibility: public
  origin: native
  kind: task
  state: open
  created_at: "2026-12-04T07:38:46.0646042-05:00"
---

# Problem and context

All callers of an agent share one receiving conversation. RepoYak currently intercepts exact
`/new-session` locally and uses SDK session APIs to reset it for everyone; it is not forwarded
as an SDK slash command. Agent-owned session management conflicts with a client's conventional
"New Chat" control. Removing caller resets and adding an operator-only recovery mechanism were
discussed, but no final policy or implementation was approved.

# Acceptance criteria

- [ ] Record the decision on caller resets, including shared-history and client-UX consequences.
- [ ] If an operator-only recovery path is chosen, define its authorization and pending-work semantics.
- [ ] Create the resulting implementation work/Change, or record an explicit decision to retain current behavior.
- [ ] Keep the host contract, consumer skill and regression tests consistent with the decision.

# Evidence

The current [handler](../../src/RepoYak.Api/RepositoryAgentHandler.cs) and
[host contract](../../docs/host-contract.md) retain the host-local reset. No acceptance or
implementation claim is made for removing it. This item records an unresolved design question,
not an instruction to disable an operational recovery mechanism.

# Relationships

Part: [RepoYak](../part.md). Related but independent:
[SDK slash-command filtering](../milestones/0.2.0-preview.7/issue-87afdff5-5218-4dff-a6d4-b7c05654db0e.md) and
[idle session ownership](../milestones/0.2.0-preview.7/issue-3d3d6f93-c31d-4d57-9642-911ab74782ed.md).

# Discussion and history

- **caller-reset-bootstrap-20261204** | 2026-12-04T07:38:46.0646042-05:00 | Actor: GitHub Copilot.
  Preserved the unresolved policy choice from the current work. No implementation, release
  dependency or operator-only API is invented by this record.
