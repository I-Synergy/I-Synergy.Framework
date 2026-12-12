# Enum description methods and trimming

## Council framing (written before any seat ran, 2026-12-05)

**Trigger:** the decision changes a public contract of `ISynergy.Framework.Core`; the user asked for a council.

**Decision question:** How should `EnumExtensions.GetDescription` / `GetLocalizedDescription`
(`src/ISynergy.Framework.Core/Extensions/EnumExtensions.cs`) be designed so that its IL2075 trim suppression is gone?

**Constraints:**
- No warning-silencing mechanism of any kind may remain or be added (user requirement: nothing hidden by suppression).
- Correct description text under trimming and Native AOT must be provable, for callers that hold a concrete enum
  type and for callers that only hold `System.Enum` (the WinUI, MAUI and WPF converters; Physics `UnitBase`).
- The WinUI and MAUI Windows Native AOT smoke apps must keep passing with no framework-owned trim/AOT warnings.
- Breaking public contracts is allowed (user: this will be a major upgrade).
- `.ai/reference/critical-rules.md` applies.

**Known options:** A: only overloads for statically known enum types (`where T : struct, Enum`), no `GetType()`.
B: annotate the `System.Enum`-typed path `[RequiresUnreferencedCode]`. C: a registry that applications fill with their
enum types. Other designs are open.

**Measured:** in both smoke apps under Native AOT (with the suppression present) the description text was returned
for a typed call, a `System.Enum`-typed call, and a boxed enum that no typed call names.

**Deadline:** none.

**Seats:** Design (architect), Rules (reviewer), Feasibility (developer). Chair: main conversation.

# Council Record — enum-description-trim-annotation

**Status:** DECIDED
**Date:** 2026-12-05
**Trigger:** breaks a public contract; requested by the user.
**Decision question:** as framed above.
**Seats:** Design → architect; Rules → reviewer; Feasibility → developer. One cross-examination round.

## Positions
| Seat | Position after cross-examination | Confidence |
|---|---|---|
| Design | Typed overloads + registry; unregistered returns `ToString()` (changed from throwing); `TryGetDescription`; explicit registration only; no attribute change required | high on design, medium on feature switch not being silencing |
| Rules | Typed overloads + registry; `ToString()`; `TryGet…`; add `ResourceKey`; typed calls self-register; Physics registers its enums; withdraws feature switch | high on design, medium on fallback |
| Feasibility | Typed overloads + registry; `ToString()`; `TryGetDescription`; explicit registration only; Core registers `Themes`; no feature switch | high that annotation-only fails, medium-high on zero warnings |

## Decision
1. Typed overloads `GetDescription` / `GetLocalizedDescription<[DynamicallyAccessedMembers(PublicFields)] TEnum>(this TEnum)`
   `where TEnum : struct, Enum`, reading `typeof(TEnum)`; no `GetType()` member reflection.
2. Non-generic `this Enum` overloads that only look up `value.GetType()` in the existing `EnumTypeRegistry`, whose
   `Register<[DynamicallyAccessedMembers(PublicFields)] TEnum>()` captures the `FieldInfo`s. Attributes are read per call.
3. Unregistered type returns `ToString()`. Add `TryGetDescription` and `TryGetLocalizedDescription` (`this Enum`).
4. Registration is explicit; typed calls do not register. `EnumTypeRegistry` itself registers `Themes`.
5. No feature switch, no source generator, no change to `LocalizedDescriptionAttribute`.
6. Both smoke apps register their enums and assert the registered and the unregistered result.
7. Both suppressions are removed. Docs and CHANGELOG ([BREAKING]) state: a `System.Enum` value yields attribute text
   only for registered enum types, on JIT as well as AOT.

## Rationale
- Adopted: all seats — typed path and registry; annotating the `System.Enum` path (option B) fails because
  `IValueConverter.Convert` cannot carry `[RequiresUnreferencedCode]` (IL2046), which also overturns the chair's
  earlier recommendation of B. Rules and Feasibility — `ToString()` rather than throwing, since a throwing converter
  breaks the screen. Design — `TryGet…` so a missing registration is testable. Design and Feasibility — explicit
  registration only, so output never depends on call order.
- Rejected: Rules — self-registration from typed calls (order-dependent). Rules — registering Physics `Units` /
  `UnitTypes`: `UnitBase` is a typed caller and these carry `[Description]`, which the converters
  (`GetLocalizedDescription`) do not read. Rules — `ResourceKey` caching: reading per call already follows the culture;
  it can be a later, separate change. Pure option A — converters only hold `System.Enum`.
- Out of scope: `EnumToArrayConverter` (WinUI, WPF) and `EnumKeyValueCollection` ignore both attributes.

## Recorded dissent (verbatim)
> **Rules:** "**Self-registration from typed calls: keep.** It is plain code with no initializer involved. Every enum a typed overload names is registered as a side effect, and the analyzer can prove it."

> **Rules:** "Physics should register both explicitly at its public entry point, its DI or service-registration extension if it has one, or otherwise in a static initializer of a Physics type it owns. Relying on construction order is not deterministic."

> **Rules:** "With X, a minor one: I prefer caching `ResourceKey` over reading attributes per call."

## Known cost (all seats' self-objection)
Applications that bind an enum through a converter without registering it show the member name instead of the
description, with no warning, including on untrimmed builds where it works today.

## Reopen conditions
- A source generator registers described enums and passes both AOT smoke apps with no manual `Register` call → reconvene.
- A documented .NET guarantee, honoured by the analyzer, lets `Enum.GetType()` members be read without IL2075 → reconvene.
- Consumers report missing registrations as a recurring defect → reconvene (feature switch or generator).
