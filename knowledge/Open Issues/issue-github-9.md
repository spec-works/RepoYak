---
type: SpecWorks Issue
title: Support managed macOS background hosting with user LaunchAgents
description: Public GitHub issue snapshot with preserved source state and discussion.
status: draft
tags:
- documentation
- enhancement
sources:
- id: github-issue-9
  resource: https://github.com/spec-works/RepoYak/issues/9
specworks:
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: imported
  created_at: '2026-11-23T17:16:01Z'
  kind: feature
  state: open
  updated_at: '2026-11-23T17:16:01Z'
  author: human:markweitzel
  assignees: []
  external_refs:
  - system: github
    scope: spec-works/RepoYak
    id: '9'
    url: https://github.com/spec-works/RepoYak/issues/9
  import:
    observed_at: '2026-12-04T12:43:28.572596+00:00'
    completeness: All 4 public issues, all current bodies, 1 visible comment and all
      available timeline pages captured; prior body revisions, deleted/redacted content
      and attachment bytes are not available/imported.
    authority: external
---

# Context and acceptance criteria

Imported snapshot of [spec-works/RepoYak#9](https://github.com/spec-works/RepoYak/issues/9). Source state: `OPEN`; reason: `not supplied`; last updated: 2026-11-23T17:16:01Z. The original context and acceptance criteria follow verbatim. Fencing preserves original relative links and issue mentions without treating them as local bundle links or instructions.

````markdown
# Support managed macOS background hosting with user LaunchAgents

Issue draft for the proposed enhancement.

macOS currently rejects `repoyak start --background`. Specify and implement a user-owned LaunchAgent that runs foreground `repoyak start`, survives terminal closure, and supports managed recovery and shutdown.

## Specification

The [background host specification](../macos-background.md) and [conformance fixture](../conformance/macos-launchagent.json) define the target, with references from the host contract, package guide, consumer skill, README, and specification linkset. This proposal adds no implementation code.

The target command family is `service install|start|status|stop|uninstall --config <absolute-path>`. Installation explicitly enables login startup but does not start the host immediately. On macOS, `start --background` uses an installed job and fails with installation guidance when none exists.

The contract requires deterministic per-user/config labels, a protected plist under `~/Library/LaunchAgents/`, an ownership record, append-mode logs, absolute argument paths, and an allowlisted environment without copied credentials. Launchd owns recovery. Managed stop unloads the job so `KeepAlive` cannot restart it. Foreground operation and Windows behavior remain unchanged.

## Acceptance criteria

- Implement MAC-01 through MAC-10 and the 12 declarative conformance cases. Compare generated plist values and types with the fixture.
- Include the specification and fixture in both native Mac packages and self-contained publish output. Preserve matching runtime/plugin assets and execute permissions.
- Verify readiness with the launchd PID, same-user management reply, and health endpoint. Bootstrap or a running PID alone is insufficient.
- Verify terminal-independent operation, crash recovery, idempotency, port/config isolation, managed stop without respawn, uninstall, and startup at login.
- Run native checks on both `osx-arm64` and `osx-x64` in disposable accounts. A missing GUI/login test domain is a blocked gate, not evidence of background support.
- Preserve registrations, sessions, and logs. No LaunchDaemon, shell-detachment fallback, second scheduler, real-user test service, or inference in the smoke checks.

## Specification verification

The fixture's deterministic identity, paths, argument boundaries, XML escaping, plist types, and environment allowlist passed local assertions. Serializing its expected plist and running `/usr/bin/plutil -lint -` returned `OK`. All 10 requirement groups have declarative case coverage.

These checks validate specification artifacts only. Implementation, launchd lifecycle, and login conformance remain pending. No background-support claim or release should follow from this documentation change alone.

````

The original description links proposed specification/fixture paths that are not established in this checkout. They remain verbatim inside the fenced source text, not invented local concepts. Reported specification-only checks are source assertions, not a local launchd implementation test.

# Relationships

Part: [RepoYak](../part.md). External provenance is not a second local issue identity; locate this record by its external key before importing again.

# Discussion and history

- **github-issue-9-created** | 2026-11-23T17:16:01Z | Actor: `markweitzel`. Source issue created.
- **github-event-LE_lADOVehrUM8AAAABh0osl88AAAAIn4ze5w** | 2026-11-23T17:16:02Z | Actor: `markweitzel`. labeled: label documentation.
- **github-event-LE_lADOVehrUM8AAAABh0osl88AAAAIn4zgng** | 2026-11-23T17:16:02Z | Actor: `markweitzel`. labeled: label enhancement.

- **github-issue-9-snapshot-20261204** | 2026-12-04T12:47:50.820190+00:00 | Actor: GitHub Copilot. Captured the current public issue and available discussion/timeline without changing the source. No external-to-local cutover has been authorized.
