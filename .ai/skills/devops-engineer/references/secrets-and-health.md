# Pipeline Secrets & Health Checks
Secret handling in pipelines and health-check endpoints for liveness and readiness probes. Load this when wiring secrets into CI/CD or adding a health endpoint.

## Secrets Management in Pipelines

### Azure Pipelines Variable Groups
```yaml
# Reference variable group
variables:
  - group: '{ApplicationName}-Secrets'

# Use secrets
steps:
  - task: AzureCLI@2
    inputs:
      scriptType: 'bash'
      scriptLocation: 'inlineScript'
      inlineScript: |
        # DB_CONNECTION is in the environment: use it, never echo it
        echo "Deploying"
    env:
      DB_CONNECTION: $(DbConnectionString)
```

### GitHub Actions Secrets
```yaml
steps:
  - name: Deploy
    env:
      DB_CONNECTION: ${{ secrets.DB_CONNECTION_STRING }}
      API_KEY: ${{ secrets.EXTERNAL_API_KEY }}
    run: |
      echo "Deploying with secrets"
```

## Health Checks

```csharp
// Program.cs
builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("DefaultConnection")!, tags: ["ready"])
    .AddRedis(builder.Configuration.GetConnectionString("Redis")!, tags: ["ready"])
    .AddCheck("self", () => HealthCheckResult.Healthy());

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Operators", policy => policy.RequireRole("Operator"));

// Anonymous probes: status only (the default writer omits entry details)
app.MapHealthChecks("/health");

// "ready" must match a tag above: a predicate that matches no check always reports Healthy
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

// Entry names, durations and errors: operators only, not every signed-in user
app.MapHealthChecks("/health/details", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
}).RequireAuthorization("Operators");

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});
```

