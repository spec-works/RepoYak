# Advertised workspace skills: acceptance evidence

Feature contract: [ADV-01 through ADV-29](../rfcs/published/rfc-0002.html), imported from
`70f2d1cbc41c577edc96bf80474e361e10ab3b2d`. Implementation baseline: fetched upstream `main`
at `f09f1d06095d931aa420d3ab053075eee44ec3a4`, not the proposal commit's source baseline.
No prior uncommitted implementation or production checkout/state was used.

## Review decision

**Proposed normative clarification, requiring review:** a present but empty/whitespace
`repoyak.description` withholds that advertisement and warns. The accepted text only said
"if present"; it did not decide this case. Rejecting the empty override avoids publishing an
empty description or silently ignoring an explicit override. See ADV-04's marked addition,
the host contract, and `EmptyOverrideIsWithheldRatherThanFallingBack`.

The specification also makes character counting explicit as Unicode scalar values (no split
surrogates, no ellipsis), documents the existing bounded/non-link traversal, and clarifies that
HTTP cache freshness does not trigger a filesystem rescan.

## Requirement-to-test map

Tests below are in `tests/RepoYak.Api.Tests/AdvertisedSkillsTests.cs` unless otherwise named.
`AgentRegistryTests` uses fake inference runtimes, disposable files/state and ephemeral loopback ports.

| Requirement | Automated evidence or explicit guidance |
|---|---|
| ADV-01 | `OptInRequiresExactString`: quoted, explicit string and non-specific string tags opt in; boolean, numeric, null and other spellings do not. |
| ADV-02 | `MappingParsesFoldedYamlAndOmitsInheritedModes`: trim/drop-empty, case-insensitive tag de-duplication, retain first spelling. |
| ADV-03 | Same mapping test: folded YAML, pipe splitting, trim/drop-empty examples. |
| ADV-04 | Mapping test verifies override; `EmptyOverrideIsWithheldRatherThanFallingBack` covers proposed empty/whitespace clarification. |
| ADV-05 | Mapping test ignores a future string-valued metadata key. `CoreSchemaStringsAndAliasesRemainStrings` covers aliases, plain strings and explicit scalar types. |
| ADV-06 | `LinkedOutsideSkillsAreExcluded` covers file/directory symbolic links; `OutsideDirectoryJunctionIsExcludedOnWindows` covers a real Windows junction; `DiscoveryUsesRuntimeTraversalAndEmptyListsUseDefaults` covers nested skills and excluded build/cache/Git paths. |
| ADV-07 | Mapping and empty-list tests assert IDs, names, descriptions, tags/default, examples/omission, inherited mode omission and A2A SDK model round-trip. |
| ADV-08 | Mapping test asserts generic-first order; `NameLengthUnicodeAndOrdinalOrdering` and `SkillCountIsLimitedAfterOrdinalSort` assert ordinal sorting. |
| ADV-09 | `DuplicateAndReservedNamesAreAllWithheldAndWarnWithPaths` withholds reserved generic ID and verifies path warnings. |
| ADV-10 | `InvalidYamlOrTypesWarnWithoutAffectingSiblings`, `InvalidNamesAreWithheld`, name-length and duplicate tests cover malformed YAML, required fields/types, scalar/non-scalar metadata, invalid names/parent mismatch and all duplicate copies. |
| ADV-11 | Invalid-YAML tests retain a valid sibling; `AgentRegistryTests.AdvertisementsAreSnapshottedAtRegistrationAndRefreshedAfterRestart` verifies ready registration and usable runtime with malformed and duplicate-key siblings. No runtime loading code changes. |
| ADV-12 | Skill-count test covers 32 and 33 in reverse discovery order; only first 32 sorted IDs survive and dropped name warns. |
| ADV-13 | `LimitsWarnOncePerSkillPerLimitAndDoNotModifyFile` covers 300/301 description characters. |
| ADV-14 | Same test covers 10/11 tags, 5/6 examples, 100/101 characters and unchanged source bytes; Unicode test covers astral characters. |
| ADV-15 | Limits test asserts exactly one warning for each of five limits, agent/skill names; count test verifies dropped skill name and one warning. |
| ADV-16 | Registry snapshot/restart test and `scripts/verify-runtime.cs` verify edits stay absent until restart, then appear. |
| ADV-17 | `AgentRegistryTests.CardHttpValidatorsSupportGetHeadWeakListsAndRefresh` checks strong stable ETags over unchanged bytes, stability after re-registration, and changed ETags after advertisement changes, on all three card URL forms. |
| ADV-18 | Same HTTP test covers GET/HEAD with exact/weak/list/star matches, empty 304 content, nonmatching/comma-containing/malformed validators, and 404-before-conditional handling. |
| ADV-19 | HTTP test checks 60-second max-age on 200 HEAD/GET and 304, Date on 304, matching representation headers, no HEAD content, and `nosniff`. |
| ADV-20 | Caller guidance in host contract and consumer skill: missing skills do not imply inability; generic skill remains general. Not a runtime requirement. |
| ADV-21 | Same guidance: routing hints, not A2A call targets; no skill selector is added. Not a runtime requirement. |
| ADV-22 | Author guidance in host contract/consumer skill forbids secrets, internal host names, people's names and customer data in disclosed metadata. |
| ADV-23 | Guidance: advertisement does not grant authorization or change workspace permissions. No authorization code changes. |
| ADV-24 | Caller guidance: card text is untrusted workspace-authored data, not instructions. |
| ADV-25 | Operator guidance: review disclosures before exposing cards beyond loopback. |
| ADV-26 | `NoOptInPreservesGenericSkillAndRuntimeDiscovery` compares full serialized cards with/without an empty advertised list and retains runtime skill roots. Existing registry/A2A tests remain passing. |
| ADV-27 | Fixtures use standard Agent Skills YAML metadata; explicit-string-key, alias and core-schema tests enforce string semantics without a separate manifest. Native plugin packaging succeeds. |
| ADV-28 | Mapping test asserts A2A SDK `AgentCard`/`AgentSkill` serialization and deserialization, field values and omitted optional modes/examples. Existing JSON-RPC/HTTP+JSON tests pass. This is SDK/wire-shape evidence, not an independent external schema audit. |
| ADV-29 | Every runtime acceptance category above has automated coverage; ADV-20..25 are explicitly caller/author/operator guidance as specified. |

## Executed verification (Windows ARM64, December 11, 2026)

- Baseline `dotnet test .\RepoYak.sln`: **164 passed**.
- New feature tests were written and run before implementation: failed on the missing discovery/card APIs.
  Review subsequently found typed-equivalent duplicate YAML keys could throw; focused tests reproduced
  that failure and tagged-key lookup failures before normalization fixed them. A non-specific YAML
  string-tag regression was also reproduced before its fix.
- Final `dotnet test .\RepoYak.sln -c Release --nologo -v quiet`: **227 passed, 0 failed, 0 skipped**.
- `git diff --check`: passed.
- `.\scripts\pack-plugin.ps1`: generated the native plugin archive successfully.
- Self-contained Release publishes for `win-arm64` succeeded, both single-file and directory forms.
  Directory publish was used for direct access to the bundled runtime executable:

```powershell
dotnet publish .\src\RepoYak.Api\RepoYak.Api.csproj -c Release -r win-arm64 `
  --self-contained true -p:PublishSingleFile=false -o <disposable-release-directory>
dotnet run .\scripts\verify-runtime.cs --configuration Release `
  --artifacts-path <disposable-build-directory> -p:UseSharedCompilation=false -- `
  <release-directory>\runtimes\win-arm64\native\copilot-runtime.exe `
  <disposable-state-directory> <release-directory>\repoyak.exe
dotnet run .\scripts\verify-local-auth.cs --configuration Release `
  --artifacts-path <another-disposable-build-directory> -p:UseSharedCompilation=false -- `
  <release-directory>\runtimes\win-arm64\native\copilot-runtime.exe <disposable-oauth-state>
```

The final published build passed SDK protocol-3 handshake, user-input/elicitation callbacks,
standalone-extension regression, host health and valid catalog, advertised mapping and cache
responses, snapshot/restart refresh, registration/persistence/removal/shutdown and physical
session rotation. Local OAuth verification used its synthetic provider to check callback/token
exchange, cancellation, late callback rejection and rejected-code/state scenarios.
No live model inference, real provider credentials, production host/configuration, or installed
RepoYak replacement was used. This is a published-directory verification, not NuGet tool
installation verification. Other OS/RID execution remains for CI/review.

## Merge gate

Darrel Miller (`darrelmiller`) must approve the **final PR head**, and required checks must pass
before merge. Recheck the live head, effective repository rules, checks and review commit SHA
immediately before a normal, head-matched merge. No administrator bypass, forced merge,
stale approval or silence-as-approval is permitted.
