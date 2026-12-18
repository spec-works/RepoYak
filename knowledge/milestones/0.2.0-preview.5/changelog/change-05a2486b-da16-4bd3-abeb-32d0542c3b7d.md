---
type: SpecWorks Change
title: AI Catalog library and AIR identifiers
description: Use the AI Catalog library for discovery documents and stable AIR agent
  identifiers.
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
  change_kind: changed
  breaking: true
  commits:
  - repository: https://github.com/spec-works/RepoYak
    commit: ef3b26640396b7746993bcfef4dd51192f874aff
    url: https://github.com/spec-works/RepoYak/commit/ef3b26640396b7746993bcfef4dd51192f874aff
  relations: []
---

# Summary and motivation

Use the AI Catalog library for discovery documents and stable AIR agent identifiers.

# Implementation and evidence

Retrospectively reconstructed from actual source snapshots/diffs, package source identities and release evidence. The recorded commits are reachable in the inspected integration line; they are not inferred from PR titles alone.

- [ef3b26640396b7746993bcfef4dd51192f874aff](https://github.com/spec-works/RepoYak/commit/ef3b26640396b7746993bcfef4dd51192f874aff) - Use AI Catalog library and AIR agent identifiers.

- [src/RepoYak.Api/AgentRegistry.cs at ef3b26640396](https://github.com/spec-works/RepoYak/blob/ef3b26640396b7746993bcfef4dd51192f874aff/src/RepoYak.Api/AgentRegistry.cs).
- [tests/RepoYak.Api.Tests/AgentRegistryTests.cs at ef3b26640396](https://github.com/spec-works/RepoYak/blob/ef3b26640396b7746993bcfef4dd51192f874aff/tests/RepoYak.Api.Tests/AgentRegistryTests.cs).

# Acceptance evidence

Source/static evidence and package ancestry were inspected during reconstruction. Historical tests and native installation were not rerun at these commits. Any test counts in linked release notes are attributed publication claims, not fresh verification. The current dirty working tree passed 223 tests on 2026-12-04; that run is not a historical acceptance test for these snapshots.

# Compatibility and migration

Agent identifiers change to the urn:air host/agent form. Preview.5 uses catalog version label 0.9; Preview.6 later restores generated label 1.0.

# Relationships

Part: [RepoYak](../../../part.md). Shipping membership is recorded only on the Release concepts, not duplicated here.

Milestone: [0.2.0-preview.5](../milestone.md).
