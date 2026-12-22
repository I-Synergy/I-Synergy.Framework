# Scanner path list

`scanner-paths.txt` is the list of paths that the scanner-probe check (catalogue row RT-001) requests. The scaffold test
`ScannerProbeTests` sends a request for each path and expects 404, 401 or 403, never a success, a server error or a
response that discloses a server version, a framework header or a stack trace. A `Server` header with only the product
name (Kestrel's default) is accepted. The same list is used by the live probe, when it exists.

## Format

- **One path per line**, a plain URL path that starts with `/` and contains no whitespace. The test fails when a line
  breaks either rule. Keep percent-encoding exactly as written. The test sends the path byte for byte to a real
  Kestrel listener on the loopback address and checks that the listener received it unchanged.
- **Comments are whole lines.** A line whose first non-blank character is `#` is a comment, and blank lines are ignored.
  A trailing comment after a path (`/admin # reason`) is not a comment: the path then contains whitespace and the test
  fails. Put every comment on its own line.
- **Headings** are `#` comment lines that group the list by class (secrets, other stacks, admin surfaces, backups,
  traversal, and so on). Add a heading when you add a group; do not reorder paths just to tidy them.
- **Paths that the server itself refuses are not listed.** Kestrel answers a path such as `/x%00` with 400 before the
  application runs, so it would test nothing here.
- **Minimum size.** The test requires at least 150 paths, so an emptied or truncated list fails rather than passing.
- **Public paths are not listed.** `/`, `/health` and the OpenAPI document are served by design and stay out of the list.
  The OpenAPI document is public in Development only: `ScannerProbeTests` requests it separately in Production, where it
  must not be served.

## Where the list lives

| Copy | Path | Rule |
|---|---|---|
| Canonical | `.ai/skills/red-team-code-audit/library/paths/scanner-paths.txt` | The only file that is edited for the template. |
| Scaffold copy | `.ai/reference/templates/solution/files/tests/{ApplicationName}.Service.Tests/Security/ScannerPaths.txt.txt` | Must be byte-identical to the canonical file. The generator writes it into each project as `Security/ScannerPaths.txt`. |

Check that the scaffold copy still matches (one line, from the repository root):

```
cmp .ai/skills/red-team-code-audit/library/paths/scanner-paths.txt ".ai/reference/templates/solution/files/tests/{ApplicationName}.Service.Tests/Security/ScannerPaths.txt.txt" && echo IDENTICAL
```

PowerShell equivalent:

```
if ((Get-FileHash -Algorithm SHA256 '.ai\skills\red-team-code-audit\library\paths\scanner-paths.txt').Hash -eq (Get-FileHash -Algorithm SHA256 '.ai\reference\templates\solution\files\tests\{ApplicationName}.Service.Tests\Security\ScannerPaths.txt.txt').Hash) { 'IDENTICAL' } else { 'DIFFERENT' }
```

If the check prints `DIFFERENT`, copy the canonical file over the scaffold copy and do not edit the scaffold copy by hand.

## Recording a legitimate exception

Some APIs intentionally serve a path that is on the list, for example a public landing page under `/admin`. Record the
exception in the **project's own** `Security/ScannerPaths.txt`, never in the template:

1. Replace the path line with a whole-line comment in this form:

   ```
   # allowed: /admin -- public landing page served by design (Development and Production)
   ```

2. Keep the reason specific and reviewable. The reason is required; a bare `# allowed: /admin` is not an exception record.
3. Keep the comment in the file. The test treats it as a comment, so the path is no longer requested, and a reviewer can
   see the exception and its reason in the diff.

The template copy and the canonical list are never changed for one project's exception. If a path turns out to be
wrong for every project, change the canonical list in a separate change and re-copy the scaffold file.

## Related

- Catalogue row RT-001 in `../catalog.md` (what the check proves and which sources it cites).
- `ScannerProbeTests` in the scaffold `Security/` folder (the test that reads this file).
