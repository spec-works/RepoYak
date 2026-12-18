---
title: Advertising Workspace Skills in RepoYak Agent Cards
abbrev: RepoYak Advertised Skills
docname: repoyak-advertised-skills-00
category: info
status: draft
date: 2026-12-08

normative:
  HTTP: RFC9110
  HTTP-CACHING: RFC9111
  BCP14: RFC2119
  RFC8174:
  A2A:
    title: Agent2Agent (A2A) Protocol Specification, version 1.0
    target: https://a2a-protocol.org/latest/specification/
  AGENT-SKILLS:
    title: Agent Skills Specification
    target: https://agentskills.io/specification
  YAML:
    title: YAML Ain't Markup Language, version 1.2.2
    target: https://yaml.org/spec/1.2.2/

informative:
  URI-DESIGN: RFC8820
  HOST-CONTRACT:
    title: RepoYak Host Contract
    target: ../host-contract.md
---

# Abstract

RepoYak publishes one A2A Agent Card for each workspace it hosts. Today,
every card advertises a single generic skill, leaving callers unable to
tell what an individual agent is good at. This document lets a workspace
author choose individual Agent Skills to advertise on the card. A skill
opts in using namespaced keys in its `SKILL.md` metadata. RepoYak turns
each opted-in skill into an `AgentSkill` entry. Skills that don't opt in
remain private. The README description and generic skill are unchanged.

# Introduction

RepoYak ([host contract](../host-contract.md)) hosts local workspaces as
[A2A](https://a2a-protocol.org/latest/specification/) agents. For each registered agent, it generates an Agent Card containing:

* a name taken from registration;
* a description taken from the first prose paragraph of the workspace
  README; and
* exactly one skill, with `id` `agentic-workspace`, the agent's name as
  its `name`, and fixed description and tags.

Workspaces often contain [Agent Skills](https://agentskills.io/specification), which are
directories with a `SKILL.md` file that teach a model to perform a
specific task. Some skills describe capabilities that the workspace owner
wants callers to find. Others are internal helpers, such as formatting
rules, build steps and review checklists, that should not be advertised.

## Motivating Scenarios

Without advertised skills, every card describes its agent only as a
general workspace assistant. Callers must read READMEs, or guess, to
decide which agent can handle a request. The following scenarios show
what changes when a workspace advertises specific skills.

Cross-repository impact analysis
: A library or SDK repository advertises an `api-compatibility-check`
  skill: "Given a proposed API change, lists the affected public surfaces
  and the migration required." When someone proposes a change to a
  service that the library depends on, an orchestrating agent finds every
  agent that advertises that skill in a catalog and asks each one. The
  impact check then needs no hand-maintained list of dependent
  repositories.

Contributor onboarding
: A repository that accepts contributions in a defined form, such as
  plug-ins, provider configurations or connectors, advertises an
  onboarding skill: "Creates a new contribution from the repository's
  templates, validates it and explains validation failures." A caller
  looking for how to add a contribution is routed straight to the
  repository that owns the format. The repository's build and release
  helpers stay unadvertised.

Reporting
: A data or telemetry workspace advertises a reporting skill: "Produces
  periodic usage reports with cited sources." A caller that needs a
  report finds the agent by the skill's tags and example requests, rather
  than by knowing in advance which workspace holds the data.

## Why Advertising Is Opt-In

Publishing every `SKILL.md` would be wrong for two reasons:

1. It would expose internal workspace structure and helper names to any
   caller that can read the card.
2. It would make the card noisy, defeating the purpose of skill-based
   discovery and routing.

Advertisement therefore requires an explicit, per-skill choice by the
workspace author.

## Goals

* Let a workspace author mark individual skills for advertisement.
* Keep opt-in metadata next to the skill it describes, without a separate
  manifest.
* Remain a valid Agent Skill under the [Agent Skills specification](https://agentskills.io/specification), so tools that don't
  know about RepoYak continue to work.
* Map cleanly onto the A2A `AgentSkill` object.
* Leave README-derived descriptions and the existing generic skill
  unchanged.

## Non-Goals

* Changing how the model loads or uses skills at run time. Every skill
  remains available to the model whether or not it is advertised.
* Authorising callers per skill. Advertisement is discovery metadata, not
  an access-control boundary; see [Security Considerations](#security-considerations).

## Notational Conventions

The key words "MUST", "MUST NOT", "REQUIRED", "SHALL", "SHALL NOT",
"SHOULD", "SHOULD NOT", "RECOMMENDED", "NOT RECOMMENDED", "MAY", and
"OPTIONAL" in this document are to be interpreted as described in
[BCP 14](https://www.rfc-editor.org/info/bcp14) ([RFC 2119](https://www.rfc-editor.org/rfc/rfc2119),
[RFC 8174](https://www.rfc-editor.org/rfc/rfc8174)) when, and only when, they appear in all
capitals, as shown here.

"Skill" means an Agent Skill as defined by the [Agent Skills specification](https://agentskills.io/specification).
"Advertised skill" means a skill that this document maps onto an
`AgentSkill` entry in an [A2A Agent Card](https://a2a-protocol.org/latest/specification/). "Card" means the A2A Agent
Card that RepoYak generates for one registered agent.

# Marking a Skill for Advertisement

The [Agent Skills specification](https://agentskills.io/specification) defines an optional `metadata` field in `SKILL.md` front
matter. This field is a map from string keys to string values for
client-specific data. This document defines keys in that map with the
`repoyak.` prefix. The prefix prevents collisions with keys defined by
other tools and does not claim any wider namespace.

A skill is advertised if, and only if, its front matter contains the
`repoyak.advertise` key with the exact value `"true"`. Any other value,
or no key at all, means that the skill is not advertised. Because all
metadata values are strings, the value is the string "true", not a YAML
boolean. RepoYak MUST NOT treat other spellings, such as `"yes"`,
`"True"` or `"1"`, as opt-in. **[ADV-01]**

Example:

~~~ yaml
---
name: work-iq-telemetry-report
description: >-
  Produces monthly WorkIQ usage reports: total users, monthly active
  users, total calls, and calls by protocol, with cited sources.
metadata:
  repoyak.advertise: "true"
  repoyak.tags: "telemetry, workiq, reporting, usage"
  repoyak.examples: >-
    Report WorkIQ usage for November 2026 |
    Compare monthly active users for the last three months
---
~~~

## Defined Keys

`repoyak.advertise`
: REQUIRED to opt in. The exact string "true" advertises the skill.
  **[ADV-01]**

`repoyak.tags`
: OPTIONAL. A comma-separated list of keywords. RepoYak trims whitespace
  around each entry, drops empty entries and de-duplicates the rest
  case-insensitively, keeping the first occurrence. **[ADV-02]**

`repoyak.examples`
: OPTIONAL. Example requests separated by a vertical bar (`|`). RepoYak
  trims whitespace around each entry and drops empty entries. **[ADV-03]**

`repoyak.description`
: OPTIONAL. Card text that overrides the skill's `description`. Use this
  key when the description written for the model does not read well to
  callers. If present, the override MUST contain non-whitespace text;
  otherwise RepoYak MUST withhold that skill's advertisement and SHOULD
  warn with its path, rather than silently falling back. **[ADV-04]**

  **Proposed clarification for review:** the accepted December 8 text
  specified "if present" without defining an empty override. Rejecting
  empty/whitespace overrides preserves explicit override intent without
  publishing an empty capability description. This normative addition
  requires reviewer acceptance; it is not a previously approved decision.

RepoYak MUST ignore unrecognised keys with the `repoyak.` prefix so that
later revisions of this document can add keys. **[ADV-05]**

The `name` and `description` fields retain the meaning assigned by
the [Agent Skills specification](https://agentskills.io/specification). This document does not change that meaning.

# Card Generation

## Discovery Scope

RepoYak already discovers skills by looking for `SKILL.md` files inside
the workspace root. It MUST use the same discovery scope for
advertisement. RepoYak MUST NOT advertise a `SKILL.md` outside the
workspace root, including a file reached through a symbolic link or
junction that resolves outside it. **[ADV-06]**

The current discovery scope excludes repository build/cache directories,
reparse-point files and directories (including links that point inside the
root), and stops at 5,000 files. Advertisement reuses that traversal;
it does not broaden runtime skill discovery.

## Mapping to AgentSkill

For each advertised skill, RepoYak adds one entry to the card's `skills`
array:

| AgentSkill field | Value |
| --- | --- |
| `id` | The skill's `name` |
| `name` | The skill's `name` |
| `description` | `repoyak.description` if present; otherwise the skill's `description` |
| `tags` | Parsed `repoyak.tags`; if empty, the single tag `skill` |
| `examples` | Parsed `repoyak.examples`; omitted if empty |
| `inputModes` | Omitted, so the card's default input modes apply |
| `outputModes` | Omitted, so the card's default output modes apply |

`tags` is required by [A2A](https://a2a-protocol.org/latest/specification/), which is why a default is supplied.
**[ADV-07]**

## The Generic Skill

The skill with `id` `agentic-workspace` (the generic skill) MUST remain the first entry in `skills`. It
describes general questions about the workspace and preserves existing
callers that select it. Advertised skills follow it, sorted by `id` using
ordinal comparison so that repeated generation produces identical cards.
**[ADV-08]**

If an advertised skill's `name` is `agentic-workspace`, RepoYak MUST NOT
advertise it and SHOULD log a warning. **[ADV-09]**

## Invalid Skills

RepoYak MUST NOT advertise a skill and SHOULD log a warning naming its
path when:

* its front matter is not valid [YAML](https://yaml.org/spec/1.2.2/);
* `name` or `description` is missing or empty, or `name` does not
  satisfy the naming rules of the [Agent Skills specification](https://agentskills.io/specification);
* another advertised skill in the same workspace has the same `name`,
  compared case-insensitively; in this case, neither skill is advertised;
  or
* `metadata` is present but is not a map of strings.

RepoYak MUST NOT advertise any skill in the list above and SHOULD log a
warning naming its path. **[ADV-10]**

An invalid skill MUST NOT prevent the agent from registering and MUST NOT
affect other skills. The model can still use the skill at run time;
advertisement alone is withheld. **[ADV-11]**

## Limits

To keep cards small:

* at most 32 skills are advertised for each agent, not counting the
  generic skill, in the order given in
  [Card Generation](#card-generation), and later skills are dropped
  (**[ADV-12]**);
* the card `description` of each skill is truncated to 300 characters,
  matching the README description rule (**[ADV-13]**);
* at most 10 tags and 5 examples are kept per skill, and each is truncated
  to 100 characters (**[ADV-14]**).

Whenever any of these limits is exceeded, RepoYak SHOULD log a warning
that names the agent, the affected skill (or, for the skill-count limit,
the skills dropped), and the limit that was applied. It SHOULD log one
warning per skill for each limit, not one per dropped value. **[ADV-15]**

Truncation applies only to the card. The `SKILL.md` file is unchanged.
**[ADV-14]**

For these limits, a character is a Unicode scalar value, not a UTF-16
code unit. Truncation keeps the first N characters, without an ellipsis,
and does not split a surrogate pair. Count limits apply after parsing
(and, for tags, de-duplication); warnings for tag/example length and count
are separate, at most once per skill for each limit.

## Refresh

RepoYak generates the card when the agent is registered or restarted.
Re-reading skills when files change is OPTIONAL. A card MAY therefore lag
behind `SKILL.md` edits until the agent is restarted. **[ADV-16]**

# HTTP Considerations

The card is fetched using a GET request to the card's URL. This document
does not change that URL or how it is found. Clients SHOULD obtain card
URLs from an AI Catalog entry or from configuration rather than
constructing them from an agent ID. The per-agent path layout is a RepoYak
deployment detail and is not part of this specification; see
[BCP 190](https://www.rfc-editor.org/rfc/rfc8820).

Advertised skills make the card's content depend on workspace files, so
the card can change while its URL remains the same. To let clients and
caches handle that efficiently:

* RepoYak SHOULD send an ETag header field ([Section 8.8.3 of HTTP](https://www.rfc-editor.org/rfc/rfc9110#section-8.8.3)) on
  200 (OK) responses to GET and HEAD requests for the card. The ETag
  changes whenever the serialised card changes. Clients treat it as
  opaque. **[ADV-17]**
* RepoYak SHOULD honour If-None-Match ([Section 13.1.2 of HTTP](https://www.rfc-editor.org/rfc/rfc9110#section-13.1.2)) and
  respond with 304 (Not Modified) when the card has not changed. **[ADV-18]**
* RepoYak SHOULD send a short freshness lifetime, such as
  `Cache-Control: max-age=60` ([Section 5.2.2.1 of HTTP Caching](https://www.rfc-editor.org/rfc/rfc9111#section-5.2.2.1)), so
  edits appear within a bounded time without requiring every client to
  refetch the card on every request. **[ADV-19]**

Conditional GET and HEAD use weak comparison for If-None-Match, including
weak validators, lists and `*`, as defined by HTTP. A 304 carries the ETag
and Cache-Control header fields from the corresponding 200, with no
content. HEAD returns the same representation headers as GET, without
content. Clients MUST treat validators as opaque. The freshness lifetime
governs cached cards, not workspace rescanning: a file edit can remain
absent from the origin's registration snapshot until restart (ADV-16).

Example exchange:

~~~ http-message
GET /agents/telemetry/.well-known/agent-card.json HTTP/1.1
Host: localhost:5180
Accept: application/json

~~~

~~~ http-message
HTTP/1.1 200 OK
Content-Type: application/json
Cache-Control: max-age=60
ETag: "c3-7f2a"
X-Content-Type-Options: nosniff

{
  "name": "telemetry",
  "description": "WorkIQ usage telemetry and reporting.",
  "skills": [
    {
      "id": "agentic-workspace",
      "name": "telemetry",
      "description": "An agentic assistant grounded in [...]",
      "tags": ["agent", "knowledge", "skills", "tools"]
    },
    {
      "id": "work-iq-telemetry-report",
      "name": "work-iq-telemetry-report",
      "description": "Produces monthly WorkIQ usage reports [...]",
      "tags": ["telemetry", "workiq", "reporting", "usage"],
      "examples": [
        "Report WorkIQ usage for November 2026",
        "Compare monthly active users for the last three months"
      ]
    }
  ]
}
~~~

The JSON content above is abbreviated. "[...]" marks shortened strings,
and card fields not affected by this document are omitted.

A later conditional request:

~~~ http-message
GET /agents/telemetry/.well-known/agent-card.json HTTP/1.1
Host: localhost:5180
If-None-Match: "c3-7f2a"

~~~

~~~ http-message
HTTP/1.1 304 Not Modified
Cache-Control: max-age=60
ETag: "c3-7f2a"

~~~

# Caller Behaviour

Callers MAY use advertised skills to decide which agent should receive a
request, for example by matching tags or examples. Callers MUST NOT assume
that an advertised skill is the only thing an agent can do or that a skill
missing from the card is unavailable. The generic skill still covers the
whole workspace. **[ADV-20]**

A2A messages do not require a caller to name a skill. This document does
not add skill selection to messages. An advertised skill is a hint for
routing and discovery, not a call target. **[ADV-21]**

# Security Considerations

Advertisement is disclosure. Any caller that can fetch the card learns
the names, descriptions, tags and examples of advertised skills. Authors
SHOULD write those fields for that audience and MUST NOT put secrets,
internal host names, people's names or customer data in them. **[ADV-22]** The opt-in
rule in [Marking a Skill for Advertisement](#marking-a-skill-for-advertisement) prevents anything from being disclosed accidentally.

Advertisement grants nothing. RepoYak's trust boundary
([host contract](../host-contract.md)) is unchanged: every caller that can reach the agent
can ask it to do anything the workspace allows, whether or not a skill is
advertised. Callers and operators MUST NOT treat the advertised list as a
permission list. **[ADV-23]**

Skill metadata is workspace content that may be written by anyone who can
commit to the workspace. Text copied into the card can mislead callers or
the models that read cards, creating the risk of prompt injection through
descriptions. Callers that pass card text to a model SHOULD treat it as
untrusted data. The limits in [Card Generation](#card-generation) bound the size of that text
but do not make it safe. **[ADV-24]**

The containment rule in [Card Generation](#card-generation) prevents a link inside the
workspace from causing RepoYak to advertise a skill from elsewhere on the
host.

# Privacy Considerations

Advertised skills can reveal what a workspace owner works on. A card served
only on a loopback interface limits who can read it. Operators that expose
RepoYak more widely SHOULD review advertised skills first. **[ADV-25]**

# Compatibility

* Workspaces with no opted-in skills produce cards whose `skills` array
  is exactly as before. **[ADV-26]**
* `SKILL.md` files that use the new keys remain valid under
  the [Agent Skills specification](https://agentskills.io/specification); other tools ignore unknown `metadata` keys.
  **[ADV-27]**
* Cards remain valid under [A2A](https://a2a-protocol.org/latest/specification/).
  **[ADV-28]**

## Verification and Acceptance Criteria

The following cases are acceptance criteria for an implementation. The
repository's existing test conventions determine their fixture and test
method; each case MUST be covered by an automated test unless it is
explicitly identified as caller guidance. **[ADV-29]**

| Requirement | Acceptance case |
| --- | --- |
| ADV-01 | A skill with `repoyak.advertise: "true"` is included; absent, `"yes"`, `"True"`, `"1"` and YAML boolean `true` do not opt in. |
| ADV-02 through ADV-05 | Tags are trimmed, empty entries dropped and duplicates removed case-insensitively with the first retained; examples are split on `|`, trimmed and emptied entries dropped; the override description is used; unknown `repoyak.*` keys are ignored. |
| ADV-06 | Discovery finds eligible skills inside the workspace and excludes an outside-root skill reached through a symbolic link or junction. |
| ADV-07 through ADV-09 | Card fields match the mapping, including default tag `skill` and omitted `inputModes`/`outputModes`; the generic skill remains first; advertised skills are ordinally sorted; a conflicting `agentic-workspace` skill is omitted and warns. |
| ADV-10 through ADV-11 | Malformed YAML, invalid required fields/name, case-insensitive duplicate names and non-string metadata are withheld and warned; both skills in a duplicate-name pair are omitted; registration and valid sibling skills still work, and runtime skill loading is unchanged. |
| ADV-12 through ADV-15 | Test at and above each count/length limit; enforce 32 advertised skills, 300-character descriptions, 10 tags, 5 examples and 100 characters per tag/example; warnings identify the agent, affected/dropped skill(s) and limit, once per skill per limit. |
| ADV-16 | Card generation reflects skill metadata at registration/restart; changes made after registration are reflected after restart. |
| ADV-17 through ADV-19 | Card GET/HEAD responses provide stable ETags for unchanged serialized cards, changed ETags after card changes, conditional 304 responses for matching validators, and `Cache-Control: max-age=60`. |
| ADV-20 through ADV-25 | Caller, author and operator guidance: advertisement is not authorization, missing skills do not imply inability, card text is untrusted disclosure, and exposed cards should be reviewed. These are normative usage/security constraints, not RepoYak runtime test cases. |
| ADV-26 through ADV-28 | A workspace without opted-in skills retains the previous card's skill list; metadata remains valid Agent Skills data and generated cards remain valid A2A Agent Cards. |

--- back

# Implementation Notes

In the current RepoYak source:

* `RepositoryKnowledge.SkillDirectories` finds `SKILL.md` files; a sibling
  method can return parsed front matter for each skill.
* `AgentCards.Create` builds the `skills` array and would take the
  advertised skills as an extra parameter.
* `AgentRegistry` calls both when it registers an agent and would log the
  warnings described in [Card Generation](#card-generation).

Implementation evidence is mapped in
[advertised-skills-evidence.md](../advertised-skills-evidence.md).