<!-- Generated from knowledge concepts. Do not edit; update concepts and regenerate using the Issues skill. -->
# RepoYak changelog

Derived from the [OKF engineering bundle](../knowledge/index.md). Release concepts own membership and publication facts;
Change concepts own behavior and commit evidence. This view is not an editable second changelog authority.

Historical entries are reconstructed from NuGet publication metadata, embedded package source commits and GitHub Releases.
They do not claim historical tests were rerun. See [coverage and gaps](../knowledge/references/history-reconstruction.md).

Proposed Changes remain in [proposals](../knowledge/proposals/) and are not completed changelog entries.

## Milestone 0.2.0-preview.7 (not published)

[Milestone scope and issues](../knowledge/milestones/0.2.0-preview.7/milestone.md).

- [SDK slash-command filtering](../knowledge/milestones/0.2.0-preview.7/changelog/change-0f098dae-e6d6-4a6e-9773-a3c125415e57.md) Reject top-level slash-prefixed work before SDK/session side effects while preserving prose and pending-input data.
  Implementation: [`9ce7cf3dcce6`](https://github.com/spec-works/RepoYak/commit/9ce7cf3dcce648f0cb08b21b3c2b4e9f9d5087d8).
- [Idle summaries and durable session retirement](../knowledge/milestones/0.2.0-preview.7/changelog/change-45b1ba6a-5b9b-4c81-9783-11d281eddf5a.md) Replace request-path isolated synthesis with outgoing-session summaries after the workday ends and an idle hour.
  Implementation: [`9ce7cf3dcce6`](https://github.com/spec-works/RepoYak/commit/9ce7cf3dcce648f0cb08b21b3c2b4e9f9d5087d8).
- [Bounded history recall and deterministic analytics](../knowledge/milestones/0.2.0-preview.7/changelog/change-d2f6b8cc-f7b1-49c3-9c37-cae7473a1c62.md) Add owner-scoped public-history tools with date policy, source provenance and bounded results.
  Implementation: [`9ce7cf3dcce6`](https://github.com/spec-works/RepoYak/commit/9ce7cf3dcce648f0cb08b21b3c2b4e9f9d5087d8).

## SpecWorks.RepoYak.Cli 0.2.0-preview.6

Published `2026-11-28T17:12:57.393+00:00`. [Release evidence and migration notes](../knowledge/milestones/0.2.0-preview.6/release.md). [Source `f09f1d06095d931aa420d3ab053075eee44ec3a4`](https://github.com/spec-works/RepoYak/commit/f09f1d06095d931aa420d3ab053075eee44ec3a4).

- **Added**: [Physical session registry and public history projections](../knowledge/milestones/0.2.0-preview.6/changelog/change-0b1915e2-25c4-48ff-abac-ae63e3c0e56b.md) **Compatibility change.** Persist session lifecycle, predecessor links, task execution binding and sanitized public message projections.
  Implementation: [`708bc0d6e048`](https://github.com/spec-works/RepoYak/commit/708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75).
- **Changed**: [Workspace and persona naming without agent-profile files](../knowledge/milestones/0.2.0-preview.6/changelog/change-9b0c2295-76b8-48e1-9d06-0eeb29ce1bd3.md) **Compatibility change.** Remove RepoYak-specific agent-profile identity files and derive public names/automatic IDs from explicit IDs, personas and folders.
  Implementation: [`708bc0d6e048`](https://github.com/spec-works/RepoYak/commit/708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75).
- **Changed**: [AI Catalog 1.0 output with compatible parsing](../knowledge/milestones/0.2.0-preview.6/changelog/change-7919617b-1139-4443-bcca-658863e6d558.md) Upgrade SpecWorks.AiCatalog to 0.8.0 and generate catalog version 1.0 while accepting 0.9 and 1.0.
  Implementation: [`708bc0d6e048`](https://github.com/spec-works/RepoYak/commit/708bc0d6e0483e9b8c77ce7e16f8edad7a90fa75).

## SpecWorks.RepoYak.Cli 0.2.0-preview.5

Published `2026-11-27T22:03:20.987+00:00`. [Release evidence and migration notes](../knowledge/milestones/0.2.0-preview.5/release.md). [Source `9c1ea753f714f9b222e4f2389536d8ae0238c283`](https://github.com/spec-works/RepoYak/commit/9c1ea753f714f9b222e4f2389536d8ae0238c283).

- **Changed**: [AI Catalog library and AIR identifiers](../knowledge/milestones/0.2.0-preview.5/changelog/change-05a2486b-da16-4bd3-abeb-32d0542c3b7d.md) **Compatibility change.** Use the AI Catalog library for discovery documents and stable AIR agent identifiers.
  Implementation: [`ef3b26640396`](https://github.com/spec-works/RepoYak/commit/ef3b26640396b7746993bcfef4dd51192f874aff).
- **Added**: [Local MCP sign-in, interactive input and non-Git workspaces](../knowledge/milestones/0.2.0-preview.5/changelog/change-223d5939-d463-472a-94d9-e95bdafe152f.md) Support local MCP OAuth and task input/elicitation continuations, and allow ordinary local folders without Git.
  Implementation: [`f0ed2345c103`](https://github.com/spec-works/RepoYak/commit/f0ed2345c1036be1106f26da640aaa8344ab156e).
- **Fixed**: [Disable unsupported standalone extension startup](../knowledge/milestones/0.2.0-preview.5/changelog/change-7331956e-8cf5-4529-b928-b75332e4730c.md) Avoid standalone extension initialization failures by explicitly opting out on session create and resume.
  Implementation: [`f0ed2345c103`](https://github.com/spec-works/RepoYak/commit/f0ed2345c1036be1106f26da640aaa8344ab156e).
  Affects [Headless Copilot session startup fails while initializing standalone extensions](../knowledge/Open Issues/issue-github-7.md).
- **Added**: [Durable task history with explicit volatile opt-out](../knowledge/milestones/0.2.0-preview.5/changelog/change-aecaff9c-3fa9-4eda-bfd8-bd4ef20bfee4.md) Persist owner-scoped tasks, transitions and sanitized public snapshots in SQLite and reconcile interrupted work without replay.
  Implementation: [`703f63c80b22`](https://github.com/spec-works/RepoYak/commit/703f63c80b22ad34a8a5afa8845b90b4a8690405).

## SpecWorks.RepoYak.Cli 0.2.0-preview.4

Published `2026-11-09T02:17:28.617+00:00`. [Release evidence and migration notes](../knowledge/milestones/0.2.0-preview.4/release.md). [Source `80b3460089a7d0641e4405eb00d704f0ccbbe861`](https://github.com/spec-works/RepoYak/commit/80b3460089a7d0641e4405eb00d704f0ccbbe861).

- **Added**: [macOS native tool packages and verification](../knowledge/milestones/0.2.0-preview.4/changelog/change-bc46fc60-e592-454a-b537-0a7f994bad48.md) Add macOS x64/ARM64 tool packaging, native installation checks and Unix management-pipe path handling.
  Implementation: [`09f6a48b99c9`](https://github.com/spec-works/RepoYak/commit/09f6a48b99c9ac313a459e91805d3119fbeb7638).
- **Changed**: [Discover configured MCP capabilities](../knowledge/milestones/0.2.0-preview.4/changelog/change-8ea01aa5-5053-4989-87f2-ea350289a1b3.md) Enable supported Copilot configuration discovery and remove host-imposed MCP server-name exclusions.
  Implementation: [`575cc78553e1`](https://github.com/spec-works/RepoYak/commit/575cc78553e1e2481faf6f9340fde49d9f102d2e).
- **Changed**: [RepoYak product, command and package identity](../knowledge/milestones/0.2.0-preview.4/changelog/change-956ec9ee-91ed-4d15-be28-aa470c9abcd1.md) **Compatibility change.** Rename RepoAgentHost to RepoYak, change the command to repoyak and publish SpecWorks.RepoYak.Cli.
  Implementation: [`80b3460089a7`](https://github.com/spec-works/RepoYak/commit/80b3460089a7d0641e4405eb00d704f0ccbbe861).

## SpecWorks.RepoAgentHost.Cli 0.2.0-preview.3

Published `2026-11-07T20:46:44.79+00:00`. [Release evidence and migration notes](../knowledge/milestones/0.2.0-preview.3/release.md). [Source `d933a948f9fc52edac9112b7090ce268532693cb`](https://github.com/spec-works/RepoYak/commit/d933a948f9fc52edac9112b7090ce268532693cb).

- **Added**: [Named catalogs and explicit host configurations](../knowledge/milestones/0.2.0-preview.3/changelog/change-7ac20799-80b2-44b1-b3da-9a3a4a49dd89.md) Add shared named catalogs and config-selected host registries without creating independent sessions for catalog membership.
  Implementation: [`d933a948f9fc`](https://github.com/spec-works/RepoYak/commit/d933a948f9fc52edac9112b7090ce268532693cb).

## SpecWorks.RepoAgentHost.Cli 0.2.0-preview.2

Published `2026-11-07T15:20:21.847+00:00`. [Release evidence and migration notes](../knowledge/milestones/0.2.0-preview.2/release.md). [Source `6966b49d20a7044c4eed2cf5e72f8916283fcb4b`](https://github.com/spec-works/RepoYak/commit/6966b49d20a7044c4eed2cf5e72f8916283fcb4b).

- **Changed**: [Separate host startup from agent registration](../knowledge/milestones/0.2.0-preview.2/changelog/change-c241f164-119b-4e84-9dcf-f823ca4ef09e.md) **Compatibility change.** Separate host lifecycle from registration, allow an empty host and preserve failed task outcomes rather than reporting false success.
  Implementation: [`6966b49d20a7`](https://github.com/spec-works/RepoYak/commit/6966b49d20a7044c4eed2cf5e72f8916283fcb4b).

## SpecWorks.RepoAgentHost.Cli 0.2.0-preview.1

Published `2026-11-04T23:59:23.263+00:00`. [Release evidence and migration notes](../knowledge/milestones/0.2.0-preview.1/release.md). [Source `01af3b712eefa65cb9f457c125fd1d3da89871cf`](https://github.com/spec-works/RepoYak/commit/01af3b712eefa65cb9f457c125fd1d3da89871cf).

- **Added**: [Workspace-grounded multi-agent A2A hosting](../knowledge/milestones/0.2.0-preview.1/changelog/change-56f86aeb-5063-4651-9fb2-eac29bae37df.md) Introduce the workspace-grounded A2A host, independently registered agents, discovery and Windows tool distribution.
  Implementation: [`58690ea72506`](https://github.com/spec-works/RepoYak/commit/58690ea725067cf71e8c225fb713cb71f38e05e2), [`cc24d448520a`](https://github.com/spec-works/RepoYak/commit/cc24d448520af3596feed670a67a5193a8b2d13f).
- **Added**: [Agent Plugins distribution](../knowledge/milestones/0.2.0-preview.1/changelog/change-88b8b440-aaa3-4c38-becf-ffe0a54403dd.md) Package the host and consumer skill as an Agent Plugins-compatible plugin while retaining the executable/tool distribution.
  Implementation: [`672c9f9ef3f7`](https://github.com/spec-works/RepoYak/commit/672c9f9ef3f7b8de9c9c9bdfd6f001c1ef087de3).
- **Changed**: [RepoAgentHost package and internal naming](../knowledge/milestones/0.2.0-preview.1/changelog/change-86379ba0-87d3-4b7b-97e5-4d54979a12fd.md) **Compatibility change.** Rename AgentDock to RepoAgentHost with the rahcli command and complete the solution/project/namespace rename.
  Implementation: [`1eb72ab9f00a`](https://github.com/spec-works/RepoYak/commit/1eb72ab9f00a1742ce27cc31df61b5b2b9e9c676), [`01af3b712eef`](https://github.com/spec-works/RepoYak/commit/01af3b712eefa65cb9f457c125fd1d3da89871cf).
