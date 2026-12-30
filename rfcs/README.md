# RepoYak RFCs

RepoYak RFCs are HTML documents intended to define implementation contracts.

## Lifecycle

- `drafts/` contains mutable work in progress.
- `published/` contains immutable, published RFCs.
- `errata/` contains non-normative errata for published RFCs.
- `index.html` is the mutable, authoritative lifecycle registry for every RFC.

Publication is an explicit reviewed move from `drafts/` into `published/`. Drafts use
stable descriptive identifiers such as `draft-secret-management`; only publication
assigns the next `RFC-####` number and immutable published filename.

## Immutability

Do not modify or delete the contents of a document in `published/` after publication.
Add non-normative corrections as errata. Make technical or normative changes in a new
RFC that explicitly identifies the RFC it replaces. The registry, never the immutable
document, records `superseded` status and links to the replacement.

An erratum cannot change conformance requirements. If a correction affects required
behavior, publish a replacement RFC instead.

## Registry

`index.html` is the single authoritative source for:

- draft identifier or published RFC number, title, author, and publication date;
- draft, published, obsolete, or superseded status;
- links to replacement RFCs;
- links to errata;
- the immutable published-document checksum.

Known differences found during implementation review are tracked separately in
[the implementation drift log](implementation-drift.html). The log is mutable
review state; it does not amend published RFC content.

Draft and published RFCs link to their stable registry anchor in `index.html` through
`rel="version-history"`. The registry may change as lifecycle metadata changes; the
published RFC body may not. Drafts are mutable and are not checked for drift from the
implementation. Published RFCs are conformance references; any implementation change
that alters their requirements is handled through replacement and errata policy, not
silent synchronization.

## Verification

Run:

```powershell
.\scripts\verify-rfcs.ps1
```

CI additionally supplies `-BaseCommit` so publication immutability can be checked
against the pull request base. The verifier enforces:

- unique registry identifiers and matching anchor/identifier pairs;
- descriptive `draft-*` identifiers for drafts;
- draft links to their stable registry entries;
- numbered `rfc-####.html` filenames for published RFCs;
- published status and `rel="version-history"` links;
- registry SHA-256 checksums that match published RFC UTF-8 bytes with LF line endings;
- no modification or deletion of an existing file under `rfcs/published/`.

The verifier intentionally does **not** interpret normative prose or test drafts
for implementation drift. Drafts are reviewed against the implementation as a
publication activity. Published RFCs are immutable conformance records; later
implementation changes must be reconciled through errata or a replacement RFC.

## Publication checklist

Before publication:

1. Resolve blocking open questions.
2. Verify that normative language and conformance criteria are complete.
3. Assign a stable `RFC-####` identifier.
4. Add the identifier's registry entry and immutable status-link.
5. Record the published document's SHA-256 checksum in the registry.
6. Move the final HTML document into `published/`.
7. Obtain CODEOWNER approval.
