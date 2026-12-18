---
type: SpecWorks Reference
title: RepoYak IssuesSkill profile
description: The repository-local IssuesSkill 0.1 contract layered on pinned OKF 0.2.
status: stable
sources:
  - id: google-okf-0-2
    resource: https://github.com/GoogleCloudPlatform/knowledge-catalog/blob/0e5affd0b9dafa7bc8c1648b2ee868c8c36b7975/okf/SPEC.md
specworks:
  profile_version: "0.1"
  scope: part
  part: part
  visibility: public
  origin: native
  created_at: "2026-12-04T07:38:46.0646042-05:00"
---

# Repository-local engineering profile

Part: [RepoYak](../part.md). This bundle opts into IssuesSkill profile **0.1**, based on
[Google OKF 0.2 at revision 0e5affd0b9dafa7bc8c1648b2ee868c8c36b7975](https://github.com/GoogleCloudPlatform/knowledge-catalog/blob/0e5affd0b9dafa7bc8c1648b2ee868c8c36b7975/okf/SPEC.md).
The upstream format, this local profile, software versions and source revisions are distinct.
This repository adapts the Work Item role to `SpecWorks Issue` and adds versioned Milestones.
These are local conventions, not upstream OKF types or full SpecWorks-profile adoption.

## Boundary and identity

- The bundle root is `knowledge`. Source, native skills, tests and generated sites stay outside it.
- Concept identity is the bundle-relative Markdown path without `.md`, using URI separators.
- Native Issue and Change filenames use UUID keys. Imported issues may use stable source-scoped
  keys joined by their external identity. Keep filenames when moving records; update incoming
  concept IDs and relative links because their containing paths change. Encode spaces in links.
- `Open Issues/` holds unscheduled issues. Move selected issues directly into `milestones/<version>/`
  and record `specworks.milestone` as that folder's Milestone concept ID, with a matching body link.
- Each milestone has `milestone.md`, an index, its selected issues, and `changelog/` for completed
  Change concepts. Add `release.md` only after publication. Every milestone folder is a version
  number; increment the numeric preview suffix for the next milestone (Preview.6 to Preview.7).
  A milestone version is a target, not a package publication or installed-tool version.
- `proposals/` holds proposed Change drafts, each targeting a milestone. They are not completed
  changelog entries. When work is accepted and integrated, move its draft into that milestone's
  `changelog/`, retaining its filename, and record actual integration evidence and completion.
- Assigned Issues, Changes and Releases identify their Milestone in `specworks.milestone` and a
  body link. The Milestone owns scope and target version; each Release still owns its exact
  published Change membership, including any inclusion of an earlier Change in a later release.
- `index.md` is navigation; `log.md` records bundle maintenance, not product changes or discussion.
- Every directory has an `index.md` directly listing its concepts and child directories. Use
  directory links for child sections; every concept must be reachable from the root index.
- The root index has only `okf_version: "0.2"` in frontmatter. Other indexes/logs have none.
- Every other Markdown file is a concept with explicit, parseable frontmatter and a non-empty `type`.
- Preserve unknown metadata and foreign types; this profile does not make them invalid base OKF.

## Common concept contract

Managed concepts require `type`, non-empty `title` and `description`, and OKF lifecycle `status`
in `draft`, `stable`, `deprecated`. They require `specworks.profile_version: "0.1"`, `scope`
(`part` or `implementation`), `part` (a Part concept ID or canonical absolute URI), and `visibility`
(`public`, `internal`, `restricted`). This bundle uses `part: part` and public engineering content.
A Part may reference itself. `origin` is `native`, `imported` or `derived` when supplied.

Dates, when supplied, are timezone-bearing ISO 8601 timestamps. Do not infer authors, assignees,
original creation times, approvals or historical verification. Use `tags` for labels, `sources`
for provenance, and `resource` only for an underlying canonical asset. Record generation and
verification metadata only for actual events, using the base OKF contracts.

## Type contracts

| Type | Additional required metadata | Workflow states |
| --- | --- | --- |
| `SpecWorks Part` | Common contract | No workflow state required |
| `SpecWorks Reference` | Common contract | No workflow state required |
| `SpecWorks Issue` | `kind`: bug, feature, task or epic; `state`; `milestone` when scheduled | open, in-progress, blocked, done, cancelled |
| `SpecWorks Milestone` | String `version`, `state` | planned, in-progress, completed |
| `SpecWorks Change` | `state`, `change_kind`, boolean `breaking`, `commits` list | proposed, merged, shipped |
| `SpecWorks Release` | `state`, string `version`, non-empty `components`, `changes` list, `milestone` | published, withdrawn |

Issue open/closed state belongs in `specworks.state`, never OKF `status`. An Issue contains
context, acceptance criteria, relationships and chronological discussion/history. Each history
entry has a stable event ID, actor and observed/source time when known. Preserve attribution and
earlier closure events. Record a reason for closure, cancellation or reopening; duplicates use
`duplicate_of` and a `duplicates` relation to an existing Issue. A `done` issue requires actual
acceptance evidence, not merely a commit message. Documentation tasks need not have code commits.

A Milestone records its target version and scope without inventing target dates or publication.
Its version must match its folder name. Starting or completing work is separate from publishing.
Historical milestone groups are explicitly retrospective; they do not prove historical planning.

A Change describes observable behavior, motivation, implementation/evidence links, checked revision,
compatibility/migration and relationships. `change_kind` is added, changed, deprecated, removed,
fixed or security. Proposed Changes may have empty `commits`; merged/shipped Changes require verified
full Git object IDs with repository identity. Each commit entry has `repository` (canonical URI,
or `local` before one exists) and `commit`; optional `url` and jj `change_id` are supplemental.
Use the actual integrated/squash/backport identities. A proposed relation is not proof of completion.
Only accepted, integrated Changes belong in a milestone changelog. Keep proposed drafts in proposals.

A Release owns its canonical Change membership in `specworks.changes`. Each member also has an
`includes` relation and a body link; these projections must agree. Published/withdrawn Releases
require `repository`, full `commit`, timezone-bearing `published_at`, and non-empty `publication`
evidence URIs. Record real tags/artifact coordinates/digests when known. Verify relevant Change
commits are in the release ancestry and not undone by a revert. Preserve publication facts on
withdrawal; add its reason and time. Never invent a version, publication or installation event.

## Relationships

`specworks.relations` is a list of `{relation, target}` entries. Targets are concept IDs without
`.md`; ordinary body links include `.md` and explain the relationship. Typed edges belong only at
their source; derive inverses instead of maintaining two authorities.

| Relation | Source to target |
| --- | --- |
| depends-on, parent, duplicates | Issue to Issue |
| resolves | Change to Issue |
| affects | Change to any concept |
| includes | Release to Change |
| reverts | Change to Change |
| supersedes | Release to Release |

Required local targets and body links must resolve. Dependencies must not introduce cycles. Use
`affects` for partial work rather than falsely claiming resolution. Do not erase shipped Changes
after a revert; record the reverting Change separately.

## Evidence and authority

Uncommitted implementations remain proposed; a baseline HEAD hash is not an implementation commit.
A file cannot reliably record the hash of the commit containing that very file. Once implementation
commits are fixed, record their verified full IDs in a later metadata edit. Commit creation and
history rewriting require separate authorization.

Native records are authoritative only for the work they contain. Imported public issue snapshots
remain externally authoritative until an explicit cutover. Imports must preserve source identity `(system, scope, id)`, provenance,
source states/reasons, timestamps and discussion with an explicit completeness report. Store source
URLs in `sources`/`external_refs`, not as replacement local identities. Re-import idempotently;
external-to-local cutover requires an explicit decision rather than silent dual authority.

Milestone changelog items are authoritative Change concepts, not generated summaries. The aggregate
changelog, boards and sites are derived read-only views. Keep generated output outside this root;
do not introduce an editable second tracker. Publishing, pushing, remote tracker changes, package
installation, or Pages deployment require separate authorization. A future renderer must sanitize
content, allowlist public records, reject unsafe links, preserve project base paths and exclude
private data from every output. The changelog is a generated projection; no site or deployment is introduced.

## Validation

Use an available safe YAML parser to validate all concepts, profile fields/states, unique IDs and
external keys, timezone-bearing timestamps, typed targets and body links, dependency acyclicity,
and commit/publication evidence required by their states. Inspect diffs for unintended edits and
sensitive material. Report local profile checks separately from full upstream OKF conformance;
this repository does not yet have an installed OKF conformance validator.
