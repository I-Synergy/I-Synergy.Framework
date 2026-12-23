# Event store tenant guard (audit findings 3 and 4)

## Council framing (written before any seat ran)

**Decision question:** How should the event-sourcing libraries treat the `tenantId` that callers pass to the event store, snapshot store, archive reader and archiver, given that these APIs bypass the EF tenant query filter and today never compare that value with the authenticated tenant (`ITenantService`)?

**Trigger:** breaks or reshapes a public contract AND alters the existing security posture (authn/authz and exposure surface).

**Where:** `src/ISynergy.Framework.EventSourcing.EntityFramework/Services/EventStore.cs` (`AppendEventAsync`, `AppendEventsAsync`, `SaveSnapshotAsync`, `IgnoreQueryFilters()` around lines 52-110 and 251-268; `ITenantService` is injected but never compared), `src/ISynergy.Framework.EventSourcing.Storage/Services/EventArchiveReader.cs` (34-57) and `EventArchiver.cs`.

**Constraints:**
- Backward compatibility for existing consumers matters: published NuGet packages, hosts that run projections and archive jobs with no HTTP request or tenant context.
- A host that passes a client-influenced tenant ID must not be able to read or write another tenant's streams by default, if that can be achieved.
- Legitimate cross-tenant work (projections, archiving, admin tools) must stay possible.
- AGENTS.md rules apply (CQRS, explicit CancellationToken, no repositories, consumer skills updated with API changes).

**Known options (listed in no order of preference):**
- Option (B): additive opt-in strict mode, default behaviour unchanged.
- Option (C): leave behaviour as is, document that callers must pass server-derived tenant IDs.
- Option (A): enforce `ITenantService.TenantId == tenantId` by default, with an explicit system-scope opt-in for background jobs and projections.
- Others the seats propose.

**Deadline:** none.

**Seats:** Design (architect), Rules (reviewer), Security (security), Feasibility (developer). Verifiability omitted: it would not add a distinct mandate here.

# Council Record — event-store-tenant-guard

**Status:** ESCALATED TO USER (chair recommendation below; unresolved dissent on the default)
**Date:** 2026-12-18
**Trigger:** public-contract change and change to the existing security posture
**Decision question:** see framing above
**Seats:** Design → architect, Rules → reviewer, Security → security, Feasibility → developer. Chair held no seat.
**Process note:** each seat ran as a separate fresh invocation. No cross-examination round was run: the positions already agree on the shape (guard plus explicit system scope, default flip at a major version) and differ only on the default, which a debate cannot settle without consumer data. The one open fact (what `TenantContext.TenantId` returns outside a request) was checked by the chair instead.

## Positions
| Seat | Position (summary) | Confidence |
|---|---|---|
| Security | B now: opt-in strict mode with an explicit, auditable system scope; flip default at next major | medium-high on exposure, medium on ranking |
| Rules | B, plus a narrow default-on guard when an ambient tenant exists | medium-high (~70%) |
| Design | B hardened: one shared guard, modes Off/Warn/Enforce, `IDisposable` system scope, Warn first | medium-high |
| Feasibility | A: check `tenantId == ambient or system scope` at `EventStore` append/snapshot and `EventArchiveReader`; archiver untouched | high on call sites, medium on background-host impact |

## Facts verified by the chair
- `TenantContext.TenantId` returns `Guid.Empty` when nothing is set (`AspNetCore.MultiTenancy/TenantContext.cs`), and `TenantContext.Use(tenantId)` already exists for workers that impersonate a tenant. So hosts with no tenant context see `Guid.Empty`, and a hard default-on check would break them.
- The in-repo write path (`AggregateRepository.cs:122`) already passes the ambient tenant, and the sample archive endpoint passes `tenantService.TenantId`.
- `EventArchiver` uses the context directly, is cross-tenant by design and has no `ITenantService`; no check is needed there.

## Decision (chair's recommendation, needs user sign-off)
Add one shared tenant guard, called from `EventStore.AppendEventAsync`/`AppendEventsAsync`/`SaveSnapshotAsync` and `EventArchiveReader`, with three modes:
1. **Ambient** (new default): when an ambient tenant exists (`ITenantService.TenantId != Guid.Empty`) and differs from the passed `tenantId`, throw `UnauthorizedAccessException` without revealing the other tenant's data (also stop leaking the other tenant's version in the concurrency message). When no ambient tenant exists, allow and log a warning once.
2. **Strict** (opt-in): also deny when no ambient tenant exists and no system scope is open. Becomes the default at the next major version.
3. **Off** (opt-in escape): the old behaviour, for hosts that need time to migrate.
Cross-tenant work uses an explicit, scoped, logged system scope (an `IDisposable` scope, not a bool parameter). `EventArchiver` is left alone and documented as a trusted job. The consumer skill and `tests/skills` example change in the same commit.

## Rationale
- Adopted from Security and Design: shared guard, explicit auditable system scope, fail closed in Strict, default flip at a major version. Adopted from Rules: default-on when an ambient tenant exists, because only a host that already passes a mismatched tenant is affected. Adopted from Feasibility: the check points and leaving the archiver alone.
- Rejected: C alone (leaves the hole for every consumer); A as an unconditional default now (breaks workers with no tenant context, `Guid.Empty`); opt-in-only B (protects only the hosts that already know).

## Recorded dissent (verbatim)
> **Feasibility:** "Do not ship B alone: its default leaves the hole open. Do not ship C alone: the methods are public NuGet API and take an arbitrary tenantId." and, against its own position: "A changes behavior for published consumers that pass tenant IDs from message payloads, not from ITenantService. Those are legitimate in worker hosts."
> **Security:** "Opt-in security controls are rarely enabled. Most consumers will stay on the vulnerable default, and the library will be known as safe while shipping unsafe."
> **Design:** "An opt-in guard that is off by default protects nobody. Most hosts never read the option, so the vulnerable default stays."

## Reopen conditions
- A shipped consumer is found passing payload-supplied tenant IDs while an ambient tenant exists → add a documented system scope for it, do not drop the guard.
- Warn logs in the Ambient mode show near-zero no-context calls → move the default to Strict before the next major.
- `ITenantService` gains a way to tell "unset" from "system" → simplify the scope.

## Escalation
Decision needed from the user: ship the recommended Ambient default (a behaviour change for hosts that pass a tenant that differs from the ambient one), or the strictly additive opt-in B.

## Changed decision: Strict is the default
The default of `EventSourcingTenantGuardOptions.Mode` is now `Strict`, not `Ambient` as decided above. The owner asked to fix all red team findings, which include that a call without an ambient tenant was allowed by default. This settles the recorded dissent in favour of the secure default, without waiting for the next major version. It is a breaking change for hosts that call the guarded methods without a tenant: they open an `EventSourcingSystemScope`, set the tenant with `TenantContext.Use`, or set `Mode = Ambient`. The change is kept in its own commit so it can be reverted alone.
