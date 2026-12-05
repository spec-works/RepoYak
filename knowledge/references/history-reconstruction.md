---
type: SpecWorks Reference
title: Historical reconstruction scope and gaps
description: Evidence boundary for imported public issues, historical package releases
  and the derived changelog.
status: stable
sources:
- id: github-repository
  resource: https://github.com/spec-works/RepoYak
- id: nuget-repoyak
  resource: https://www.nuget.org/packages/SpecWorks.RepoYak.Cli
- id: nuget-repoagenthost
  resource: https://www.nuget.org/packages/SpecWorks.RepoAgentHost.Cli
specworks:
  profile_version: '0.1'
  scope: part
  part: part
  visibility: public
  origin: derived
  created_at: '2026-12-04T12:47:50.820190+00:00'
---

# Reconstruction scope and provenance

Part: [RepoYak](../part.md). This is an evidence report, not another issue list or product changelog.

## Observed sources

- The public GitHub repository returned four issues (2, 6, 7, 9), all open; all current issue
  bodies, the one visible comment, labels, assignments, milestones and available timeline pages
  were captured. No pagination was truncated. Issue creation/update timestamps and authors retain
  their source meanings. The current mutable body is not a claim to have captured all prior edits.
- GitHub returned two published Releases: Preview.5 and Preview.6, with matching tag/source commits.
- Official NuGet SemVer 2 registration metadata plus each downloaded manifest package's embedded
  repository commit establishes six publications: RepoAgentHost Preview.1-3 and RepoYak Preview.4-6.
  The earlier releases lack GitHub Release records; absence there was not treated as absence of publication.
- The local Git integration graph, source snapshots/diffs and merged PR identities were inspected.
  Fifteen meaningful historical Changes were reconstructed, rather than turning every commit into a Change.
  Version-only preparation, CI path fixes and ancestry-only merges are source evidence, not separate product features.
- PR 8 remains unmerged. Its approved-extension proposal is not recorded as shipped simply because
  the earlier extension-startup opt-out mitigation shipped. GitHub issue 7 remains open.

## Authority and completeness

The four imported issue snapshots keep `specworks.import.authority: external`; this is not a
silent migration/cutover or permission to close/update GitHub issues. Native records own new local
work. Future re-import must join by `(github, spec-works/RepoYak, issue number)` and detect conflicts,
not create title-based duplicates or overwrite later local edits.

Prior body revisions, deleted/redacted discussion and attachment bytes were not retrieved or
reconstructed. Relative links/issue mentions inside imported source text are preserved verbatim
in fences, not rewritten to invented local files. The source issue 9 specification paths are not
established in the current checkout. No missing author, test result or closure was invented.

Publication facts concern the manifest packages and, where available, GitHub Release events.
All included Change commits are verified ancestors of the matching release sources. Package
renames are explicit. RID asset contents/digests, old installed runtimes and historical acceptance
tests were not independently rerun. A lookup of SpecWorks.AgentDock.Cli returned no registration;
earlier AgentDock publication remains unestablished, not asserted never to have happened.

The current dirty working tree based on `f09f1d06095d931aa420d3ab053075eee44ec3a4` passed 223 tests
on 2026-12-04. That is not an immutable implementation commit or a historical release test run.
No package, tag, remote issue, repository setting, installed tool or running host was changed.

## Changelog projection

The [changelog](../../docs/changelog.md) is a generated, read-only projection of the Issue,
Change and Release concepts, not an independently maintained authority. Correct concepts first
and regenerate the view using the Issues skill. Membership is owned by Release concepts and
cross-checked with typed includes relations and body links. Proposed working-tree Changes are
shown separately from published history. No website or deployment workflow was created.
