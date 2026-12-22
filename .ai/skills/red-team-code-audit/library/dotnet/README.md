# .NET attack test templates

MSTest templates for ASP.NET Core applications. Each one runs an attack against the application in process and fails
when the attack works. The RT IDs refer to [the catalog](../catalog.md).

## Use

1. Copy `Helpers/` and the templates you need to the `Audit` folder of the test project. Remove the `.txt` suffix.
2. Replace `{ApplicationName}`. The namespace is `{ApplicationName}.Service.Tests.Audit`, so the files do not collide with
   the scaffolded tests in `Security`.
3. The tests use `CustomWebApplicationFactory` of the scaffold. In another project, add a class with that name that
   derives from `WebApplicationFactory<Program>`. The project needs .NET 11 (older versions are not tested), `MSTest.TestAdapter`,
   `MSTest.TestFramework` and `Microsoft.AspNetCore.Mvc.Testing`.
4. Set `ProductionSettings` in `AuditHost`, with test values only. When the application limits its host names, allow the
   host of `BaseAddress` there (`AllowedHosts`). Set `TestServices` when the audit needs a replacement:

   | Need | Value |
   |------|-------|
   | An external identity provider signs users in | `TestSignIn.Use`, and `TestSignIn.AsAsync(client, "alice", ("role", "reader"))` to sign in |
   | The factory uses the in-memory provider, and a test needs SQL (RT-016, RT-047) | Copy `Optional/SqliteStore.cs.txt`, add the package `Microsoft.EntityFrameworkCore.Sqlite` to the test project, and use `SqliteStore.Use<DataContext>` |
   | A page reads its data from another API | A fake of the client of that API |

   Use a lambda to combine them: `services => { TestSignIn.Use(services); SqliteStore.Use<DataContext>(services); }`.
5. Fill in the section between `FILL IN: start` and `FILL IN: end`. Change nothing else.
6. Run the tests, and remove the copied files after the audit unless the owner wants to keep them.

### A web front end

A front end (Blazor, Razor Pages, MVC) is a second application with its own `Program`. Give it its own test project that
references only the front end, with its own `CustomWebApplicationFactory`, and copy the templates there too. One test
project cannot reference both hosts, because `Program` is then ambiguous. Replace the client of the API with a fake in
`TestServices`, so the front end needs no running API. Run at least RT-018, RT-019, RT-028, RT-043 and RT-046 against it.

## Read the result

| Result | Meaning |
|--------|---------|
| Failed, with a list of violations | A finding. The list is the proof. |
| Failed, "proves nothing" | The control request does not work. Correct the filled-in values. |
| Failed, with another exception | Correct the setup first. Without an exception handler, the test server passes an unhandled exception of the application on to the test. A running server answers 500 in that case. |
| Inconclusive (skipped) | Report `Not run` with the reason. The test runner still ends with "Passed!", so read the number of skipped tests. |
| Passed | The attacks in this test do not work on the requests you filled in. It says nothing about other requests. |

A 429 answer makes a test Inconclusive, except in `BruteForceTests`, because the attack did not reach the code. Raise the
rate limits in `ProductionSettings` for the audit.

Every payload is harmless: SSRF, XXE and partner calls go to a listener on the loopback address, SQL payloads only read,
and canary files are removed again. Run the tests against a test host and a test database, never against a live one.

## Templates

| File | RT IDs | Fill in | N/A when |
|------|--------|---------|----------|
| `TenantMembershipTests` | RT-003 | Member sign-in, removal, tenant requests | There are no tenants or groups |
| `CredentialRevocationTests` | RT-004 | Issued credentials, revoking actions | An external identity provider owns every credential |
| `OpenRedirectTests` | RT-005 | Requests with a redirect parameter, a valid target | No redirect uses input |
| `AccountEnumerationTests` | RT-006 | Sign-in, registration and reset requests, a known and an unknown account | An external identity provider owns these flows |
| `SecretsInLogsTests` | RT-007 (logs) | Flows that handle secrets. Run it with the shipped levels, then with `LogLevel.Debug`; the finding names the level | The application handles no secrets |
| `DefaultCredentialTests` | RT-009 | Settings whose published value holds a credential | No published value holds a credential |
| `ParallelRedemptionTests` | RT-011 | Creating a code, the redeem request | There are no one-time codes, vouchers or balances |
| `ObjectAuthorizationTests` | RT-013 | Two callers, an object, requests with its identifier, lists | Every object is public or shared by design |
| `InjectionTests` | RT-016 (SQL, NoSQL) | Requests with text that reaches a query | No input reaches a query |
| `CrossSiteScriptingTests` | RT-018 (server HTML) | Pages that show input | The application sends no HTML |
| `CrossSiteRequestForgeryTests` | RT-019 | Cookie sign-in, state-changing requests with and without a token | Requests are authenticated with a header only |
| `ServerSideRequestForgeryTests` | RT-020 | Requests with a URL | No input holds a URL or host that the server calls |
| `FileUploadTests` | RT-021 | Upload route, an allowed file, maximum size, folder | There are no uploads |
| `PathTraversalTests` | RT-022 | Requests with a file name, a valid name, the folder | No input names a file |
| `UnsafeDeserializationTests` | RT-023 | JSON and XML requests | There is no polymorphic JSON and no XML input |
| `JwtValidationTests` | RT-024 | A protected request, issuer, audience, test key | The API accepts no JWT |
| `BruteForceTests` | RT-026 | Account, sign-in request, second factor | An external identity provider owns sign-in |
| `SecurityHeadersTests` | RT-028 | Pages, API requests, flows that set cookies | Never; leave the pages or cookies empty when there are none |
| `ResourceConsumptionTests` | RT-032 | Lists, text input, a body request, maximum sizes | Never; leave the parts empty that do not exist |
| `RateLimitPartitionTests` | RT-046 | A limited request, the limit, the settings of the deployment | The application has no rate limit (report RT-032) |
| `ConcurrentChangeTests` | RT-047 | Creating an object, the requests that change and delete it | Nothing can be changed or deleted |
| `WebhookTests` | RT-034 (inbound) | A signed delivery, the signature, the number processed | The application receives no webhooks |
| `ConsumedApiTests` | RT-034 (outbound) | Base address setting, a request that calls the partner | The application calls no other API |
| `FailOpenTests` | RT-036 | Two users, a protected request, dependencies to break | No access decision uses another service |
| `RealtimeEndpointTests` | RT-043 | WebSocket and event stream paths, public paths such as `/_blazor`, sign-in | There is no WebSocket, SignalR or event stream |

## Parts that stay manual

| RT ID | Check by hand |
|-------|---------------|
| RT-005 | Redirects in script, in a meta tag or in `NavigateTo` |
| RT-007 | Secrets in traces, metrics, crash dumps and analytics |
| RT-011 | A pass is not proof. Read the code for an atomic update or a unique index. Needs the real database provider. |
| RT-016 | Blind and time-based injection. Needs the real database provider. |
| RT-018 | Markup created on the client |
| RT-020 | DNS rebinding, and a public URL that redirects to an internal address |
| RT-023 | Serializers other than JSON and XML |
| RT-026 | One password against many accounts |
| RT-028 | Headers that a proxy adds or removes, and errors that a proxy answers itself |
| RT-043 | Joining the group of another tenant, and access after a permission is withdrawn during a connection |
| RT-046 | One limit shared by all visitors of a front end |
| RT-047 | A pass is not proof. Lost updates: read the code for a concurrency token. |
