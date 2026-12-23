# {ApplicationName}.App.Web.Tests

Integration tests for the Blazor web head. `WebHostFactory` boots the real host and replaces the API service with
`Empty{ApplicationName}ApiService`, so no API is needed. Run with `dotnet test tests/{ApplicationName}.App.Web.Tests`.

Every class is tagged `[TestCategory("Security")]`:

| Class | Proves |
|---|---|
| `StartupGuardTests` | Outside Development the head refuses to start without named hosts, or without a policy that a registered scheme can serve |
| `RateLimitTests` | One address is limited below the limit of the API, and cannot escape by claiming another address |
| `ResponseHeaderTests` | Pages carry the content security policy and the other headers, and no answer names the server |
| `CircuitOriginTests` | A page of another site cannot open a circuit |
| `ApiClientTests` | The API client does not follow a redirect |
| `HostNameTests` | A foreign Host header is refused, and a probe by IP address is answered |
