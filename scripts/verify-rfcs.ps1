<#
.SYNOPSIS
Validates RepoYak RFC lifecycle metadata and published-document immutability.

.DESCRIPTION
Checks the HTML RFC registry and its draft and published documents for:

- duplicate registry identifiers;
- registry anchors, statuses, and identifiers that do not agree;
- draft identifiers that already use an RFC number;
- draft documents that do not link to their registry entry;
- published RFC filenames, identifiers, statuses, version-history links, and SHA-256 checksums;
- modifications to or deletion of an existing published RFC relative to BaseCommit.

The verifier does not parse normative prose or check drafts for implementation
drift. Drafts are mutable design input; published RFCs are conformance references.

.PARAMETER BaseCommit
Optional base commit used for a Git range comparison. When supplied, any non-addition
change below rfcs/published relative to BaseCommit...HEAD fails validation.

.EXAMPLE
.\scripts\verify-rfcs.ps1

Validates current registry and document consistency without comparing immutable
published files to repository history.

.EXAMPLE
.\scripts\verify-rfcs.ps1 -BaseCommit origin/main

Also rejects edits to or deletion of existing files below rfcs/published.
#>
[CmdletBinding()]
param(
    [string]$BaseCommit
)

$ErrorActionPreference = 'Stop'

function Get-NormalizedSha256 {
    param(
        [Parameter(Mandatory)]
        [string]$Path
    )

    $content = (Get-Content $Path -Raw).Replace("`r`n", "`n")
    $bytes = [System.Text.UTF8Encoding]::new($false, $true).GetBytes($content)
    $hash = [System.Security.Cryptography.SHA256]::HashData($bytes)
    [System.BitConverter]::ToString($hash).Replace('-', '').ToLowerInvariant()
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$indexPath = Join-Path $repoRoot 'rfcs\index.html'
$index = Get-Content $indexPath -Raw

$identifiers = [regex]::Matches($index, 'itemprop="identifier"\s+content="([^"]+)"') |
    ForEach-Object { $_.Groups[1].Value }
if ($identifiers.Count -ne ($identifiers | Select-Object -Unique).Count) {
    throw 'The RFC registry contains duplicate identifiers.'
}

$articles = [regex]::Matches($index, '(?s)<article id="([^"]+)".*?</article>')
foreach ($article in $articles) {
    $id = $article.Groups[1].Value
    $body = $article.Value
    $identifier = [regex]::Match($body, 'itemprop="identifier"\s+content="([^"]+)"')
    $status = [regex]::Match($body, 'itemprop="creativeWorkStatus">(.*?)<')
    if (-not $identifier.Success -or -not $status.Success) {
        throw "Registry entry '$id' is missing an identifier or status."
    }
    if ($id -ne $identifier.Groups[1].Value) {
        throw "Registry anchor '$id' does not match its identifier."
    }
    if ($status.Groups[1].Value -eq 'Draft' -and
        ($id -notmatch '^draft-[a-z0-9]+(?:-[a-z0-9]+)*$' -or $id -match '^rfc-')) {
        throw "Draft entry '$id' must use a descriptive draft identifier, not an RFC number."
    }
    if ($status.Groups[1].Value -ne 'Draft' -and $id -notmatch '^rfc-\d{4}$') {
        throw "Non-draft entry '$id' must use a published RFC number."
    }
}

$drafts = Join-Path $repoRoot 'rfcs\drafts'
Get-ChildItem $drafts -Filter '*.html' -File | ForEach-Object {
    $content = Get-Content $_.FullName -Raw
    $id = [regex]::Match($content, 'itemprop="identifier"\s+content="([^"]+)"')
    $versionHistory = [regex]::Match($content, 'rel="version-history"\s+href="([^"]+)"')
    if (-not $id.Success -or $id.Groups[1].Value -notmatch '^draft-[a-z0-9]+(?:-[a-z0-9]+)*$') {
        throw "Draft '$($_.Name)' must declare a descriptive draft identifier."
    }
    $expectedLink = '../index.html#' + $id.Groups[1].Value
    if (-not $versionHistory.Success -or $versionHistory.Groups[1].Value -ne $expectedLink) {
        throw "Draft '$($_.Name)' must link to its registry entry."
    }
}

$published = Join-Path $repoRoot 'rfcs\published'
Get-ChildItem $published -Filter '*.html' -File | ForEach-Object {
    $content = Get-Content $_.FullName -Raw
    $id = [regex]::Match($content, 'itemprop="identifier"\s+content="(RFC-\d{4})"')
    $versionHistory = [regex]::Match($content, 'rel="version-history"\s+href="([^"]+)"')
    if (-not $id.Success -or -not $versionHistory.Success) {
        throw "Published RFC '$($_.Name)' must declare an identifier and version-history link."
    }
    if ($versionHistory.Groups[1].Value -notmatch '^\.\./index\.html#rfc-\d{4}$') {
        throw "Published RFC '$($_.Name)' has an invalid version-history link."
    }
    if ($_.Name -ne ($id.Groups[1].Value.ToLowerInvariant() + '.html')) {
        throw "Published RFC '$($_.Name)' does not match its identifier."
    }
    $hash = Get-NormalizedSha256 $_.FullName
    $anchor = $id.Groups[1].Value.ToLowerInvariant()
    $entry = [regex]::Match($index, '(?s)<article id="' + [regex]::Escape($anchor) +
        '".*?</article>')
    if (-not $entry.Success) {
        throw "Published RFC '$($_.Name)' is missing from the registry."
    }
    $entryStatus = [regex]::Match($entry.Value, 'itemprop="creativeWorkStatus">(.*?)<')
    if (-not $entryStatus.Success -or $entryStatus.Groups[1].Value -notin @(
        'Published', 'Superseded', 'Obsolete'
    )) {
        throw "Published RFC '$($_.Name)' has an invalid registry status."
    }
    $checksumPattern = 'itemprop="checksum"\s+content="' + [regex]::Escape($hash) + '"'
    if ($entry.Value -notmatch $checksumPattern) {
        throw "Published RFC '$($_.Name)' checksum is missing or stale in the registry."
    }
}

if ($BaseCommit) {
    $changed = @(git -C $repoRoot diff --name-status "${BaseCommit}...HEAD" -- 'rfcs/published')
    if ($LASTEXITCODE -ne 0) {
        throw "Could not compare published RFCs against '$BaseCommit'."
    }
    foreach ($line in $changed) {
        $parts = $line -split "`t"
        if ($parts.Count -lt 2) { continue }
        if ($parts[0] -ne 'A') {
            throw "Published RFCs are immutable: blocked '$line'."
        }
    }
}

Write-Output "RFC registry validated ($($identifiers.Count) entries)."
