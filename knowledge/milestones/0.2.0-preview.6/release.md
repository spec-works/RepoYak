---
type: SpecWorks Release
title: SpecWorks.RepoYak.Cli 0.2.0-preview.6
description: Verified historical manifest-package publication with reconstructed change
  membership.
status: stable
specworks:
  milestone: milestones/0.2.0-preview.6/milestone
  profile_version: '0.1'
  scope: implementation
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
  state: published
  version: 0.2.0-preview.6
  components:
  - SpecWorks.RepoYak.Cli
  changes:
  - milestones/0.2.0-preview.6/changelog/change-0b1915e2-25c4-48ff-abac-ae63e3c0e56b
  - milestones/0.2.0-preview.6/changelog/change-9b0c2295-76b8-48e1-9d06-0eeb29ce1bd3
  - milestones/0.2.0-preview.6/changelog/change-7919617b-1139-4443-bcca-658863e6d558
  repository: https://github.com/spec-works/RepoYak
  commit: f09f1d06095d931aa420d3ab053075eee44ec3a4
  published_at: '2026-11-28T17:12:57.393+00:00'
  publication:
  - https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoyak.cli/0.2.0-preview.6.json
  - https://www.nuget.org/packages/SpecWorks.RepoYak.Cli/0.2.0-preview.6
  - https://github.com/spec-works/RepoYak/releases/tag/v0.2.0-preview.6
  relations:
  - relation: includes
    target: milestones/0.2.0-preview.6/changelog/change-0b1915e2-25c4-48ff-abac-ae63e3c0e56b
  - relation: includes
    target: milestones/0.2.0-preview.6/changelog/change-9b0c2295-76b8-48e1-9d06-0eeb29ce1bd3
  - relation: includes
    target: milestones/0.2.0-preview.6/changelog/change-7919617b-1139-4443-bcca-658863e6d558
  - relation: supersedes
    target: milestones/0.2.0-preview.5/release
  artifacts:
  - package: SpecWorks.RepoYak.Cli@0.2.0-preview.6
    url: https://api.nuget.org/v3-flatcontainer/specworks.repoyak.cli/0.2.0-preview.6/specworks.repoyak.cli.0.2.0-preview.6.nupkg
    repository: https://github.com/spec-works/RepoYak
    commit: f09f1d06095d931aa420d3ab053075eee44ec3a4
  tag: v0.2.0-preview.6
---

# Summary

Published `SpecWorks.RepoYak.Cli` version `0.2.0-preview.6`, verified through official NuGet metadata and the package manifest source identity. Publication time below is the manifest package publication, not an inferred tag/commit time or a coordinated all-RID completion time.

# Included changes

- [Physical session registry and public history projections](changelog/change-0b1915e2-25c4-48ff-abac-ae63e3c0e56b.md).
- [Workspace and persona naming without agent-profile files](changelog/change-9b0c2295-76b8-48e1-9d06-0eeb29ce1bd3.md).
- [AI Catalog 1.0 output with compatible parsing](changelog/change-7919617b-1139-4443-bcca-658863e6d558.md).

Membership records the meaningful changes introduced by this publication step, not every inherited feature in its source snapshot. It is the authoritative membership for this reconstructed changelog.

# Compatibility and migration

This release migrates history.db to schema 2. Stop and back up configuration/state before upgrading; older versions cannot read the migrated ledger, and rollback requires the backup. Existing saved IDs and conversations are not renamed or reset. Custom agent-profile.json identity overrides are removed; new automatic persona-backed IDs and public display names follow the revised policy. Daily summaries and date-based model recall remain excluded.

# Publication and source evidence

- Manifest published: `2026-11-28T17:12:57.393+00:00`.
- [NuGet registration evidence](https://api.nuget.org/v3/registration5-gz-semver2/specworks.repoyak.cli/0.2.0-preview.6.json).
- [Versioned package](https://api.nuget.org/v3-flatcontainer/specworks.repoyak.cli/0.2.0-preview.6/specworks.repoyak.cli.0.2.0-preview.6.nupkg).
- [Immutable source commit f09f1d06095d931aa420d3ab053075eee44ec3a4](https://github.com/spec-works/RepoYak/commit/f09f1d06095d931aa420d3ab053075eee44ec3a4).
- Package manifest repository: `https://github.com/spec-works/RepoYak`; commit: `f09f1d06095d931aa420d3ab053075eee44ec3a4`. The older repository URL is the same renamed project; local Git resolves the source identity.
- Each included implementation commit was verified as an ancestor of this release commit. Source/diff inspection found the recorded behavior; no historical runtime/native test rerun is claimed.
- RID package assets, historical installations and package digests are not independently validated by this reconstruction.
- [GitHub release](https://github.com/spec-works/RepoYak/releases/tag/v0.2.0-preview.6) published at `2026-11-28T17:18:19Z`; this is a distinct event from NuGet publication.

# Original GitHub release notes

The following is captured upstream publication text, including attributed verification claims, not newly executed instructions or tests.

````markdown
## Session management

- Persist an owner-scoped physical Copilot session registry in SQLite: preparation, activation, rotation, availability, predecessor links, and observed activity.
- Retain the active SDK session selection across host restarts and import legacy saved-session pointers without inventing historical dates. Failed resume does not silently replace the conversation.
- Persist task-to-session execution segments before SDK submission and record interrupted or failed outcomes without replaying work.
- Retain sanitized public task messages and result projections for each physical session. This is not a full SDK transcript or tool/reasoning archive.
- Preserve in-memory task opt-out behavior and session-reference compatibility when persistence is re-enabled.

Daily rotation, memory synthesis, date-based model recall tools, and full transcript backfill remain deferred. Requested daily mode still executes as single-session mode.

## Naming and catalog

- Remove RepoYak-specific workspace `agent-profile.json` configuration. Descriptions still use README prose or a generic fallback.
- Explicit `--id` sets the public display name. Without it, persona-backed agents get an automatically generated `persona-folder` ID and endpoint, with `persona(folder)` as display name; agents without personas use the folder. Existing saved IDs are preserved.
- Upgrade `SpecWorks.AiCatalog` to 0.8.0. Parsing/validation accepts both `0.9` and `1.0`; generated catalogs now emit `specVersion: "1.0"`.
- Retain the Preview.5 standalone-extension fix on both session creation and resume.

## Upgrade and rollback

Stop the host with its existing config/port and back up its configuration and state directory before upgrading. This release migrates `history.db` to schema version 2. Older versions cannot read it; rollback requires the pre-upgrade backup and loses history recorded afterward. Registrations and conversations are not renamed or reset.

```powershell
dotnet tool update --global SpecWorks.RepoYak.Cli --version 0.2.0-preview.6
```

If an installed local build has a numerically higher version, such as `0.2.0-preview.7-local.20261115`, add `--allow-downgrade`. Restart using the same config and port. Install the manifest package, not a RID-suffixed implementation package.

## Verification

164 tests passed, including both catalog version labels, naming persistence, session lifecycle, execution binding, and public-history projections. Native package installation/runtime/host checks passed on Windows x64/ARM64 and macOS x64/ARM64. Native checks use isolated profiles without inference; saved-session resume is covered by fake-runtime service tests, not the native smoke check.
````

# Relationships

Part: [RepoYak](../../part.md).

Supersedes [0.2.0-preview.5](../0.2.0-preview.5/release.md) on the same package line.

Milestone: [0.2.0-preview.6](milestone.md).
