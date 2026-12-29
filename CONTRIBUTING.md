# Contributing to RepoYak

RepoYak is a Spec-Works project, hosted publicly at `spec-works/RepoYak`.
The product, CLI, package, and repository use the RepoYak name. Package publication is gated
separately from source changes by the release workflow.

## Specification-first changes

Read [the host contract](docs/host-contract.md) and [specs.json](specs.json) before changing
behaviour. Use the underlying A2A, AI Catalog, and Agent Skills specifications rather than
introducing a competing protocol. Update the host contract and consumer skill when observable
behaviour changes. Describe intentional deviations and limitations explicitly.

## RFC lifecycle

RepoYak RFCs live under `rfcs/` and use the lifecycle recorded in
[the RFC registry](rfcs/index.html). Drafts may change in `rfcs/drafts/`. Publication
is an explicit reviewed move into `rfcs/published/`. Publication assigns the stable
`RFC-####` identifier, immutable-content checksum, and final registry entry. Drafts
use descriptive `draft-*` identifiers and may evolve without an implementation-drift
check.

RepoYak RFCs are local implementation contracts, not IETF publications. Reserve the
immutable RFC lifecycle for durable, independently implementable behavior such as
protocols, service boundaries, public APIs, formats, and compatibility guarantees.
Record evolving product experience and rollout work in design or product documents,
and decision history in ADRs. See [the RFC scope guidance](rfcs/README.md#scope-and-document-choice).

Published RFCs are immutable. Do not modify or delete a file in `rfcs/published/`.
Record non-normative corrections in `rfcs/errata/`; make normative changes in a
replacement RFC. Update supersession and errata status in `rfcs/index.html`, not in
the published RFC body. Run `.\scripts\verify-rfcs.ps1` before submitting RFC changes.

## Tracking work and change evidence

Use the [OKF engineering bundle](knowledge/index.md) and its [local profile](knowledge/references/work-tracking-profile.md)
for repository-native issues, milestones, proposals, completed Changes and publication evidence.
The bundle adapts IssuesSkill profile 0.1 over OKF 0.2; this is not full SpecWorks-profile adoption.
Check existing concepts before creating one and use stable UUID filenames for native Issues/Changes.
Keep unscheduled issues in `knowledge\Open Issues`. Move an issue into `milestones/<version>/`
when selected, and set its Milestone reference. Milestones use version numbers; the next target
after `0.2.0-preview.6` is `0.2.0-preview.7`. Increment the preview suffix for the next milestone.
Update the relevant Issue and proposed or completed Change when acceptance evidence changes.

Keep OKF lifecycle `status` separate from workflow `specworks.state`. Leave uncommitted Changes
`proposed` under `proposals/` with empty commit lists. After acceptance and integration, record full
implementation commit IDs and move the Change into the milestone's `changelog/`. Tests passing is
not proof of publication. Create the milestone's `release.md` only after actual publication, with
verified source, artifacts and included Changes. A target milestone does not authorize publication.

Keep source, tests, native skills, operational ledgers and generated sites outside `knowledge`.
Do not add private workspace content or session transcripts. Navigation indexes and the maintenance
log are not editable trackers or changelogs. Future boards/sites must be derived, read-only views.
Creating local records does not authorize remote tracker edits, commits, publication or installation.
Validate YAML frontmatter, profile states, typed/body links, dependency cycles and evidence according
to the local profile before reporting a tracking update complete.

## Local checks

With the .NET 10 SDK, from the repository root:

```powershell
dotnet test .\RepoYak.sln
.\scripts\verify-rfcs.ps1
git diff --check
```

Tests use temporary workspaces and fake inference runtimes. Never require private credentials
or a live Copilot account in normal CI. For live checks, use isolated workspaces and ports;
do not rotate real users' sessions or terminate unrelated processes.

See the README for publishing a self-contained executable. Preserve per-agent session/task
isolation, lazy runtime startup, explicit session rotation, and HTTP+JSON streaming.

For NuGet-tool changes, also follow [tool packaging and release](docs/nuget-tool.md) and run the
disposable installation/runtime handshake check. Keep Windows x64 and ARM64 assets in their
respective RID packages; packaging success alone does not prove an installed command works.

## Contributions and licensing

Submit changes through a pull request with the requested behaviour, relevant specification links,
compatibility implications, and verification evidence. Contributions are under the [MIT license](LICENSE).
Do not commit workspace knowledge, private ledger state, credentials, local session transcripts,
or generated binary bundles.

## Reporting security issues

For a suspected vulnerability, contact the repository owner privately rather than disclosing
secrets or exploit details in a public issue. No dedicated security-reporting address or supported
version policy is established yet. Loopback binding is not an authentication or sandbox guarantee.
