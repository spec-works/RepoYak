---
type: SpecWorks Part
title: RepoYak
description: A local A2A agent host with workspace grounding, discovery, and persistent task and session history.
status: draft
specworks:
  profile_version: "0.1"
  scope: part
  part: part
  visibility: public
  origin: native
  created_at: "2026-12-04T07:38:46.0646042-05:00"
---

# RepoYak

RepoYak turns local folders into independently addressable A2A agents backed by the Copilot
SDK. The repository is [spec-works/RepoYak](https://github.com/spec-works/RepoYak), and the .NET
tool package is `SpecWorks.RepoYak.Cli` with command `repoyak`.

This bundle owns the work intent, discussion, change evidence and release membership recorded
within it. It adopts only the [IssuesSkill subset](references/work-tracking-profile.md) of OKF 0.2. It does not claim full
SpecWorks conformity, supersede the host specification, or import external trackers by implication.

## Engineering entry points

- [Contributor guidance](../CONTRIBUTING.md)
- [Product and usage documentation](../README.md)
- [Host contract](../docs/host-contract.md)
- [History and session design](../docs/proposals/persistent-task-and-session-history.html)
- [Incubation and affiliation decision](../adr/0001-spec-works-incubation.md)
- [Source](../src/RepoYak.Api/RepoYak.Api.csproj) and [tests](../tests/RepoYak.Api.Tests/RepoYak.Api.Tests.csproj)

Operational agent workspaces, host ledgers, credentials and private session transcripts do not
belong in this public engineering bundle. Visibility metadata is descriptive, not access control.

## Initial evidence boundary

At bootstrap, the history recall, idle summary and slash-filter implementations are uncommitted
working-tree changes based on `f09f1d06095d931aa420d3ab053075eee44ec3a4`. That hash identifies
the baseline, not the implementations. Their Change concepts remain `proposed` with empty commit
lists until actual integration commits are established. Tests pass on the inspected working tree;
this does not establish publication, installation, or full protocol conformance.
