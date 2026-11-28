# 8. Publish requirements relaxed so imported firearms can go live

Status: Accepted (2026-11-28). Supersedes the publish gate in ADR-0004.

## Context
ADR-0004 let a firearm be published only with a country of origin, a design date, an operating mechanism and a published primary cartridge, and a cartridge only with a type and a country. Wikidata never supplies the operating mechanism, nor the type of a cartridge, so after a full import (2,220 firearms, 218 cartridges) not one firearm could be published without filling those in by hand, one page at a time. The encyclopedia stayed at its 15 seeded firearms.

Alternatives considered: keep the gate and fill the gaps in the admin (complete pages, but months of hand work before the site has content); infer the mechanism from Wikidata's classes (unreliable: "assault rifle" says nothing about how it operates).

## Decision
- A firearm needs a country of origin, a design date and a published primary cartridge. The operating mechanism is optional; a page without one leaves that row out.
- A cartridge, like a person or an organization, needs only a name.
- A `publish-ready` CLI command publishes every draft that meets these requirements (people, organizations and cartridges first, then firearms), runs as a dry run with `--dry-run`, and expires the whole site cache once. This replaces Phase 7's "no bulk publish" for imported drafts; the admin's per-page Publish button is unchanged.

## Consequences
- Published pages can be stubs (no mechanism, no prose); they fill in as admins edit and imports refresh. Mechanism-based browsing (`/mechanisms`) covers fewer firearms until mechanisms are added.
- Imports still never publish anything; publishing stays an explicit act, now one command for the ready drafts.
- Making a field required again later means unpublishing the pages that lack it.
