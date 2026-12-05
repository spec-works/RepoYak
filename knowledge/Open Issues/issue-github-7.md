---
type: SpecWorks Issue
title: Headless Copilot session startup fails while initializing standalone extensions
description: Public GitHub issue snapshot with preserved source state and discussion.
status: draft
tags:
- bug
sources:
- id: github-issue-7
  resource: https://github.com/spec-works/RepoYak/issues/7
specworks:
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: imported
  created_at: '2026-11-20T19:08:08Z'
  kind: bug
  state: open
  updated_at: '2026-11-20T19:25:56Z'
  author: human:markweitzel
  assignees: []
  external_refs:
  - system: github
    scope: spec-works/RepoYak
    id: '7'
    url: https://github.com/spec-works/RepoYak/issues/7
  import:
    observed_at: '2026-12-04T12:43:28.572596+00:00'
    completeness: All 4 public issues, all current bodies, 1 visible comment and all
      available timeline pages captured; prior body revisions, deleted/redacted content
      and attachment bytes are not available/imported.
    authority: external
---

# Context and acceptance criteria

Imported snapshot of [spec-works/RepoYak#7](https://github.com/spec-works/RepoYak/issues/7). Source state: `OPEN`; reason: `not supplied`; last updated: 2026-11-20T19:25:56Z. The original context and acceptance criteria follow verbatim. Fencing preserves original relative links and issue mentions without treating them as local bundle links or instructions.

````markdown
## Problem
RepoYak 0.2.0-preview.4 can register and serve agent cards normally, but A2A execution fails before the model sees the prompt. With standalone Copilot CLI extensions present in the user's profile, even a `SendMessage` asking an agent to reply `OK` returns `TASK_STATE_FAILED`. This was observed across agents and reproduced with the unchanged Windows ARM64 build in an isolated loopback host on port 5099. Restarting the affected host did not resolve it.

## Reproduction
1. Run the unchanged build on a spare loopback port with a fresh RepoYak host config and an authenticated Copilot profile containing a benign standalone CLI extension.
2. Register a disposable repository and POST a JSON-RPC `SendMessage` to `/agents/<id>/a2a` asking for exactly `OK` without tools.
3. Inspect the returned task state and host log. The task fails during `session.create` with:

```text
Failed to initialize standalone session extensions: extensionSdkPath is required when standalone extensions are requested
```

## Cause and suggested implementation
RepoYak leaves the SDK's extension request flag unset. The bundled headless runtime attempts standalone extension initialization but has no provider to launch standalone extensions. Supplying the bundled `extensionSdkPath` only changes the error to `No extension launch provider is registered for standalone extensions`.

After the host contract update lands, implement the policy in the shared `Configure<T>` method in `src/RepoYak.Api/CopilotAgentService.cs`, used by session creation, resume, and explicit reset. With the current SDK, explicitly setting `RequestExtensions = false` is sufficient. Keep Copilot configuration discovery enabled, including MCP servers, skills and custom agent personas; do not change the user's profile, folder trust, or authentication.

## Acceptance criteria
- With a standalone extension installed, an authenticated A2A request completes with `TASK_STATE_COMPLETED` and an `OK` artifact on a fresh session, after a restart that resumes the saved session, and after `/new-session` creates a replacement.
- The extension is not launched; supported discovery and existing folder-trust rules remain in effect. A profile with no standalone extensions still works.
- Use disposable repositories, profile fixtures and a spare port; do not use or replace an existing host.

A local proof of concept completed the `OK` smoke test before and after restart and after `/new-session`; all 80 existing tests passed. The specification-only PR must not close this bug. Keep it open for the follow-up implementation and regression tests.
````

The later comment directs an approved-extension provider/broker design in [PR 8](https://github.com/spec-works/RepoYak/pull/8), which is not merged. Preview.5 published an opt-out mitigation, not that approved-extension design. The source issue is still open; this import does not close it.

# Relationships

Part: [RepoYak](../part.md). External provenance is not a second local issue identity; locate this record by its external key before importing again.

# Discussion and history

- **github-issue-7-created** | 2026-11-20T19:08:08Z | Actor: `markweitzel`. Source issue created.
- **github-event-LE_lADOVehrUM8AAAABhH_Vrc8AAAAIkaYCSw** | 2026-11-20T19:08:09Z | Actor: `markweitzel`. labeled: label bug.
- **github-issue-7-cross-reference-pr-8-20261120T190904Z** | 2026-11-20T19:09:04Z | Actor: `markweitzel`. cross-referenced: source https://github.com/spec-works/RepoYak/pull/8. The API supplied no event ID; this stable local key derives from the issue, source PR and observed event time.

## Comment IC_kwDOVehrUM8AAAABpCGRgw

Actor: `markweitzel`. Created: 2026-11-20T19:25:56Z; updated: 2026-11-20T19:25:56Z. [Original comment](https://github.com/spec-works/RepoYak/issues/7#issuecomment-7048630659).

````markdown
### Implementation direction after the launcher prototype

The blanket opt-out is superseded by the approved-extension contract in #8. Keep this bug open for the implementation PR. With SDK 1.0.28, register the connection-level extension provider in `SharedCopilotRuntime` and apply the extension enablement and matching bundled SDK path in `CopilotAgentService.Configure` for create, resume, and reset. Resolve only operator-approved entrypoints; launch through a Windows broker that gives Node an explicit environment. An empty RPC profile environment still inherited a synthetic host variable, so it is not sufficient.

A local Windows ARM64 prototype on a spare port verified A2A tool invocation on create, resume and reset, rejection without launch, and absence of the synthetic host variable. The SDK reload test invoked the tool again; all 83 tests passed. Follow the regression cases in the host contract. No implementation code is included in #8.
````

- **github-issue-7-snapshot-20261204** | 2026-12-04T12:47:50.820190+00:00 | Actor: GitHub Copilot. Captured the current public issue and available discussion/timeline without changing the source. No external-to-local cutover has been authorized.
