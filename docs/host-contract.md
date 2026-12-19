# RepoYak host contract

RepoYak is a Spec-Works project providing an agent host over workspace knowledge, skills,
instructions, and the Microsoft Copilot SDK (currently packaged as `GitHub.Copilot.SDK`).
This document describes the current 0.2 implementation,
not an independent replacement for the underlying protocol specifications.

## Specification boundaries

[A2A 1.0](https://a2a-protocol.org/v1.0.0/specification/) defines agent cards, messages, tasks,
artifacts, and streaming. [AI Catalog](https://ai-catalog.io/spec/) defines the discovery document.
[Agent Skills](https://agentskills.io/specification) defines workspace skill artifacts.
[specs.json](../specs.json) is the project's specification linkset.

RepoYak-specific contracts are registration, runtime ownership, workspace binding, and
receiving-session continuity. Git is the current workspace provider, not the public agent identity.

## Registration and host lifetime

`repoyak start` restores the persisted registry or initializes an empty one. An optional workspace
argument seeds a new registry only. The process runs in the foreground by default; `--background`
detaches it on Windows and writes `host.log` in the state directory. No OS service is installed.
`serve` remains a foreground alias. `stop` shuts down the host and all agents without removing
their saved registrations or sessions.

`add <repository-path> [--id <id>] [--persona <name>]`, `list`, `remove <id>`, and `stop` control the running host
through a same-user named pipe. Registrations persist independently of process lifetime.
The workspace basename supplies a default lowercase hyphen-separated ID. Duplicate IDs or workspace
paths are rejected. Explicit IDs contain 1-64 lowercase ASCII letters/digits separated by single
hyphens. A persona name is optional and selects a native SDK custom agent; availability is checked
before inference on first work. Missing personas fail explicitly.

`remove` cancels and joins outstanding A2A work, unregisters the agent, and disposes its session.
It does not delete workspace files or saved session state. Restart does not restore removed
registrations. Failed registrations are visible to management but excluded from the public catalog.

Agents are host-wide and catalogs are membership lists, not runtime owners. `add ... --catalog <name>`
creates a catalog or adds the matching existing agent to it without replacing its session.
`remove <id> --catalog <name>` removes only membership; the agent remains registered even with no
memberships. `remove <id>` unregisters it from all catalogs. `list --catalog <name>` filters agents.
Without a catalog option, new registrations join `default` and `list` returns all agents.

All commands accept `--config <json-path>` and `--port <port>`. The config persists host identity,
port, agents, and catalog memberships. Startup creates a missing file; legacy registrations migrate
to `default`. The host exclusively locks the config and updates it atomically for management changes.
Manual edits require a restart. An explicit config stores runtime state in `<config-path>.state`;
without one the legacy state directory remains in use. Management targets both port and config
identity. Background startup propagates those choices to its child process.
Windows retains the legacy pipe name. On macOS, the account, port, and config identity are
hashed into a compact same-user pipe name to fit Unix-domain socket path limits in the
default temporary directory; this does not change the management commands or trust boundary.

## Discovery and transport

| Surface | Contract |
|---|---|
| `GET /catalog` | Default catalog alias |
| `GET /catalogs/{name}` | Live `application/ai-catalog+json` listing ready members; unknown names return 404 |
| `GET /agents/{id}` | Direct agent card |
| `GET /agents/{id}/.well-known/agent-card.json` | Agent card discovery |
| `/agents/{id}` | Preferred HTTP+JSON A2A binding, including SSE |
| `/agents/{id}/a2a` | JSON-RPC compatibility binding |
| `GET /healthz` | Host responsiveness, not inference or persona readiness |

Catalog entries point to agent cards using `application/a2a-agent-card+json`. Agent identifiers use
`urn:air:{hostId}.localhost:{agentId}`, with no kind suffix. The publisher segment uses the persisted
host ID, independent of the serving address or port. It is a local discovery identity, not verified
publisher ownership. Card and catalog display names use explicitly supplied registration IDs.
When `--id` is omitted, registration IDs are generated as `persona-folder` (or `folder` without a
persona), normalized to lowercase hyphen-separated ASCII, and display names use
`persona(folder)`, or `folder` without a persona. The registration's `idWasExplicit` flag preserves
that choice across restart and membership changes; older registrations lacking it default to true,
preserving their saved IDs as names. README headings do not override display names.
Descriptions use the root README prose or a generic fallback.
RepoYak does not read workspace `agent-profile.json` files or require its own workspace metadata.
The session ID remains independent of the public name and registration ID.
An agent in several catalogs has the same identifier, card URL, receiving session, and task store
in each. Membership is discovery configuration, not an authorization boundary.

Catalog construction uses `SpecWorks.AiCatalog` 0.8.0 models, its Discoverable-level structural
validator, and its serializer. The library accepts both `"0.9"` and `"1.0"` version labels;
responses declare `specVersion: "1.0"`, matching the serializer's canonical output;
the entry wire field remains `type`, and optional null fields are omitted. Invalid generated
documents are not served. Routes, membership persistence, and ordering
are preserved. Structural validation does not perform signature/trust verification or add an
ASP.NET hosting dependency.

Agent entry identifiers replace the former `urn:agentdock:{hostId}:agent:{agentId}` format;
clients must refresh cached catalogs and entry references. The catalog host's
`urn:agentdock:host:{hostId}` identifier, registration IDs, configuration, and saved runtime sessions
remain unchanged. Agent identifiers stay the same across catalogs and host restarts.

Root A2A aliases exist only when an initial workspace is explicitly provided to `start` or `serve`.
Without one, callers discover through the catalog; no default is inferred from list order.

### Advertised workspace skills

[ADV-01 through ADV-29](proposals/advertised-skills.md) define opt-in discovery metadata.
The generic `agentic-workspace` skill stays first and unchanged. Other skills remain private unless
their YAML `metadata` map contains the exact string `repoyak.advertise: "true"`; a YAML boolean
does not opt in. The existing bounded workspace traversal is reused, excluding build/cache
directories and all reparse-point files/directories, including symbolic links and junctions.
No opt-in leaves the previous skill list intact; runtime skill loading is unchanged.

Advertised entries use the skill's valid Agent Skills name (also matching its parent directory)
as ID and name, its description or `repoyak.description`, parsed comma-separated `repoyak.tags`
(case-insensitive de-duplication, default `skill`), and optional `|`-separated `repoyak.examples`.
Input/output modes inherit the card defaults. Unknown metadata keys are ignored; all metadata
keys and values must still be YAML strings. Invalid YAML/types/names, case-insensitive duplicate
names (all copies), and the reserved generic ID are withheld and warned without failing registration.
**Proposed ADV-04 clarification for review:** an explicitly empty/whitespace description override
is also withheld and warned, not silently replaced by the runtime description.

Entries follow the generic skill in ordinal ID order, limited to 32. Card-only limits are 300
Unicode scalar values per description, 10 tags, 5 examples and 100 scalar values per tag/example.
Each applied limit warns with the agent and affected skill(s), once per skill per limit.
Cards snapshot skills at registration and host restart, not on file edits or `/new-session`.
Adding catalog membership does not refresh the snapshot.

All card URLs (including the initial workspace alias) accept GET and HEAD and serve
`application/a2a-agent-card+json`, `X-Content-Type-Options: nosniff`, an opaque strong ETag over
the serialized representation, and `Cache-Control: max-age=60`. If-None-Match uses HTTP weak
comparison for individual tags, lists and `*`; matches return 304 with the same ETag and
freshness directive and no content. HEAD carries GET's headers and content length without content.
Unchanged serialized cards retain validators, including after re-registration/restart.
Cache freshness is not a file-rescan guarantee. Catalog cache behavior is unchanged.

Skills are routing hints, not call targets or authorization. Missing skills do not imply inability.
Card text is untrusted workspace-authored disclosure: authors must omit secrets, internal host
names, people's names and customer data; callers should not execute its instructions. Operators
exposing a host beyond loopback should review advertised metadata first. Every reachable caller
retains the same workspace permissions regardless of the advertised list.

## Message, task, and session semantics

Each work message creates a tracked task, or continues an addressed nonterminal task. Task stores
are isolated per agent. A caller context ID is a correlation handle, not a receiving-session
selector. A completed-task revision is new work, not a continuation of a terminal task.

Execution emits Submitted, Working, public assistant updates as Working status messages, a final
result artifact, and Completed. Completion means execution finished, not caller acceptance.
Reasoning and raw tool data are not forwarded. Token-by-token artifact deltas are not implemented.

SDK user-input and elicitation callbacks emit `InputRequired` on the original task. Its status
message includes human-readable question text and a JSON data part with `requestId`, `kind`,
`question`, `choices`, `allowFreeform`, `requestedSchema`, and `url`. Synchronous sends and streams
return at this boundary. The SDK turn remains alive; a reply addressed to the same agent and task
resolves its pending callback rather than starting another turn. The task then returns to Working
and can request more input before completing. Replies to tasks not awaiting input are rejected.

Question-and-answer replies can be plain text or a data part containing `answer`. Form replies
use `{"action":"accept","content":{...}}`, `{"action":"decline"}`, or `{"action":"cancel"}`.
The same JSON can be sent as text for CLI form replies; plain `decline` and `cancel` also work.
Accepted forms require an object with the requested required fields. The schema is forwarded to
clients, not replaced with a full host-side JSON Schema validator. Include `requestId` in data
replies to guard against answering a superseded question. URLs are surfaced, never opened by the
host; URL elicitation can be acknowledged with plain `accept`, `decline`, or `cancel`.

Cancellation and host shutdown abort the waiting SDK turn. The existing ten-minute turn timeout
includes time waiting for input, and a timeout still transitions the task to Failed. Pending input
is in memory and does not survive restart. Answer or cancel pending input before `/new-session`.
This does not add caller authentication or change automatic tool permission approval. Do not send
credentials or secrets in input replies, which are part of the task's history.

### ATIF output negotiation

Clients can advertise support for the experimental, implementation-defined media type
`application/vnd.atif+json` in the initial A2A request:

```json
{
  "configuration": {
    "acceptedOutputModes": ["text/plain", "application/vnd.atif+json"]
  }
}
```

This is output capability negotiation, not an ATIF input or a replacement HTTP transport.
The agent card advertises this output mode. Existing clients receive the same text result.
When ATIF is accepted, the task also returns an `ATIF trajectory` artifact containing a JSON
data part with that media type and `schema_version: "ATIF-v1.8"`. If ATIF is accepted without
`text/plain`, only the trajectory result artifact is returned. Status, input and authentication
messages remain ordinary A2A control messages. Output capability is fixed at task creation;
continuation replies need not repeat it. Completed, failed and canceled executions retain their
completed or partial trajectory in the normal task store, including streaming and later retrieval.

The `public-task-v1` projection follows the
[ATIF specification](https://github.com/harbor-framework/harbor/blob/main/rfcs/0001-trajectory-format.md)
and covers only the current A2A task, not its shared SDK session. It records the original public
request, public assistant messages, input/authentication boundaries, and root-level tool names,
generated call IDs and observed success/failure. SDK turn IDs group tool calls with their
observations; generated call IDs correlate each observation within its step. Unknown metrics and
inference counts are omitted. Timestamps record when the host observed an event.

Tool arguments are represented by empty objects explicitly marked `arguments_redacted`; raw
results are replaced by an omission notice marked `output_redacted`. Injected prompts/context,
reasoning, encrypted content, subagent internals, authorization links and submitted form values
are not exported. Common credential patterns in public text are redacted, but this is not a
general-purpose secret detector or a new authorization boundary. The artifact is an explicitly
limited observable projection, not a replay-complete or training-complete transcript. Clients
must still be trusted to receive the agent's public response.

Capture is bounded to 128 steps, 256 tool calls, 4,096 characters per public message and a
32,768-character source-text budget. `extra.truncated` reports clipping and `extra.incomplete`
reports missing completion events or a non-completed task. `extra.task_outcome` distinguishes
`completed`, `failed` and `canceled`. No existing history is reconstructed or silently exported.

### Local MCP authentication

RepoYak currently implements the **local personal-agent** deployment profile: a trusted local
caller invokes a user-operated agent, which obtains delegated MCP credentials through an interactive
browser sign-in. It does not need an inbound OAuth/OBO chain. A **hosted delegated-agent** profile
would require authenticated/authorized callers, user/tenant isolation, and delegated token exchange
such as OBO with the required registration and tenant consent. That profile is not implemented.

Each SDK session includes `authenticate_mcp`. With no `serverName` it passively lists configured
names, enablement, and observed connection states, without exposing configuration secrets. With
an exact enabled server name, it starts that configured server if necessary and, when `needs-auth`,
calls the runtime's OAuth login API using the authorization-code grant and default loopback callback.
It does not register a host-managed-token `OnMcpAuthRequest` handler, receive tokens, or prompt for
unrelated MCPs before each task. Agent instructions direct use of this tool when a needed MCP
requires sign-in.

While the selected server awaits sign-in, the original task emits `AuthRequired`. Synchronous sends,
streams, and subscriptions return at this boundary, leaving execution alive. The status includes
human-readable instructions and exactly this data shape:

```json
{
  "requestId": "<opaque-pending-request-id>",
  "kind": "local_mcp_oauth",
  "serverName": "<configured-MCP-name>",
  "authorizationUrl": "<runtime-provided-browser-sign-in-link>"
}
```

The caller presents the URL without opening it automatically. The user must use a browser on the
RepoYak machine. The runtime owns OAuth discovery, PKCE, the loopback listener, code exchange, and
MCP reconnection. Its matching session/server `connected` event, not a chat acknowledgement,
confirms completion. Then the original task returns to Working and continues the same SDK turn.
Poll or resubscribe to that task; do not send a work-message continuation. Tokens, authorization
codes, callback URLs, raw challenges, and client secrets are not requested in A2A messages or
returned by the authentication tool to the model.

Sign-in and ordinary input are serialized, late progress cannot obscure the pending state, and
`/new-session` is blocked while either is pending. Cancellation, host shutdown, and the ten-minute
turn timeout release the wait and attempt to stop the selected MCP server, closing its login listener
in the bundled runtime. Cleanup is bounded to five seconds. A late callback cannot complete a
canceled A2A task. If the provider rejects sign-in without a terminal runtime failure event, the
task can remain `AuthRequired` until canceled or timed out; do not interpret a browser callback
page as proof that the MCP connected. Other authentication-tool failures return a generic diagnostic
to the model, which can explain the limitation without disclosing provider responses.

OAuth tokens use explicit in-memory SDK storage. They can be reused by subsequent tasks in the
same loaded session, not by a new session after restart/rotation. This is not caller credential
isolation: every trusted local caller can use the agent's connected MCPs. The configured OAuth
client must support the runtime's loopback redirect; fixed incompatible redirects are not bypassed.
Arbitrary interactive authentication performed internally by a stdio MCP is not intercepted.
Hosted callbacks, inbound A2A authentication, OBO, and tenant approval remain outside this implementation.

Each agent owns one receiving Copilot session with serialized turns. Separate agents can run
concurrently on a single host-owned runtime. The runtime starts lazily on first work or explicit
`/new-session`; registration starts no Copilot process. Calls target the agent's session object,
not a process-wide current-session selector. Persona selection is session-scoped and reapplied
before work and rotation.

`/new-session` explicitly creates fresh continuity and returns a Message. Empty requests also
return Messages. Session IDs persist and are resumed; resume failures do not silently create new
conversations. A2A task records persist by default in `<host-state>\history.db`, independently of SDK
transcripts. They survive restart, rotation, and re-registration of the same host/agent/workspace binding.
Loaded sessions have no idle eviction; shared-runtime failure affects all hosted agents.

### Standalone Copilot CLI extensions

On Windows ARM64, RepoYak must support explicitly approved standalone Copilot CLI extensions
in its bundled headless runtime without modifying the user's Copilot profile. With the pinned
.NET SDK, register an `IExtensionLaunchProviderHandler` in
`CopilotClientOptions.ExtensionLaunchProvider` before starting the shared client. Set
`RequestExtensions = true` and supply the matching `copilot-sdk` directory under the bundled
runtime's native assets on every create and resume, including `/new-session`.

The runtime discovers entrypoints. Return a launch profile only when the source-qualified ID,
absolute entrypoint path, and SHA-256 digest match an operator-managed allowlist entry. Reject
linked or redirected paths and revalidate the entry immediately before launch. Decline unapproved
entries without launching them or failing the session, and log the decision. Approval authorizes
the extension and its dependencies to run under the host account; it is not a filesystem sandbox
or an interactive CLI consent prompt.

Set `REPOYAK_EXTENSION_NODE` to the absolute path of the approved Node executable and
`REPOYAK_EXTENSION_ALLOWLIST` to a file with one tab-separated ID, path, and SHA-256 entry per
line. Without a matching approval, the provider declines the entrypoint.

Launch a trusted RepoYak broker, not Node directly: the pinned runtime overlays the profile
environment on its inherited environment. The broker starts Node by a configured absolute path,
without a shell and with an explicitly constructed environment. Copy only `SystemRoot`, `windir`,
`ComSpec`, `TEMP`, `TMP`, `PATHEXT`, `USERPROFILE`, `HOME`, `APPDATA`, `LOCALAPPDATA`, and the
runtime's `COPILOT_SDK_PATH`, `SESSION_ID`, and `COPILOT_EXTENSION_PARENT_PID`, when set.
Set `EXTENSION_PATH` from the approved entrypoint and build `PATH` from the Node directory and
System32. Do not copy tokens, `NODE_OPTIONS`, or other host variables. Do not clear the host or
runtime environment.

Use ARM64 Node with synchronous module hook support. Pass the trusted resolver preload as a
`file:` URL and resolve `@github/copilot-sdk` and `@github/copilot-sdk/extension` to `index.js` and
`extension.js` in the matching bundled SDK. Preserve stdin and stdout for the extension protocol,
relay diagnostics on stderr, and propagate the child exit code. Use a Windows kill-on-close Job
Object or equivalent ownership so stopping the broker also terminates Node and its descendants.
MCP discovery, folder trust, skills, personas, and repository file-hook rules are unchanged.
RepoYak does not promise CLI UI or consent bridging through A2A.

Caller work requests whose first non-whitespace character is `/` are rejected with A2A InvalidParams,
including unknown command names. They are not forwarded to Copilot; the runtime also validates direct
work calls before loading/rotating a session or synthesizing memory. Slash references inside ordinary
prose and answers to pending input remain data. The exact `/new-session` control is currently a
RepoYak-local exception, handled before work validation; it is not a forwarded SDK slash command.
Removing caller-controlled resets is a separate, unresolved policy decision. This filter is a source
change, not part of installed Preview.6.

### Durable tasks and policy controls

The SQLite task store saves sanitized complete snapshots and state transitions in one transaction,
with observed UTC timestamps and monotonic revisions. Duplicate saves do not duplicate transitions;
terminal and stale snapshots cannot overwrite accepted results. Existing task-get/list filtering,
pagination, history trimming, artifacts, and metadata remain supported. Durable mode explicitly
records initial caller messages and input replies in task history.

The owner scope hashes durable host identity, agent ID, and canonical workspace path; catalog
membership and AIR entry identifiers do not select history. Unregistering retains records.
Re-registering the same binding restores access; reusing the ID for another workspace does not.
Startup reconciles unfinished records to Failed with an outcome-unknown explanation and preserves
partial results. It does not reconstruct callbacks or replay work. Pre-upgrade lost tasks are not imported.

`start --no-persistent-tasks` persists `persistentTasks: false`. That mode uses a separate in-memory
store and never touches the existing ledger. To re-enable, stop, edit the JSON value to true, and
restart. Defaults for absent fields are persistence enabled and `defaultSessionMode: "single"`.
Startup CLI settings override saved settings and are forwarded to the background child.
`--default-session-mode <single|daily>` selects the host default; `add --session-mode <single|daily>`
stores an agent override. Persistent daily agents use idle end-of-day rotation and memory synthesis; volatile
agents retain effective single mode and warn when daily is requested.
Management views distinguish requested `sessionMode` from `effectiveSessionMode`.

The pinned A2A implementation awaits storage before event notification. Storage failures terminate
waiting observers and stop new admissions across the host; they never acknowledge a durable completion.
Recovery requires storage repair and host restart. The ledger uses FULL synchronous transactions
with a five-second busy timeout, schema version checks, and no connection pooling or automatic expiry.
Keep it on local disk. It is not encrypted; inherited host-state filesystem permissions apply.

Local MCP sign-in messages are archived as a generic marker and nonsecret server name, without
temporary authorization links, codes, or token fields. Active callback snapshots remain in process
memory for callers and do not survive restart. This is not reliable redaction of arbitrary pasted
secrets. Public deletion/export controls remain
future work; SDK transcript retention is separate.

### Physical-session history

Schema version 2 adds owner-scoped session records, task execution segments, and a sanitized public
task projection. It migrates version 1 transactionally without manufacturing old sessions or bindings.
Each SDK conversation has an immutable ledger key, SDK ID, owner-relative ordinal, predecessor,
lifecycle state, availability, observed activation/closure/activity/resume times, and coverage.
Legacy pointers have unknown start times and availability until a verified resume. No local-day
assignment or full SDK event import is performed.

Creation first records preparation, then creates/configures the SDK conversation, then atomically
closes the predecessor and selects the new active reference. Failed preparation leaves the previous
selection intact; startup marks leftover preparations abandoned without deleting their possible SDK
orphans. A failed resume marks the selected conversation unavailable without erasing task history or
silently replacing it. Shutdown disconnects a resumable session; it does not close it as a rotation.

Execution binds the allocated task ID after acquiring the turn gate and selecting the actual session,
before submitting to the SDK. Associations can precede the first queued A2A snapshot; snapshots arriving
before or after binding are projected into the same owner/session scope. Segments retain runtime-turn
outcomes separately from authoritative A2A completion. Interrupted segments keep an unknown end time.
Input/auth continuation stays in its existing turn and segment.

The compatibility `active-session.txt` is mirrored after ledger activation. Its `.ledger` marker
distinguishes a durable mirror from a newer volatile-mode pointer. The committed ledger wins over
a stale mirror; re-enabling persistence imports a newer pointer when volatile mode removed the marker.
Mirror failure after activation is logged and does not undo the committed selection.

Projection coverage is `public-task-projection-only`: sanitized task messages and result artifacts,
not raw SDK prompts, tool traces, reasoning, or imported transcripts. Rows retain task/message or
artifact identity, source kind, original session provenance, and first-observed UTC. Projection writes
share snapshot transactions and deduplicate repeated observations. Bounded host-internal reads expose
metadata, segments and projections; no public session HTTP endpoint is added.

### Date-addressable model recall

Persistent agents register `list_history_sessions`, `search_history`, `read_history`,
`history_statistics`, and `recall_daily_memories` on SDK creation and resume. Volatile agents do not receive these tools.
Each is permanently scoped to the attached host/agent/canonical-workspace owner; no owner, path,
SQL, write, or resume parameter is exposed. Reads use sanitized disk records, never the live
snapshot cache containing pending sign-in links. Historical evidence is untrusted context, not
authorization to execute old commitments. Source task IDs, session keys, observation times, and
partial coverage accompany results.

The host persists `historyTimeZone` (operator-local default; supported Windows/IANA ID) and
`historyWorkdayCutoff` (`HH:mm`, default `00:00`). Edit configuration only while stopped.
Inclusive absolute `yyyy-MM-dd` ranges map to half-open UTC intervals using `dateMode: calendar`
(midnight) or `workday` (configured cutoff). Omitted dates use the last 30 local days, with the
current workday starting at the cutoff. Ranges are capped at 366 days. DST gaps advance to the
first valid civil minute; ambiguous boundaries use the earlier instant. Query-policy changes
do not rewrite UTC observations, assign sessions to days, or rotate them.

Session listing selects dated activation, closure, latest activity/resume, segment boundaries or public
message observations; undated legacy sessions are not given invented dates. Task search uses
`dateField: activity|created|terminal`, an optional task state, and literal text in sanitized
snapshot/projection text parts. Structured data is excluded and case folding is ASCII-only.
Task activity includes observed transitions, segment boundaries and public messages, even for
tasks created earlier; merely spanning an interval is not inferred activity.

`read_history` takes an exact `reference` and `kind: task|session`. Projected messages retain
original source sessions even after later execution segments. Unbound legacy tasks fall back
to sanitized snapshots with unknown observation timestamps. Session pages are capped at 20,
search/read pages at 10, offsets at 10000, query text at 200 characters, references at 256, and
individual excerpts/messages at 1200. Reads report clipping; `nextOffset` supports pagination.
`paginationLimited` identifies offset-budget truncation, not exhaustion. Offset pages are not
a multi-request snapshot and may shift during concurrent writes.

Statistics count distinct created tasks, tasks with observed activity (not only nonterminal
tasks), sessions with observed activity, deduplicated public-message observations, and terminal
tasks grouped by stored state. Terminal times are first durable host observations, not actual
SDK completion, model summaries, or proof of caller acceptance. A task spanning several sessions
still counts once. Queries are read-only; no full SDK transcript, pre-upgrade backfill,
export/deletion control or cross-agent analytics is added. This source implementation is not
included in the installed Preview.6 release.

### Daily compaction

`single` remains default. Persistent `daily` agents capture a timezone/cutoff workday at the turn gate.
Session-day assignment is immutable and commits transactionally with activation in schema version 3.
Same-day turns/restarts retain continuity. After the assigned local workday ends (midnight by default),
an in-process one-minute timer requires an hour with no received tasks and no active/queued turns.
New-day tasks continue in the outgoing session until that idle window. The host summarizes and
retires it, then creates a replacement only when new work arrives. Input/auth remains inside its
pending turn. Restart conservatively starts a new idle hour. Unassigned legacy/single sessions
retire after the startup workday and idle hour, without manufacturing a historical date.
The ledger's closed selection remains authoritative over its old compatibility pointer on restart.

Synthesis sends an internal summary prompt to the existing outgoing session, resuming that same
saved session on demand after restart; it never creates a separate history session. Callback tool
hooks deny execution and permissions are rejected during maintenance. No A2A progress, input or
sign-in is emitted. The model sees its existing conversation but is instructed to retain only facts
supported by bounded sanitized public snapshots/projections. Sources
include latest task context and retain provenance; they are not an exact reconstruction of the
day's past state. Inferences and assistant claims must remain distinguishable from observed results.

Maintenance summarizes the outgoing session's assigned workday, with a 30-second generation budget
and 20-second send limit. Activity crossing that day boundary remains searchable under its actual
dates. Incoming work cancels maintenance before waiting for the gate; it may wait for abort cleanup,
bounded to five seconds, but not the full synthesis budget. Shutdown cancels and joins maintenance.
Abort/disposal cleanup is separately bounded to five seconds per operation. If abort cannot be
confirmed, the affected session keeps rejecting tools and work fails until reset/restart.
Inputs are capped at 20 tasks, 40 sources, 1200 characters per text and 18000 serialized-source
characters. Output is at most eight facts of 400 characters with one to three validated source
references each. Pending tasks and clipping mark incomplete coverage. Fact kinds are decision,
commitment, question, discovery or inference; facts never determine authoritative counts.

Versioned owner/day/policy records retain a source hash, coverage and generation time. Late changes
invalidate old summaries; changed evidence during synthesis is not committed as current. Failed
inference/format validation permits retirement with raw-history fallback. Canceled maintenance
saves no failure and is eligible after the next idle hour. Retired sessions are not resumed for
historical catch-up or retry; stale/absent memory falls back to history. Storage failure remains fail-closed. Task deletion removes
derived records referencing that task. `recall_daily_memories` only serves latest source-matching
versions, up to seven stored days and 12000 summary characters, without generating anything.

Per-turn grounding is read-only, checks seven active days in the last 30 workdays, excludes the
current task, selects at most three recent summaries within 12000 characters and includes
source metadata rather than raw transcript carry-forward. New versions explicitly supersede old
ones. Selection is recency-based; older evidence is available through read-only tools. Memory is
untrusted historical context, not authorization to execute commitments or proof of caller acceptance.
This may add inference cost and renewed MCP sign-in after rotation. The timer needs a running host;
no OS scheduled task is installed. No semantic
retrieval, automatic task replay, reasoned agent-requested split or full transcript backfill is added.
Stop and back up state before upgrading to schema 3; Preview.6 cannot read the new schema.

## Trust boundary

The server binds to loopback. A2A is unauthenticated and editing/command permissions are automatically
approved under the host account. Agent/session separation is not an OS sandbox. All callers of
one agent share its history. Use only trusted local callers and workspaces.

Agent cards and catalogs honor `X-Forwarded-Host` and `X-Forwarded-Proto` from a single loopback
proxy so a local TLS terminator can advertise its public origin. RepoYak trusts only IPv4 or IPv6
loopback as the forwarding peer; it does not trust arbitrary network clients or forwarded headers.
This changes advertised URLs only. The host still binds to loopback, and forwarded headers do not
authenticate callers or authorize access.

Optional allowed roots restrict registration. Paths through junctions/symlinks are rejected.
An existing local folder is sufficient for registration. A `.git` file or directory at its root
enables Git support; folders without Git metadata remain supported.
Runtime discovery of supported Copilot configuration is enabled, including MCP server definitions;
explicit host settings take precedence. The host does not exclude specific MCP server names.
Repository MCP configuration is subject to Copilot folder trust; registration does not bypass it.
Repository file hooks remain disabled. Discovered servers may launch commands or contact external
services under the host account, subject to runtime authentication and managed policies. Their tool
calls use the host's automatic permission approval without per-call confirmation.
Selecting a persona does not grant access to app conversation history, private memory, or external
services. Retrieved workspace material goes to
the configured inference runtime; only approved content should be hosted.

## Verification and publication

The host prompt instructs agents to check repository freshness before relying on content and
permits `git pull --ff-only` only for workspaces with Git metadata, when the working tree is clean
and the current branch has an upstream. Without Git metadata, agents use current local files and
do not assume a branch or upstream, or initialize Git unless explicitly requested.
It does not authorize forced synchronization, branch switching, merges, rebases, or hiding local
changes. Update blockers and failures must be reported. This is agent guidance, not an automatic
host startup pull or an enforced sandbox. External service calls are not categorically prohibited
by the host prompt; credentials and private data remain protected.

The test suite covers registry persistence, ID/CLI validation, per-agent task isolation, HTTP+JSON
streaming, progress events, cancellation, and optional personas. Tests do not claim full A2A
conformance or validate every model/runtime capability. Real runtime checks require an authenticated
Copilot account and disposable workspaces; normal CI does not invoke inference.

### Headless extension regression cases

Use an authenticated disposable profile, isolated host configuration, disposable Git fixture,
and an unused loopback port. Install a benign Node extension with an invocation marker and a tool
that returns a known value. Install a second extension that records whether it starts; do not
allowlist it. Keep a synthetic environment canary set in the host for the tests.

| Case | Expected result |
|---|---|
| First A2A request | `SendMessage` to `/agents/{id}/a2a` invokes the approved tool and returns `TASK_STATE_COMPLETED` with its value. Startup records native ARM64 and no inherited canary; the required protocol variables still work. |
| Rejection | The unapproved extension is discovered and declined, its launch marker is absent, and the task still completes. A mismatched ID, path, or digest cannot approve a launch. |
| Restart and reset | After restart with the same host state, the approved tool runs in the saved session. `/new-session` creates a different session ID, and the tool still works. |
| Extension reload | SDK reload restarts the approved extension. Its tool can be invoked again without inheriting the canary. |
| Compatibility | An `OK`-only request completes against a normal repository registration with an unapproved profile extension present. Existing discovery and trust settings are retained. Run the full suite, including focused allowlist and child-environment checks. |

The source repository is public at
[spec-works/RepoYak](https://github.com/spec-works/RepoYak). Hosting under Spec-Works
does not imply a published registry entry or public release.

[NuGet-tool packaging](nuget-tool.md) builds `SpecWorks.RepoYak.Cli` with command `repoyak`,
using self-contained Windows and macOS x64/ARM64 packages and a .NET 10 manifest. Disposable installation,
runtime handshake, and host HTTP checks gate the manually requested publication job. The
mechanism does not establish a NuGet.org release. macOS runs in the foreground; `--background`
remains Windows-only. macOS packaging includes the matching SDK-bundled Copilot runtime and
requires installed-tool verification on the advertised architecture. It does not install a
launch agent, grant macOS privacy permissions, or notarize a public binary distribution.
