# RepoYak RFCs

RepoYak RFCs are HTML documents intended to define implementation contracts.

## Scope and document choice

"RFC" describes a local, RFC-style contract in this repository. It does not imply
publication by the IETF, IETF consensus, or a conformance relationship to an IETF
document.

Use an RFC for behavior that needs a durable, implementable contract, especially
when independent implementations or consumers depend on a protocol, service
boundary, library API, data format, plugin model, or security boundary. Such
contracts benefit from precise requirements, explicit conformance criteria, and an
immutable publication history.

An end-user product feature is not automatically an RFC. Frequently evolving user
experience, interaction design, visual design, workflows, rollout choices, and
success measures usually belong in a product or design document. Architectural
tradeoffs and the history of a decision belong in an ADR. Product documentation
should describe current user-facing behavior without turning every UX iteration
into an immutable standards-style publication.

A product can still have RFCs. Use one when a product decision creates a stable
externally observable contract—for example, a command-line interface, extension
format, persistence format, compatibility guarantee, or network protocol. The
criterion is durability and implementability, not whether the repository ships an
end-user product.

Keep the document type aligned with the question it answers:

- **RFC:** what independent components must implement and how conformance is
  established;
- **ADR:** why a particular tradeoff was selected and what consequences followed;
- **product or design document:** what user problem is being solved, which
  experience is proposed, and how it will be evaluated and delivered;
- **user documentation:** how the current product works and should be used.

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
