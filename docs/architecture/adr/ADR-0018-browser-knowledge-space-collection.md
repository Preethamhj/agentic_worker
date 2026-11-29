# ADR-0018: Curated browser knowledge-space collection

Status: Accepted (2026-11-29)

## Decision

Browser knowledge spaces begin with an explicit, user-curated collection. A
collection contains a name, creation time, a page budget, a link-depth budget,
and unique visible-link selections from one current `BrowserPageDisclosure`.
The default budget is 25 pages and depth 1; bounds are 1--200 pages and 0--2
hops. A selection cannot include an unknown, duplicate, hidden, disabled, or
otherwise undisclosed link.

This first phase only creates the bounded local collection domain record. It
does not fetch or crawl pages, persist content, disclose page content to
Ollama, answer questions, or alter browser navigation. Existing ADR-0017
preview consent, credential filtering, signed-action and verification rules
remain unchanged.

## Consequences

Later ingestion must use browser-mediated navigation and require its own
explicit collection/import consent. It must retain local provenance and avoid
cookies, credentials, form values, raw DOM, and model instructions. Query
answering must retrieve bounded local excerpts with citations; it cannot use a
collection as authority to browse or disclose arbitrary new pages.
