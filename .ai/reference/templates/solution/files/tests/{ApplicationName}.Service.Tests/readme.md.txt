# {ApplicationName}.Service.Tests

Integration tests for `{ApplicationName}.Service.Api`. `CustomWebApplicationFactory` boots the real host in
process and replaces the database with the EF Core in-memory provider, so no server is needed. Each test
creates its own factory and therefore its own store. Run with
`dotnet test tests/{ApplicationName}.Service.Tests`.

## Security category

Every test class in `Security/` is tagged `[TestCategory("Security")]`:

| Class | Proves |
|---|---|
| `ScannerProbeTests` | Bot and scanner paths are never served, and the OpenAPI document is not served in Production |
| `RateLimitVariantTests` | A caller over the limit stays refused when the path is written differently or a forwarded address is claimed |
| `ForwardedHeaderTests` | A caller chooses its own address only through a trusted proxy, also when the platform enables forwarded headers |
| `HostNameTests` | A foreign Host header is refused, and a probe by IP address is answered |
| `ResponseHeaderTests` | The security headers are on every answer, an error included, and no answer names the server |
| `MalformedInputTests` | Malformed and oversized bodies, NUL characters and bad parameters give a 4xx answer without type names or exception details |
| `UndefinedEnumTests` | A missing status, or one outside the defined members, is refused and not stored |
| `SafeEnumConverterTests` | The enum converter never truncates or combines a value into a defined member |
| `AnonymousAccessTests` | Every mapped endpoint refuses an anonymous caller under a default policy, except a short public list |
| `MassAssignmentTests` | Server-owned fields in a body are not stored, and a response has no unlisted field |
| `CrossOriginTests` | A foreign origin gets no CORS grant |

`StartupGuardTests` belongs to the category for its host-name and authentication-scheme cases.

`SecurityTestHost` starts the API for them. The path, header and rate-limit tests use a real Kestrel listener on the loopback address, because the in-process server never sees a path that the client normalised and sends no `Server` header.

`ScannerProbeTests` requests every path in `Security/ScannerPaths.txt` (bot and scanner probes: secret files, framework leftovers, admin consoles, backups, traversal strings) in Development and in Production, and fails if any of them is answered with a success, a server error, or a response that discloses a server version, a framework header or a stack trace. The path list is copied to the test output by the project file. The test also fails when the list holds fewer than 150 paths, so an emptied list cannot pass.

Run the category on its own:

```
dotnet test tests/{ApplicationName}.Service.Tests --filter "TestCategory=Security" --minimum-expected-tests 1
```

The last option makes a run without Security tests fail. A run that reports zero Security tests has not checked this, and the check counts as not run. The canonical path list is maintained in the template repository's red-team library; the copy in this project is generated from it, so edit the canonical list rather than this copy.
