---
type: SpecWorks Issue
title: Reject caller slash commands intended for the SDK
description: Stop top-level slash-prefixed work requests before Copilot SDK or session side effects.
status: draft
tags: [callers, sessions]
specworks:
  milestone: milestones/0.2.0-preview.7/milestone
  profile_version: "0.1"
  scope: implementation
  part: part
  visibility: public
  origin: native
  kind: feature
  state: in-progress
  created_at: "2026-12-04T07:38:46.0646042-05:00"
---

# Problem and context

Callers should submit bounded work rather than SDK slash commands that can alter the agent's
shared conversation. Reject a work request whose first non-whitespace character is `/`, before
creating task/session side effects. This is not a scanner of every slash appearing inside prose.

# Acceptance criteria

- [x] Reject commands at A2A ingress and at the direct runtime boundary before session activity.
- [x] Cover synchronous and streaming ingress and verify rejected requests do not create work tasks.
- [x] Preserve slash references in normal prose and slash-prefixed answers to pending input as data.
- [x] Keep exact host-local `/new-session` interception unchanged pending a separate caller-control decision.
- [ ] Establish the actual integrated implementation commit and record it on the Change.

# Current evidence

See [shared validation](../../../src/RepoYak.Api/IAgentRuntime.cs),
[A2A handler](../../../src/RepoYak.Api/RepositoryAgentHandler.cs),
[handler tests](../../../tests/RepoYak.Api.Tests/AgentHandlerTests.cs),
[input/transport tests](../../../tests/RepoYak.Api.Tests/AgentInputTests.cs), and
[runtime-boundary tests](../../../tests/RepoYak.Api.Tests/CopilotSessionHistoryTests.cs).

All 223 tests passed on 2026-12-04 with `dotnet test .\RepoYak.sln --no-restore --verbosity minimal`
against the uncommitted working tree based on `f09f1d06095d931aa420d3ab053075eee44ec3a4`. That
baseline is not the implementation commit. The installed host was not changed by this check.

# Relationships

Part: [RepoYak](../../part.md). Proposed implementation:
[SDK slash-command filtering](../../proposals/change-0f098dae-e6d6-4a6e-9773-a3c125415e57.md).
Related policy question: [caller session-reset control](../../Open%20Issues/issue-d63ae040-6947-4c2c-8eae-bd71cb50fd29.md);
it is not a prerequisite for the narrower filter.

# Discussion and history

- **slash-filter-bootstrap-20261204** | 2026-12-04T07:38:46.0646042-05:00 | Actor: GitHub Copilot.
  Seeded the definite slash-filter scope separately from the undecided reset policy. Existing
  source behavior passes tests but has no verified integrated implementation commit recorded yet.

Milestone: [0.2.0-preview.7](milestone.md).

- **issue-87afdff5-5218-4dff-a6d4-b7c05654db0e-milestone-20261204** | 2026-12-04T13:18:27.467828+00:00 | Actor: GitHub Copilot. Assigned this existing issue to the History and sessions milestone under the requested milestone-centered workflow; existing workflow state and acceptance evidence are unchanged.
