# Event sourcing reflection and trimming

## Council framing (written before any seat ran, 2026-12-05)

**Trigger:** the decision may break public contracts of the event sourcing libraries.

**Decision question:** How should event type resolution, event serialization and aggregate creation
(`DefaultEventTypeResolver`, `JsonReflectionEventSerializer` in `ISynergy.Framework.EventSourcing.EntityFramework`,
`ReflectionAggregateFactory` in `ISynergy.Framework.EventSourcing.Storage`, and the interfaces they implement) be
designed so that their trim/AOT suppressions are gone?

**Constraints:**
- No warning-silencing mechanism of any kind may remain or be added (user requirement: nothing hidden by suppression).
- What the libraries promise under trimming and Native AOT must be true and provable. The EF Core based library follows
  EF Core's contract (annotated, not `IsAotCompatible`; decided 2026-12-02).
- Stored events written by earlier versions must stay readable, or a migration must be stated.
- Breaking public contracts is allowed (major upgrade).
- `.ai/reference/critical-rules.md` applies.

**Known options:** A: annotate the interface members `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]`.
B: explicit registration of event and aggregate types with source-generated serialization metadata, replacing the
reflection implementations. C: keep reflection implementations as opt-in, annotated registration, beside AOT-safe ones.
D: a source generator. Other designs are open.

**Measured:** putting `[RequiresUnreferencedCode]` on the implementations alone fails the build with IL3051/IL2046
because the interface members are not annotated.

**Deadline:** none.

**Seats:** Design (architect), Rules (reviewer), Feasibility (developer). Chair: main conversation.

# Council Record — eventsourcing-reflection-trim

**Status:** DECIDED
**Date:** 2026-12-05
**Trigger:** breaks public contracts.
**Seats:** Design → architect; Rules → reviewer; Feasibility → developer. One cross-examination round.

## Positions
| Seat | After cross-examination | Confidence |
|---|---|---|
| Design | Extend the existing safe types (changed); eager scanning; each path writes what it wrote; typed query by all names | medium-high |
| Rules | New registry/builder types replacing the old ones (changed); lazy delegate fallback if measured clean; write `FullName` | medium-high on direction |
| Feasibility | Extend existing types; eager scanning (changed from lazy); each path writes what it wrote | high on scanning and names |

## Decision
1. Interfaces are not annotated. Delete `DefaultEventTypeResolver`, `JsonReflectionEventSerializer`,
   `ReflectionAggregateFactory`. Reflection exists only in annotated registration methods that scan **eagerly** over
   explicitly named assemblies and produce plain maps. No suppressions.
2. Extend the existing types: `DictionaryEventTypeResolver` gets read aliases plus a write name per type (the existing
   constructor writes the registered key); `JsonSourceGeneratedEventSerializer` takes an `IJsonTypeInfoResolver` and
   owns its options (`PropertyNameCaseInsensitive = true`, PascalCase, not indented);
   `DictionaryAggregateFactory` gets safe generic registration.
3. Written names: the scan path writes `FullName`; explicit maps write their key; generic registration defaults to
   `FullName` with an override. Reading accepts `FullName`, plus `Name` where unambiguous. A key mapped to two
   different types throws at construction. No stored rows are rewritten.
4. Keep the string `GetEventsByTypeAsync`; add a typed overload that queries every name of the type.
5. Acceptance: analyzer build with 0 IL diagnostics, including inside lambdas in annotated methods (if not, drop
   scanning and keep explicit registration only); golden tests reading payloads and names written by the old
   reflection path, including through a context that declares camelCase.

## Rationale
- Adopted: all — no interface annotation (it would mark the safe path unsafe). Design and Feasibility — reuse
  (critical rule 16), eager scanning (deterministic, fails at startup), per-path write names (no silent change for
  existing explicit deployments). Design — omit an ambiguous short alias on the scan path, which never stored one.
- Rejected: Rules — replacement types; lazy fallback; `FullName` as default for explicit maps. Rules and Feasibility —
  throwing on any ambiguous short name during scanning. Source generator — no capability gained.

## Recorded dissent (verbatim)
> **Rules:** "The existing `DictionaryEventTypeResolver` cannot do what the compatibility requirements need."

> **Rules:** "So I accept Z's lazy delegate as the reflection fallback inside X's registry, used only on a registry miss. That removes the strongest objection to my own position: types in assemblies loaded after startup would otherwise be missed."

> **Rules:** "**Name written by default: FullName**, with a per-entry override."

## Known cost
Event types in assemblies not named at registration are no longer found. `AggregateRepository` skips an event it
cannot resolve (lines 125-129), so such a miss is silent. That skip predates this change.

## Reopen conditions
- The analyzer reports diagnostics inside annotated registration lambdas → reconvene.
- Consumers need event assemblies loaded after startup → reconvene (lazy fallback).
- Existing stores hold names that are neither `FullName` nor `Name` → reconvene (migration).
