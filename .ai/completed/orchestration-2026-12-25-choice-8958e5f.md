# Merge the template changes

**Date:** 2026-12-25
**By:** I-Synergy.Orchestration, a model reviewed by a second one
**Reason:** pull request #204, at commit 8958e5f

## What was done

I applied the template's owner-scoping change to all nine files, keeping the project's own naming and error style. I only edited files; nothing was built or tested, since the task said no shell was needed. A shell comparison of the project and template files was blocked by the permission gate, so I worked from `template.diff` and the files themselves.

The project's copies are an older shape than the template's, with concrete names like `Budget` and `Debt` and no paging or `ResourceNotFoundException`. I applied each hunk that had a counterpart.

- **`.ai/patterns/cqrs-patterns.md`:**
  - Added `OwnerId` to the command and query records.
  - Filtered every lookup and list on the owner, and set `OwnerId` on create.
  - Added the Owner Scoping section and the "Looking Up by Identifier Alone" pitfall.
  - Made the owner part of the event-sourced create and delete handlers.
  - Applied the update-handler change that treats zero affected rows as success.
- **`.ai/patterns/object-oriented-programming.md`:** Threaded `ownerId` through the repository, facade, caching-proxy, command and template-method examples, with the owner in the cache keys.
- **`.ai/patterns/api-patterns.md`:** Added a short owner-scoping intro to the Authorization Patterns section.
- **`.ai/patterns/service-oriented-architecture.md`:** Added `.RequireAuthorization()` and explanatory comments to the v1 and v2 route groups.
- **`.ai/reference/critical-rules.md`:** Updated rules 1–6 with `OwnerId`, owner-filtered lookups, `ClaimsPrincipal` in the endpoint example and the owner note under rule 4.
- **`.ai/reference/templates/*.txt`:**
  - **Command and query handlers:** Added `OwnerId` and owner-filtered lookups.
  - **Endpoint:** Takes `ClaimsPrincipal user`, passes `CallerOwnerId(user)` into each command and query, and gained the helper.
- **`AGENTS.md`:**
  - Added the Working Agreement section and the "keep the file short" line.
  - Added `OwnerId` to the rule 1 example.
  - Added the owner filter and the owned-data bullet to rule 2.

I skipped three template hunks that have no counterpart here:
- **Rule 18 intro:** The project's endpoint rule already declares `401` everywhere, so the template's reworded scaffold sentence doesn't apply.
- **AGENTS.md rule 10:** The same reasoning applies.
- **Template-only exception and paging changes:** `ResourceNotFoundException`, `DomainRefusalException`, `PagingLimits` and the reworded endpoint header comment don't exist in the project's older copies. Where the template used `ResourceNotFoundException`, I kept the project's `InvalidOperationException`.

## Review

The patch brings the template's owner-scoping changes (OwnerId parameters, owner-filtered lookups, CallerOwnerId, RequireAuthorization, the AGENTS.md working agreement) into all nine files. It keeps the project's own names, exception types and query shapes. It correctly skips the hunks about 401 and authorization wording, because the project already declares authorization and 401 metadata.
