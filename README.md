# RepoYak

**Let your repos speak for themselves.**

RepoYak is a Spec-Works project that turns a local folder into an independently addressable
A2A agent. The repository supplies its knowledge, instructions, skills, and MCP capabilities:
the repo is the agent.
One host manages multiple repository agents, each with its own identity and persistent session.

With RepoYak installed and Copilot authenticated, start an agent for the current repository:

```powershell
repoyak .
```

RepoYak is currently incubated in the public
[spec-works/RepoYak repository](https://github.com/spec-works/RepoYak).
The repository is hosted by the `spec-works` organisation. Formerly called RepoAgentHost
(and earlier AgentDock), the project is now RepoYak and its CLI is `repoyak`.
The GitHub repository is `spec-works/RepoYak`; local checkout paths remain unchanged.

The [host contract](docs/host-contract.md) documents RepoYak-specific behaviour.
[specs.json](specs.json) links the underlying specifications in the Spec-Works linkset convention.
See [contributing](CONTRIBUTING.md) and the [MIT license](LICENSE).

Repository-native issues, milestones and change evidence live in the [OKF engineering bundle](knowledge/index.md),
using the local IssuesSkill profile. Source implementation, integration and publication are tracked separately.
The [generated changelog](docs/changelog.md) projects reconstructed releases and completed milestone Changes.

Implementation contract: [RFC-0003: Persistent Task and Session History](rfcs/published/rfc-0003.html),
the published [RepoYak A2A host RFC](rfcs/published/rfc-0001.html), the draft
[secret management](rfcs/drafts/secret-management.html), plus
[authenticated A2A agents](rfcs/drafts/authenticated-a2a.html), and the
[RFC registry](rfcs/index.html),
grounded in the imported [Agents, Tasks, and Sessions design note](docs/design-notes/agents-tasks-and-sessions.md).
The durable task archive, physical-session registry, date-addressable recall, and opt-in daily rotation
with memory synthesis are implemented in source. Installed Preview.6 lacks recall and daily compaction.

This is an **incubating host/tool**, not a published conformant Spec-Works part.
[ADR 0001](adr/0001-spec-works-incubation.md) records the affiliation and staging exceptions.

A local multi-agent A2A host backed by the Microsoft Copilot SDK for .NET
(packaged as `Microsoft.Copilot.SDK`). Each configured workspace
supplies an agent's knowledge, instructions, skills, and descriptive identity. Each agent owns a
persistent Copilot session and a separate A2A task store. Workspaces can be ordinary document
folders or Git repositories. Git support is detected from a `.git` file or directory at the
workspace root; it is not a registration requirement.

The host source repository and the grounding repository are separate. No portfolio content is
copied into this repository.

## Install as a .NET tool

The repository builds `SpecWorks.RepoYak.Cli`, invoked as `repoyak`.
The tool packages target **Windows and macOS, x64 and ARM64**. A small manifest package selects the
matching RID package, which includes both the .NET/ASP.NET runtimes and the SDK's Copilot runtime
assets. Installation requires the **.NET 10 SDK or later** for platform-specific tool support;
no separate .NET runtime or Copilot executable is required after installation.

Install the RepoYak preview from NuGet.org after its release workflow completes:

```powershell
dotnet tool install --global SpecWorks.RepoYak.Cli --version 0.2.0-preview.8
repoyak start
```

To build a candidate from an authorized checkout and install it into a disposable tool directory:

```powershell
dotnet pack .\src\RepoYak.Api\RepoYak.Api.csproj -c Release `
  -p:Version=0.2.0-preview.8 --output .\artifacts\packages
dotnet tool install SpecWorks.RepoYak.Cli --version 0.2.0-preview.8 `
  --tool-path .\artifacts\preview7-test-tool --add-source .\artifacts\packages
.\artifacts\preview7-test-tool\repoyak.cmd --version
.\artifacts\preview7-test-tool\repoyak.cmd start `
  --config .\artifacts\preview7-test-host.json --port 5087
```

Keep all five generated packages together: the manifest plus `.win-x64`, `.win-arm64`,
`.osx-x64`, and `.osx-arm64`
packages. Do not install the RID packages directly. See [tool packaging and release](docs/nuget-tool.md)
for the local verification command and the gated publication workflow.
Choose a free test port and fresh configuration/workspaces; do not replace a running global
installation or open production history with the candidate. Stop and back up production state
before any separately authorized upgrade, because Preview.6 cannot read schema 3.

### Build and run on macOS

From the checkout, build a self-contained Apple Silicon CLI:

```bash
export TMPDIR="$(cd "${TMPDIR:-/tmp}" && pwd -P)/"
dotnet test RepoYak.sln -c Release
dotnet publish src/RepoYak.Api/RepoYak.Api.csproj \
  -c Release -r osx-arm64 --self-contained true -o artifacts/osx-arm64
./artifacts/osx-arm64/repoyak --version
./artifacts/osx-arm64/repoyak start
```

Use `osx-x64` for an Intel Mac. Keep the entire publish directory, including `runtimes` and
hidden plugin files; `repoyak` alone is not the distribution. Once built, this directory needs
neither a separate .NET runtime nor a separately installed Copilot executable.

Leave the host running and use a second terminal to `add`, `list`, `remove`, or `stop` via the
same executable. `start --background` remains Windows-only. No macOS launch agent is installed.
The default macOS state path is under the .NET `LocalApplicationData` directory; use
`--config /absolute/path/host.json` for an explicit location, with runtime state in
`host.json.state`. Workspace paths must be physical paths without symbolic-link ancestors.

For a local NuGet tool installation and its disposable smoke check, see
[tool packaging and release](docs/nuget-tool.md). Public release and Mac signing/notarization
are separate from building locally.

## Requirements

- .NET 10 SDK to build from source or install the NuGet tool
- A GitHub Copilot subscription and a Copilot SDK runtime authenticated for your account
- The `a2a` CLI for A2A discovery and smoke tests

### Local secrets

Do not put credentials in a workspace, `agents.json`, `history.db`, prompts, or process command-line
arguments. RepoYak's `secret` commands provide opaque `secret://namespace/name` references and never
offer a command that prints a value:

```powershell
repoyak secret set secret://mcp/github/token
repoyak secret set secret://mcp/github/token --stdin
repoyak secret list
repoyak secret delete secret://mcp/github/token
```

Interactive `set` hides input. With `--stdin`, RepoYak reads the value from standard input and
removes one final line ending. Persistent values use the current user's Windows Credential Manager
or macOS Keychain. A development or deployment environment may instead provide a read-only variable
such as `REPOYAK_SECRET_MCP_GITHUB_TOKEN`; punctuation is escaped to keep environment names
unambiguous. The secure store is checked before the environment, and `set` and `delete` always target
the secure store. Linux currently has no persistent provider.

This is host-only infrastructure: the commands do not use the management pipe or an HTTP endpoint,
`list` returns references rather than values, and no agent tool can read the store. No automatic
injection into MCP servers or agent processes is implemented yet. Resolve values only at a trusted
host/tool boundary and redact them before logging or archiving output. See the
[host contract](docs/host-contract.md#host-local-secret-store) for the security boundary and limits.

The application binds only to `127.0.0.1`. Its A2A endpoint is unauthenticated. Tool permission
requests are approved automatically so the headless agent can edit repository files and run local
commands as the service account. Any local process that can reach the endpoint can therefore make
those changes. Use only with a trusted local caller and repository; do not expose it beyond loopback
without adding authentication and an approval mechanism.

## Run locally

From the repository root, `run.ps1` restores the persisted agent registrations:

```powershell
.\run.ps1
```

Pass another local folder path directly when needed:

```powershell
.\run.ps1 -RepositoryPath "D:\github\some-repository"
```

An initial repository path is optional when starting the host. It seeds a new registry only;
otherwise `start` restores saved registrations, or creates an empty registry on first run.
Workspace paths are not read from an environment variable. The folder name supplies the friendly agent ID:
`Portfolio` becomes `portfolio`, `AI Catalog` becomes `ai-catalog`.

### Host and agent lifetimes

The host is an ordinary application. **No Windows Service, installation, or service
manager is involved.** `start` runs in the foreground by default. Use `start --background` on
Windows to detach it; logs are appended to `host.log` in the host state directory. A Windows host
shows the RepoYak yak/branch logo as a notification icon while it is running. Its tooltip reports the number of ready,
listening agents, and clicking the icon opens the current status popup. The icon remains in
sync as agents are added or removed. `serve` remains a foreground alias. Use other CLI
invocations to manage agents or shut down the host:

```powershell
# Terminal 1: start the host; Ctrl+C shuts down the host and all its agents.
.\publish\win-arm64\repoyak.exe start

# Terminal 2: register another workspace and start its agent in the running host.
.\publish\win-arm64\repoyak.exe add "D:\github\darrelmiller\ai-catalog"
.\publish\win-arm64\repoyak.exe add "D:\github\another\portfolio" --id another-portfolio
.\publish\win-arm64\repoyak.exe add "D:\github\darrelmiller\margo" --id assistant --persona margo
.\publish\win-arm64\repoyak.exe list
.\publish\win-arm64\repoyak.exe remove another-portfolio
.\publish\win-arm64\repoyak.exe stop
```

`start` and `stop` control the **host**. `stop` shuts down all agents but preserves their registrations.
`add` and `remove` manage **agents** in an already running host. `remove` cancels and joins
outstanding A2A work before unregistering the agent. It does not delete workspace
files or saved session state. Re-registering the same ID and workspace resumes its saved session.
Other agents continue serving while registrations change.

Registration does not start a Copilot CLI process or load a conversation. The host owns **one shared
Copilot runtime**, started lazily on the first work request or explicit `/new-session`. Concurrent
first requests are serialized only for runtime initialization, so they cannot spawn duplicate
processes. Each agent creates/resumes its own session with its own workspace, skills, configuration,
and event subscription; requests target that session object, never a global "current session".
Different agents can execute concurrently on the shared runtime.

Stopping an agent disposes only its session, not the shared runtime or other agents' sessions.
The shared runtime is disposed when the host shuts down. Loaded sessions currently stay resident
until their agent stops, `/new-session` replaces them, or the host shuts down; idle eviction and a
multi-runtime pool are not implemented. A runtime failure affects all agents sharing it and is
reported; there is no silent session replacement or automatic failover.

Equivalent development commands:

```powershell
.\run.ps1 -Command start -Background
.\run.ps1 -Command add -RepositoryPath "D:\github\darrelmiller\ai-catalog"
.\run.ps1 -Command add -RepositoryPath "D:\github\another\portfolio" -AgentId another-portfolio
.\run.ps1 -Command list
.\run.ps1 -Command remove -AgentId another-portfolio
.\run.ps1 -Command stop
```

IDs are 1-64 lowercase ASCII letters/digits separated by single hyphens. Automatic IDs use the
folder name, prefixed with the persona when configured: `--persona margo` in `portfolio` produces
`margo-portfolio`. README headings do not affect IDs. Duplicate IDs and duplicate workspace paths are
rejected; supply `--id` to distinguish repositories with the same folder name. An ID is not a
Copilot session ID.

Registrations persist under `%LOCALAPPDATA%\AgentDock\hosts\port-5080\agents.json` by default.
The legacy `AgentDock` state directory, management pipe prefix, and catalog host URN are intentionally
retained for compatibility. Renaming does not move saved sessions or create new runtime identities.
Agent catalog identifiers now use `urn:air:{hostId}.localhost:{agentId}` as described below.
Existing `REPOSITORY_AGENT_PORT` and `REPOAGENT_*` configuration names remain supported.
The executable/package rename does not provide a `rahcli` alias. When moving from the old .NET
tool, stop the host before uninstalling `SpecWorks.RepoAgentHost.Cli` and installing
`SpecWorks.RepoYak.Cli`; see [migration instructions](docs/nuget-tool.md#migrating-from-repoagenthost).
The initial path seeds a new registry only; on subsequent host starts the saved registrations are
restored, including the absence of agents previously removed. Agents that fail to start are shown
by `list` with their error, but are excluded from discovery. Remove and re-add to retry them.

Without an explicit initial path, there is no default agent or root A2A alias. Discover agents
through `/catalog` and use their `/agents/{id}` URLs. Passing an initial path retains the legacy
root aliases for that workspace; the host never guesses a default from the catalog.

CLI control uses a local named pipe restricted to the same OS user as the host. There is **no
HTTP administration API** or management token. An optional `REPOAGENT_ALLOWED_ROOTS` setting
(semicolon-separated absolute paths) restricts which workspaces may be registered. Without it,
the same-user CLI may register any supported local workspace. Paths through junctions or symbolic
links are rejected.

The A2A agent card does not expose its workspace provider. Its public display name is the
explicitly supplied registration ID: use `--id` when adding an agent to choose its name.
When omitted, RepoYak generates a `persona-folder` ID and displays `persona(folder)`, or uses just
`folder` when no persona is configured. The naming choice is saved as `idWasExplicit` and survives
restart and catalog membership changes. Existing registrations without that field use their saved
IDs as names. README headings do not override the name.
The description comes from the root `README.md` first prose
paragraph, or a generic description if unavailable. RepoYak does not read `agent-profile.json`
or create its own configuration/state files in the workspace; host configuration and state stay
outside it by default. The runtime supplies the A2A endpoint and protocol fields.

By default, the server listens on `http://127.0.0.1:5080`. Override the port with
`REPOSITORY_AGENT_PORT` and the model with `REPOSITORY_AGENT_MODEL`. If no model is configured,
the Copilot runtime selects its default model.

Use the same `REPOSITORY_AGENT_PORT` for host and CLI commands. Separate ports address separate
hosts. `REPOAGENT_STATE_DIRECTORY` overrides the host's registry and session-state directory;
one process may own a registry directory at a time.

### Named catalogs and a configurable registry

One host can expose multiple catalogs on the same port. Agents are registered once at
`/agents/{id}`; catalogs reference those shared agents and do not create additional sessions.
`/catalogs/{name}` serves a named AI Catalog document. `/catalog` remains an alias for
`/catalogs/default`. Catalog names follow the same lowercase hyphen-separated rules as agent IDs.

### Task persistence and session policy

Task snapshots, caller messages, result artifacts, and state transitions persist by default in
`<host-state>\history.db`. History is scoped to the durable host ID, agent ID, and canonical
workspace, not the catalog or public AIR identifier. It survives restart, unregister/re-register
of the same binding, and `/new-session`. Reusing an ID for another workspace does not expose old tasks.

```powershell
repoyak start --no-persistent-tasks --config "D:\agents\host.json"
repoyak start --default-session-mode single --config "D:\agents\host.json"
repoyak add "D:\knowledge\project" --session-mode single --config "D:\agents\host.json"
```

`--no-persistent-tasks` saves `persistentTasks: false` in the host configuration. In-memory mode
does not load, migrate, or delete an existing ledger, and new tasks in that mode are not archived.
To re-enable persistence, stop the host, set `persistentTasks` to `true` in its JSON configuration,
then restart. CLI startup settings override the saved values and are persisted, including in
background mode. Old configurations default to persistence enabled and single sessions.

The host's `defaultSessionMode` and each registration's optional `sessionMode` accept `single` or
`daily`. Agent `list` output reports the requested `sessionMode` and `effectiveSessionMode`.
**Daily rotates between tasks and synthesizes source-linked memory when persistent history is enabled.**
Without persistence, effective mode remains `single` with a warning. Change saved policies while stopped, or use an
override when registering an agent; adding catalog membership cannot change its policy.

After a crash, unfinished tasks become Failed with an outcome-unknown explanation, retaining
partial results. Commands are never replayed. Storage failure prevents durable success acknowledgements
and further admission until repair/restart. SQLite uses transactional writes, FULL synchronous
durability, and a five-second busy timeout. Keep live history on local disk.
OAuth links/details are filtered from snapshots and transitions; live pending sign-in links remain
in memory. User-pasted secrets cannot be reliably redacted. History has no automatic expiry,
encryption, or new per-caller security boundary. Public export/deletion controls
are not implemented yet; back up only while stopped or through a
consistent SQLite backup, not by copying a live database file.

In persistent mode, schema version 2 also records physical SDK sessions, their prepared/active/closed/
abandoned lifecycle, resume availability, and the actual execution segments of each task. A task binds
after its agent's turn gate selects the session and before SDK submission; caller context IDs never
select sessions. Rotation atomically switches the ledger's active reference and retains prior records.
Crash recovery abandons uncommitted preparation and marks open segments outcome-unknown, without
inventing an execution end time. Stopping the host disconnects a session rather than closing its history.

Existing `active-session.txt` pointers are imported idempotently with unknown start dates and SDK
availability until resume succeeds. The ledger becomes the active-reference authority; the pointer
and its `.ledger` marker are compatibility mirrors. Volatile-mode session changes remove the marker,
so re-enabling persistence imports the latest pointer instead of resuming a stale archived selection.
An unavailable SDK conversation does not erase task results or silently create a replacement.

The session history projection contains sanitized public task messages and result artifacts with
source-kind labels and first-observed UTC timestamps. Its coverage is `public-task-projection-only`:
it is not a full SDK transcript, archive of tool/reasoning events, or backfill of pre-upgrade messages.
Persistent agents receive five read-only model tools on session creation and resume:

| Tool | Result |
|---|---|
| `list_history_sessions` | Physical sessions with dated observations; session keys for reading |
| `search_history` | Literal public-text search, task-state/date filters, task IDs and excerpts |
| `read_history` | Public messages by exact task ID or session key, with provenance and clipping flags |
| `history_statistics` | Distinct created/active-in-the-period tasks, terminal outcomes, sessions and public-message counts |
| `recall_daily_memories` | Latest source-matching daily summaries, with version, references and unavailable-day labels |

These are agent tools, not new CLI commands or HTTP session endpoints. They read sanitized disk
records within the agent's host/ID/workspace scope; they cannot select another owner, resume old
sessions, replay work, or access private app history. The model is instructed to cite task/session
references, distinguish missing coverage, and treat historical text as evidence rather than authority.

Inclusive absolute `yyyy-MM-dd` ranges become half-open UTC intervals. Omitted dates select the
last 30 local days; ranges are limited to 366 days. Calendar days use midnight; `dateMode: workday`
uses the host's saved `historyWorkdayCutoff` (`HH:mm`, default `00:00`). The saved `historyTimeZone`
defaults to the operator's local timezone on first startup and accepts supported Windows or IANA IDs.
Stop the host before editing these fields. Changing query policy does not rewrite historical UTC
observations or rotate sessions. DST gaps advance to the first valid civil minute; folds use the earlier instant.

Session pages contain at most 20 rows; search/read pages at most 10. Follow `nextOffset` (offset
0-10000); literal text is limited to 200 characters and each excerpt/message to 1200. Search includes
retained public projections and snapshots, not structured data; case folding is ASCII-only. Offset
paging can shift while history changes; `paginationLimited` distinguishes the offset cap from exhaustion.
Undated imported sessions are not assigned artificial dates;
unbound old tasks remain readable from their snapshots with unknown message observation times.
Activity means observed transitions, segment boundaries, or public messages, not an inferred session
lifetime. Terminal counts use the first durable terminal observation, not SDK completion or caller
acceptance. Full SDK transcripts and pre-upgrade backfill are not added.

### Daily rotation and memory synthesis

Enable `--default-session-mode daily` for the host or `--session-mode daily` for an agent. `single`
remains the default and performs no automatic rotation or synthesis. Daily mode uses the saved
timezone/workday cutoff (midnight by default). After the outgoing workday ends, an in-process timer
checks once a minute for one hour without received tasks and no active/queued turn. Tasks arriving
across midnight keep using the outgoing conversation until that idle window. Pending turns,
including input/sign-in, are never interrupted. The host summarizes and retires the outgoing session;
only the next task creates its replacement. Same-day restart resumes existing work; a restart
conservatively starts a fresh idle hour. Idle days create no replacement sessions. Unassigned
single/legacy sessions retire after the startup workday and idle hour, without inventing a past date.
An explicit `/new-session` in daily mode records the current workday, too.

Synthesis is an internal "summarize this session" turn in the outgoing conversation, not a separate
history session. Tool hooks deny all tools and the permission handler rejects requests during
maintenance; no caller progress/input/sign-in is emitted. The prompt requires facts supported by
sanitized public evidence with source references, while the model also has its existing conversational
context. One summary covers the outgoing session's assigned workday; cross-boundary activity stays
searchable under its actual dates. There is no request-path synthesis or historical model catch-up.
New work cancels maintenance and resumes the outgoing session after bounded abort cleanup (up to
five seconds), rather than waiting for summary generation. A summary send is capped at 20 seconds
within a 30-second budget; retirement cleanup is separately capped at five seconds.
Evidence is capped at 20 tasks, 40 sources and an 18000-character
serialized-source budget; truncated sources and unfinished tasks mark coverage incomplete. Model
output must contain at most eight facts of 400 characters, each citing one to three allowed sources.

Schema version 3 stores immutable session-day/policy assignments and versioned `daily_memories`
outside the workspace. Source changes invalidate old summaries. Failed inference or invalid output
leaves raw history available and permits retirement with explicit fallback; retired sessions are
not reopened for catch-up or retries. Canceled maintenance saves no failed version and tries again
only after another idle hour. Storage failures still
fail closed. Source-task deletion removes its derived memory versions. Counts never use summaries.

New turns receive at most three recent summaries within a 12000-character budget, with source
metadata rather than a copied transcript. Older context remains accessible through memory/history
tools; selection is recency-based, not semantic relevance ranking. Memories are revisable evidence,
not permission to execute commitments. Synthesis adds inference cost and may expose approved public
history to the configured model; fresh sessions can require MCP sign-in again.
The timer runs only while the host is running; no OS scheduled task is installed.
No agent-requested split, full transcript import, or export/deletion UI is added.
Back up stopped host state before upgrading: Preview.6 cannot read schema 3. These changes have not
been published or installed on the running host.

Use `--config` on every command to select a JSON configuration file. `start` creates it if
missing; `add` and `remove` persist agent registrations and memberships there. `--port` overrides
the file's port and is saved by the host on startup. Otherwise the file's port takes precedence
over `REPOSITORY_AGENT_PORT`, with `5080` as the fallback.

```powershell
repoyak start --config "D:\agents\host.json" --port 5081 --background
repoyak add "D:\github\microsoft\work-iq" --id work-iq-support --catalog support --config "D:\agents\host.json"
repoyak add "D:\github\microsoft\work-iq" --id work-iq-support --catalog engineering --config "D:\agents\host.json"
repoyak list --catalog support --config "D:\agents\host.json"
repoyak remove work-iq-support --catalog support --config "D:\agents\host.json"
repoyak stop --config "D:\agents\host.json"
```

Both catalogs advertise the same card URL and stable agent identifier. Repeating `add` with the
same workspace/ID and `--catalog` adds membership without replacing its runtime or history;
it cannot change the agent's workspace or persona. Without `--catalog`, new registrations join
`default`, and duplicate registrations remain errors.

`remove <id> --catalog <name>` removes only membership. Even after the last membership is removed,
the agent stays registered and callable at its known URL. `remove <id>` unregisters it everywhere.
`list` shows all agents with their catalog names; `list --catalog <name>` filters membership.
Named catalogs are created by `add --catalog` and remain available when empty. Unknown catalogs
return an error, and failed agents are not advertised.

The generated configuration contains `hostId`, `port`, `agents`, and `catalogs` (catalog names
mapped to arrays of agent IDs). Existing configurations without `catalogs` are migrated in place
to `default`, preserving host and agent identities. Stop the host before manually editing the
file; edits are loaded on restart, not watched live.

With explicit `--config`, runtime state and background logs live in `<config-path>.state`, and a
`<config-path>.lock` file prevents concurrent ownership. Without `--config`, legacy state paths
remain unchanged. Selecting a different configuration starts a separate deployment; existing
session files are not automatically moved to its state directory. Independent host processes
still require different ports. The management pipe includes the selected config identity so a
command cannot accidentally manage a different configuration on the same port.

The development wrapper accepts `-Config`, `-Port`, and `-Catalog`, for example:

```powershell
.\run.ps1 -Command start -Config "D:\agents\host.json" -Port 5081 -Background
.\run.ps1 -Command list -Config "D:\agents\host.json" -Catalog support
```

## Publish a Windows ARM64 binary

On the Windows ARM64 development machine, publish a self-contained executable:

```powershell
dotnet publish .\src\RepoYak.Api\RepoYak.Api.csproj `
  -c Release -r win-arm64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true `
  -o .\publish\win-arm64
```

Run the published executable to restore the registry:

```powershell
.\publish\win-arm64\repoyak.exe start
```

The agent scans text files when it receives a question, so changes to bundle documents are picked up
without restarting. Skill directories are discovered when a Copilot session is created; restart the
agent to refresh changed or added skills.

## Talk to it with A2A CLI

```powershell
a2a card get http://127.0.0.1:5080
a2a send -a http://127.0.0.1:5080 --transport rest --stream "What projects are active?"

# Each agent has independent discovery, task management, and message endpoints.
a2a card get http://127.0.0.1:5080/agents/portfolio
a2a send -a http://127.0.0.1:5080/agents/portfolio --transport rest --stream -o jsonl "What projects are active?"
```

Health check: `http://127.0.0.1:5080/healthz`

This checks host liveness only; it does not start the SDK, resume a session, or verify inference.
HTTP 200 can coexist with failed agent tasks. Inspect task states and the host log for execution
failures. A missing task is not still Working: stop polling an unknown ID and verify its agent URL
and whether volatile records were lost on restart.

Work responses contain `task.id` and result artifacts, rather than a plain message. Use task
operations against the **same agent URL** that created the task. The original root discovery and
`/a2a` URLs remain aliases for the initial workspace when it is registered; its card advertises
the friendly-ID endpoint.

HTTP+JSON is the preferred card interface, at `/agents/{id}`. JSON-RPC remains available at
`/agents/{id}/a2a` for existing clients. All agents support SSE streaming. Use `--transport rest
--stream` with `a2a send`; `-o jsonl` is useful for processing individual stream events. Submitted,
Working, public assistant intent/message updates, result artifacts, and Completed are streamed
as A2A events. Assistant updates are Working status events with a text message, not separate
tasks. Reasoning and raw tool arguments/results are not forwarded. Final text is delivered as a
result artifact; streaming does not yet emit token-by-token artifact deltas.

### AI Catalog discovery

`GET http://127.0.0.1:5080/catalog` returns `application/ai-catalog+json` with entries of type
`application/a2a-agent-card+json`, pointing to each available agent's card. Entries are generated
from the live registry, not a separately maintained list. Catalog identifiers include a durable
host identity plus the friendly agent ID, so IDs from separate hosts do not collide.

Agent entries use `urn:air:{hostId}.localhost:{agentId}`, for example
`urn:air:0123456789abcdef0123456789abcdef.localhost:portfolio`. There is no kind suffix.
The local publisher segment derives from the persisted host ID, not the serving address or port;
identifiers remain stable across restarts and catalogs. This is a local discovery identity, not
proof of a public publisher's ownership. It replaces `urn:agentdock:{hostId}:agent:{agentId}`;
refresh cached catalogs and stored entry references. Registration IDs, card URLs, sessions, and
the catalog host identifier are unchanged.

RepoYak uses the `SpecWorks.AiCatalog` 0.8.0 library for typed catalog models, structural validation,
and JSON serialization. Documents declare `specVersion: "1.0"`; the library accepts both `"0.9"`
and `"1.0"` labels on input and emits `"1.0"`. Routes and memberships are unchanged.
Optional null fields are omitted.
This validates structure, not signatures or trust, and does not add catalog hosting from the library.

```powershell
ai-catalog catalog add local-agents http://127.0.0.1:5080/catalog
ai-catalog search portfolio --json
ai-catalog catalog update local-agents
```

Catalog clients cache documents; refresh after starting or stopping agents.

### Custom agent personas

Register an installed custom-agent name with `--persona`; it is independent of the friendly ID
and the workspace's public card:

```powershell
.\publish\win-arm64\repoyak.exe add "D:\knowledge\assistant" --id assistant --persona margo
.\run.ps1 -Command add -RepositoryPath "D:\knowledge\assistant" -AgentId assistant -Persona margo
```

`list` includes the persisted `persona` name. Existing registrations without it still run the
default agent. The SDK resolves the name from available custom agents, including workspace agent
roots and the host user's `~\.copilot\agents` directory. RepoYak uses the SDK's native
session-scoped selection API rather than parsing agent definitions itself. Persona selection is
validated on first work, not during registration, to preserve lazy runtime startup. An unavailable
or disabled persona fails the request; it never silently falls back to the default agent.

Selection is reapplied before work on created/resumed sessions and when `/new-session` creates
a replacement. It affects only that agent's session, not other sessions on the shared runtime.
To change a registered persona, remove and re-add the same ID/workspace with the new option
(or omit it to return to the default). This preserves the saved conversation; request `/new-session`
explicitly if you want fresh history.

Selecting Margo does not import this app's conversation, grant private-memory filesystem access,
or configure Work IQ. Existing workspace/tool boundaries still apply, and file hooks remain disabled.
MCP servers are discovered by the Copilot runtime from supported configuration. RepoYak
does not copy persona definitions into the workspace or expose private persona paths in public cards.

### Consumer skill

[The RepoYak CLI skill](skills/repoyak-cli/SKILL.md) teaches consumers how to acquire
the `ai-catalog` and `a2a` CLIs, run and manage RepoYak, discover cards, and track tasks.
The repository root is an [Agent Plugins 1.0](https://agent-plugins.org/specification) plugin
named `repoyak`, with a root `plugin.json` and a discoverable `skills/repoyak-cli/SKILL.md`.
Install the repository or the generated plugin ZIP using a compatible client's plugin installer.
See [plugin distribution and installation](docs/plugin.md). Installation syntax is client-specific;
the standard does not define a universal install command.

Alternatively, install just the skill in a directory supported by your agent harness:

```powershell
$destination = Join-Path $HOME ".agents\skills\repoyak-cli"
New-Item -ItemType Directory -Path $destination -Force | Out-Null
Copy-Item "skills\repoyak-cli\SKILL.md" (Join-Path $destination "SKILL.md")
```

Use your harness's documented skill root if different. The skill does not install executables
automatically. Publishing also copies it alongside the executable as
`skills\repoyak-cli\SKILL.md`.

## Repository discovery and safety

- The configured path must be an existing local folder; Git is optional. The agent scans supported
  text formats, skips common build, dependency, and Git directories, and does not follow directory junctions or
  symlinks outside normal traversal.
- Skills are found by locating `SKILL.md` files and passing their skill roots to the Copilot SDK.
  Repository instructions and local custom agents are loaded. Runtime discovery of supported
  Copilot configuration is enabled, including MCP server definitions; explicitly supplied host
  settings take precedence over discovered values. File hooks remain explicitly disabled.
  CLI extensions are explicitly disabled because the bundled standalone runtime has no extension
  launch provider, even when experimental mode is enabled in the user's Copilot settings.
  Preview.4 predates this guard: an `extensionSdkPath is required` failure on resume requires a
  build containing the guard and a host upgrade/restart, not clearing the saved conversation.
  Repository MCP configuration (`.mcp.json` or `.github/mcp.json`) requires the repository folder
  to be trusted in the host user's Copilot profile; the host does not bypass folder trust.
  Discovered MCP servers can launch local commands or connect to external services under the host
  account. Their tool calls use the host's automatic permission approval, without per-call
  confirmation; only host repositories and configuration you trust. Server authentication and managed
  policies still apply. Restart the host to apply this setting to previously loaded sessions.
- Tool calls run under the current Windows account. The agent is instructed to preserve unrelated
  changes and not commit, push, change remotes, or perform destructive actions unless requested.
- The A2A endpoint has no authentication yet. Loopback binding prevents remote network access, not
  access by other processes running on the same machine.
- Responses should cite repository-relative source paths and distinguish current facts from dated
  or exploratory material.
- For workspaces with Git metadata, agents are instructed to check repository freshness and use
  `git pull --ff-only` on a clean branch with a configured upstream. Local changes, divergence,
  missing upstream, and update failures must be reported rather than bypassed. Without Git metadata,
  agents use current local files and do not assume a branch or remote, or initialize Git unless
  explicitly requested. External service calls are not categorically
  prohibited by the host prompt; credential and private-data protections still apply.
- One Copilot session is shared by all work for each agent workspace, regardless of the caller's A2A
  context ID. Turns are serialized. Different callers share history; this is not caller isolation.
- Different agents have independent sessions, turn gates, and task stores, and can work concurrently.
  This separates their conversation history, not their OS permissions. They run under the same
  account with the same automatically approved tool permissions; it is not a sandbox.
- Each work message creates an A2A task with Submitted, Working, and Completed states and a result
  artifact. Messages targeting an existing nonterminal task continue that task. A2A context IDs remain
  correlation handles, not Copilot session selectors. The SDK handles task errors and cancellation.
- Send `/new-session` to explicitly rotate the agent's session. Empty messages and this control
  operation return messages, not tasks. Status enquiries should use A2A `task get`, not a work message.
- Source builds reject other slash-prefixed work requests before reaching Copilot, including unknown
  commands. Mentioning `/compact` in ordinary prose or answering an input form with a slash-prefixed
  path is still allowed as data. `/new-session` is handled locally by RepoYak; whether to remove
  caller-controlled resets remains undecided. Installed Preview.6 does not include this filter.
- The active Copilot session ID is stored in the SQLite ledger in persistent mode, with a compatibility
  pointer under `sessions`, scoped to the agent/workspace binding, and resumed on the next work request after
  restart. Reusing an ID for a different workspace does not reuse its old session. Existing
  single-agent session state is imported if available. Resume failures are reported rather than
  replaced with a fresh session. Only one running agent may own a workspace at a time, even across
  hosts.
- A2A task records persist by default in the local SQLite ledger; `--no-persistent-tasks` retains
  the former in-memory behavior. Task completion means execution finished, not that the caller accepted
  the outcome. SDK user-input and elicitation requests pause the same task in `input_required`.
  Reply using that task ID to resume its original turn; synchronous responses and streams return
  at the input boundary. Questions, choices, form schemas, and browser URLs are included in the
  task status message. Browser URLs are not opened automatically. Tool permissions remain
  automatically approved; permission-approval bridging is not implemented.
- Local MCP OAuth is available through the agent's `authenticate_mcp` tool. The agent can list
  configured connection states and request sign-in for a selected server needed for the task.
  The task returns `auth_required` with a browser sign-in link. Open it **on the RepoYak machine**;
  the Copilot runtime receives the loopback callback, exchanges the code with PKCE, and reconnects
  the MCP. The original task resumes automatically: poll it rather than replying "signed in".
  Tokens and codes are not passed through A2A or returned to the model. OAuth tokens are held in
  session memory; a new runtime/session can require sign-in again.
  The MCP's OAuth client registration must permit the runtime's loopback redirect. This does not
  intercept arbitrary login flows inside stdio MCP executables or add hosted callbacks/OBO.
  Cancel the task if sign-in is declined or abandoned; provider denial can leave the task awaiting
  auth until cancellation or the ten-minute turn timeout. `/new-session` is blocked while sign-in
  is pending. Local callers still share the agent's identity and are not authenticated by this flow.
- Retrieved repository content is sent to the configured Copilot runtime for inference. Do not point
  the agent at data that is not permitted to leave the machine through that inference service.
