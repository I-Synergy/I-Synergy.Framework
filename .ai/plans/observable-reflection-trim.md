# Observable model reflection and trimming

## Council framing (written before any seat ran, 2026-12-05)

**Trigger:** the decision breaks a public contract of `ISynergy.Framework.Core`.

**Decision question:** How should model validation (`ObservableValidatedClass.Validate`, including nested models) and
model equality / property enumeration (`ObservableClass.Equals`, `ObservableValidatedClass.Equals`,
`ObservableClassExtensions.GetProperties`) be designed so that their IL2075 trim suppressions are gone?

**Constraints:**
- No warning-silencing mechanism of any kind may remain or be added (user requirement: nothing hidden by suppression).
- Validation, nested validation and equality must give correct, provable results under trimming and Native AOT.
- The WinUI and MAUI Windows Native AOT smoke apps must keep passing with no framework-owned trim/AOT warnings.
- Breaking public contracts is allowed (major upgrade).
- `.ai/reference/critical-rules.md` applies.

**Known options:** A: annotate the affected members `[RequiresUnreferencedCode]` where the language allows it.
B: each model declares its properties explicitly (abstract/virtual member or registration). C: a source generator
emits the property list per model. D: type-level `[DynamicallyAccessedMembers]` annotations. Other designs are open.

**Measured:** a type-level `DynamicallyAccessedMembers` on the base class did not remove IL2075 on
`this.GetType().GetProperties()` in `Validate` (one developer's Release build).

**Deadline:** none.

**Seats:** Design (architect), Rules (reviewer), Feasibility (developer). Chair: main conversation.

# Council Record — observable-reflection-trim

**Status:** ESCALATED TO USER (one point: equality of models without identity); the rest DECIDED
**Date:** 2026-12-05
**Trigger:** breaks a public contract.
**Seats:** Design → architect; Rules → reviewer; Feasibility → developer. One cross-examination round.

## Positions
| Seat | After cross-examination | Confidence |
|---|---|---|
| Design | D; adopts identity-or-reference equality, structural comparison moves to an explicit API; same change | medium-high |
| Rules | D (withdrew the property-store design); identity equality; structural equality kept without identity, type-based hash | high on D, medium on hash |
| Feasibility | D; identity-or-reference equality (changed), same runtime type; property-store design infeasible (auto-properties) | high that A fails, medium that D clears the build |

## Decision (agreed)
1. Annotate `IObservableClass` with `[DynamicallyAccessedMembers(PublicProperties)]`.
2. In `Validate` replace `PropertyType.GetInterfaces().Contains` with `IsAssignableFrom`; remove both suppressions.
3. `GetProperties` takes `IObservableClass`, not `object` (list callers first), or is deleted if nothing needs it.
4. Keep `[IgnoreValidation]` and `[Identity]`; find `[Identity]` on the runtime type (today the branch never runs).
5. `Equals` returns false for a different runtime type; equal objects return equal hash codes; non-default identity
   values compare and hash by identity. Same change, separate tests.
6. Acceptance: Release build with the trim analyzer shows 0 IL2075; WinUI and MAUI AOT smoke runs include nested
   validation and show no IL2112/IL2113; assigning a different instance with the same identity to a property must
   still store it (`SetValueCore` compares with `Equals`).

## Rationale
- Adopted: all — type-level annotation, supported by the in-repo precedent (`ViewModelExtensions` with `IViewModel`).
- Rejected: `RequiresUnreferencedCode` (not allowed on `Equals`, spreads from `Validate`); explicit lists (drift);
  property store (misses auto-properties and untouched properties); source generator (fallback only).
- Chair check: `SetValueCore` skips assignment when `Equals(value, previous)` is true, so identity equality alone
  would silently drop a reloaded entity with the same identity; hence acceptance item 6.

## Recorded dissent (verbatim)
> **Rules:** "**Do not switch identity-less models to reference equality.** `SetValueCore` uses `Equals(value, previous)` (`ObservableClass.cs:182`) to decide whether to raise `PropertyChanged` for nested model values. Changing equality semantics changes when change notifications fire, which is a consumer-visible break that should not ride along here."

> **Design:** "A structural hash over mutable properties would change on every `SetValue`, so structural `Equals` cannot stay in `Equals`."

## Reopen conditions
- IL2075 remains after item 2 → reconvene (source generator).
- AOT smoke publish reports IL2112/IL2113 traced to the new annotation → reconvene.

## Escalation
Equality of two models without an identity: by reference (Design, Feasibility; value comparison moves to an explicit
method) or by property values as today with a type-based hash (Rules). This is a product decision.

**User decision (2026-12-05): by reference.** Without a non-default identity value, `Equals` is reference equality and
`GetHashCode` the reference hash; comparing property values moves to an explicit method or comparer.
