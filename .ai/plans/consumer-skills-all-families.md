# Consumer skills: all remaining families

Requested by the user on 2026-12-07 ("create the other skills first"). Do not push.
Format and check: the storage pilot (`.ai/completed/consumer-skills-storage-pilot.md`).

Naming: every consumer skill folder is `skills/isynergy-framework-<family>/`, its frontmatter `name` equals the folder, and the description starts with `I-Synergy Framework:`. Example projects keep the `ISynergy.Framework.Skills.<Pascal>.Examples` names. The check script fails on unprefixed folders and on names that collide with `.ai/skills/`.

## Skill to library mapping (`ISynergy.Framework.` prefix omitted)
| Skill | Libraries |
|---|---|
| core | Core, IO, Globalization |
| calculations | Financial, Geography, Mathematics, Physics |
| cqrs | CQRS |
| entity-framework | EntityFramework |
| automations | Automations |
| mvvm | Mvvm |
| ui | UI, UI.Maui, UI.WinUI, UI.WPF |
| ui-blazor | UI.Blazor |
| aspnetcore | AspNetCore, .Authentication, .Globalization, .Monitoring, .MultiTenancy |
| observability | Monitoring, Monitoring.Client, OpenTelemetry, .ApplicationInsights, .Sentry |
| event-sourcing | EventSourcing, .EntityFramework, .Storage, .Storage.Azure, .Storage.S3 |
| message-bus | MessageBus, .Azure, .RabbitMQ |
| key-vault | KeyVault, .Azure, .OpenBao |
| mail | Mail, .Microsoft365, .SendGrid |
| documents | Documents, .Syncfusion, Printer.Label, Printer.Label.Dymo |

## Steps
1. Writers (parallel, no builds): SKILL.md plus examples project per skill, and a defect search per library.
2. Integrator (one build at a time): coverage.json, solution, CI, check script, compile all examples.
3. Report defects to the user. No `src/` changes without their agreement.

## Out of scope
Fixing defects, moving the `.ai/skills/ui-*` skills, push.
