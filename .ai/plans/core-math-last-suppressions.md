# Last trim/AOT suppressions in Core and Mathematics

## Council framing (written before any seat ran, 2026-12-04)

**Trigger:** removing the suppressions needs a break of a public contract or a change in behaviour of
`ISynergy.Framework.Core` / `ISynergy.Framework.Mathematics`; the user asked that such choices go through a council.

**Decision question:** How should each of these three sites be designed so that its suppression is gone?

1. `src/ISynergy.Framework.Core/Serializers/DefaultJsonSerializers.cs` (IL3050, the runtime string enum converter in
   the options shared by the reflection factories and `WithContext`).
2. `src/ISynergy.Framework.Mathematics/Common/ElementSize.cs` (IL3050, size of an element of a runtime `Type`),
   including the public members that reach it.
3. `src/ISynergy.Framework.Mathematics/IO/NumPy` `NpzDictionary.OpenEntry` (IL2026/IL3050, reached from interface
   and public members of the dictionary).

**Constraints:**
- No warning-silencing mechanism of any kind may remain or be added (user requirement: nothing hidden by suppression).
- What the libraries promise under trimming and Native AOT must be true and provable. `IsAotCompatible` returns to a
  library only when it has no suppression, builds with 0 IL diagnostics and a Native AOT run proves it.
- Any change in serialized JSON, computed results, exceptions, load timing or memory use must be stated.
- Breaking public contracts is allowed (major upgrade).
- `.ai/reference/critical-rules.md` applies.

**Known options:** open per site. Each of: annotate the public members that reach the site; require callers to supply
type information (registration, generic overloads, source-generated metadata); restrict the supported inputs; change
when the reflection happens; change the type's implemented interfaces. Other designs are open.

**Measured (code reading and the current build state):**
- `WithContext` is the AOT path of the serializer factory; an earlier AOT run proved a string enum round trip through it.
- `ElementSize.Of` is used in `MatNode.cs`, `NpyFormat.Writer.cs`, `Matrix.Common.cs`, `Matrix.Conversions.cs` and
  `Matrix.Tensor.cs`; public `Matrix.GetNumberOfBytes` reaches it.
- `NpzDictionary.OpenEntry` has six callers inside the class, all reached through public or interface members; the
  constructor is already annotated `RequiresUnreferencedCode` / `RequiresDynamicCode`.

**Deadline:** none.

**Seats:** Design (architect), Rules (reviewer), Feasibility (developer). Chair: main conversation.

# Council Record — core-math-last-suppressions

**Status:** DECIDED
**Date:** 2026-12-04
**Trigger:** breaks a public contract / changes behaviour.
**Seats:** Design → architect; Rules → reviewer; Feasibility → developer. One cross-examination round.

## Positions
| Seat | After cross-examination | Confidence |
|---|---|---|
| Design | Converter only on the reflection path; `RuntimeHelpers.SizeOf` (changed); class-level annotations (changed, with reservation) | high / high / medium-high |
| Rules | The same three (unchanged) | high on technique; site 3 depends on how the user constraint is read |
| Feasibility | The same three (unchanged), measured in a throwaway Native AOT build | high |

## Decision
1. **JSON:** remove `CreateEnumConverter` and its suppression. Only `CreateDefault` / `CreateWeb` add
   `new JsonStringEnumConverter()`. `WithContext` adds no enum converter; string enums come from the caller's context
   (`UseStringEnumConverter = true` or `JsonStringEnumConverter<TEnum>`). State this in the XML docs of `WithContext`
   and the AspNetCore context overloads, and in the CHANGELOG as [BREAKING]: without opt-in, enums are written as
   numbers and reading a string value throws `JsonException`. No runtime opt-in detection.
2. **ElementSize:** `RuntimeHelpers.SizeOf(type.TypeHandle)` for value types, `NotSupportedException` for reference
   types, primitive results unchanged, no annotations on public members. State [BREAKING]: struct arrays report the
   managed size (a struct holding one `bool`: 1, was 4); enum and struct arrays now work under Native AOT;
   reference-type arrays throw `NotSupportedException`.
3. **NpzDictionary:** `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]` on `NpzDictionary<T>` and `NpzDictionary`,
   remove both suppressions, keep interfaces, lazy loading and signatures. Class remarks state that the whole type is
   reflection-scoped and holds only npz loading logic.
4. **Acceptance:** Release rebuild (Debug runs no analyzers) of Core and Mathematics with 0 IL diagnostics and no
   suppression; tests for Core, Mathematics and AspNetCore; a Native AOT smoke run from a new folder covering a string
   enum round trip through an opted-in context and `GetNumberOfBytes` on primitive, enum and struct arrays. Only then
   restore `IsAotCompatible` on Core and Mathematics.

## Rationale
- Adopted: all seats on each site. Rules and Feasibility — `RuntimeHelpers.SizeOf` gives the managed size, which the
  class documents, and keeps struct support. Rules and Feasibility — class-level annotations carry the requirement to
  every constructor caller without a source break.
- Rejected: Design (first round) — restricting element types; dropping the dictionary interfaces. Design's conditional
  rejection of non-opted-in contexts: Feasibility measured that detection misses attribute-based opt-ins.
- Optional, not taken: generic string converters on the framework's own enums (unmeasured, separate JSON change).
- Chair on the constraint question: a class-level `Requires*` attribute is not a silencing mechanism. A suppression
  discards the obligation; this passes it to the caller, as the method-level annotations already used here do.

## Recorded dissent (verbatim)
> **Rules:** "**Escalation:** whether a class-level `Requires*` attribute counts as a "warning-silencing mechanism" is a question of how to read the user's constraint, not something the code can settle. If the chair cannot decide it on the merits, it should go to the user as a single framing question. If the user counts it as silencing, I would switch to Y's design."

> **Design:** "Class scope also covers code added to these classes later. Future reflection inside the class would never be flagged on its own."

## Reopen conditions
- The user counts class-level `Requires*` as silencing → drop the dictionary interfaces and annotate each member.
- The analyzer reports IL diagnostics inside or on the annotated Npz classes → reconvene.
- A typed AOT-safe npz loader builds with 0 IL diagnostics → reconvene (remove the annotations).
- A warning-free way to detect every form of string enum opt-in is shown → reconvene.
