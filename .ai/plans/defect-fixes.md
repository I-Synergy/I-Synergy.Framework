# Defect fixes found while writing the consumer skills

Approved by the user on 2026-12-07 ("go", then "after that fix all defects"). No push.

## Batches (one at a time, commit after each)
1. Access control: tenant resolution middleware; local-request filter.
2. Event sourcing and message bus.
3. Rest of aspnetcore and observability.
4. Automations, entity-framework, cqrs.
5. Mail, key-vault, documents, label printing.
6. Mvvm, ui, ui-blazor.
7. Core, calculations.

Findings per area: `.ai/tmp/defects/` (gitignored; the repository is public).

## Rules
- Reproduce each defect with a failing test before fixing it. A finding that does not reproduce is not fixed.
  Where a platform or live service makes a test impossible, say so and fix only what the code proves.
- Update the matching skill, its examples and CHANGELOG.md (BREAKING where a working app can break).
- Do not change existing broker queue declarations or database schema in a way that breaks deployed systems.
- Something that is a design choice, a new feature, or needs the user's decision is listed, not implemented.
- No suppressions. Skills no longer describe a defect once it is fixed.
