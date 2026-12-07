# Consumer skills: storage pilot
**Status:** DONE (not committed, awaiting user review)
Started: 2026-12-07

## Steps
- [x] Storage skill and compiled examples
- [x] Coverage map and check script
- [x] CI step and AGENTS.md rule
- [x] Plugin manifest and marketplace file
- [x] Verify

## Notes
- Plugin manifest and marketplace file were built, then removed: the user will not provide a Claude plugin (2026-12-07).
- Check proof: snippet altered, library removed from coverage.json, fake library added; each fails with exit 1; files restored and byte-identical.
- Found in source, not changed: see the storage defects list in the report (Azure Path.Combine separators, S3 unescaped Uri, IAM-role remark contradicts code).
