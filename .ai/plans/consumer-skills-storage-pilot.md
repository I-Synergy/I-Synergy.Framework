# Consumer skills: storage pilot

Approved by the user on 2026-12-07 ("yes, go ahead with the storage pilot").

## Goal
Skills for projects that consume the I-Synergy packages, kept in step with the code. Pilot one family
(`Storage`, `Storage.Azure`, `Storage.S3`) so the format can be judged before the rest is written.

## Layout
- `skills/storage/SKILL.md` - consumer skill: packages, registration, patterns, pitfalls, version it describes.
- `skills/coverage.json` - maps each library under `src/` to a skill, or lists it as pending.
- `tests/skills/ISynergy.Framework.Skills.Storage.Examples/` - compiled project (ProjectReference to `src`,
  not packable). Every C# block in the skill is copied verbatim from a named region here.
- Check script: fails when a C# block differs from its region, a library is missing from `coverage.json`,
  or `coverage.json` names a library or skill that does not exist.
- CI: build the example project and run the check script.
- `AGENTS.md`: a change that affects package users updates the matching skill in the same commit.
- No Claude plugin: dropped by the user on 2026-12-07.

## Reused
Existing storage types only (`IStorageService`, `UploadFileRequest`, the Azure and S3 registrations and options).
No new library types.

## Out of scope
Skills for other families, moving the `ui-*` skills, commit and push (user reviews first).
