#region aspnetcore.usings
using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.AspNetCore.Authentication.Options;
using ISynergy.Framework.AspNetCore.Authentication.Validators;
using ISynergy.Framework.AspNetCore.Extensions;
using ISynergy.Framework.AspNetCore.Globalization.Extensions;
using ISynergy.Framework.AspNetCore.Handlers;
using ISynergy.Framework.AspNetCore.MultiTenancy;
using ISynergy.Framework.AspNetCore.MultiTenancy.Extensions;
using ISynergy.Framework.Core.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
#endregion

namespace ISynergy.Framework.Skills.Aspnetcore.Examples;

#region aspnetcore.json-context
[JsonSerializable(typeof(ItemResponse))]
internal sealed partial class ExampleJsonContext : JsonSerializerContext
{
}

public sealed record ItemResponse(Guid Id, string Name);
#endregion

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-aspnetcore/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class AspnetcoreExamples
{
    public static WebApplication ConfigureDefaults(WebApplicationBuilder builder)
    {
#region aspnetcore.defaults
        builder.Services.ConfigureDefaultJsonSerialization(ExampleJsonContext.Default);
        builder.Services.AddDefaultHealthPolicies();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
#endregion

        WebApplication app = builder.Build();

#region aspnetcore.pipeline
        app.UseExceptionHandler();
        app.UseRequestTimeouts();
        app.MapDefaultHealthEndpoints();
#endregion

        return app;
    }

    public static void ConfigureTenancy(WebApplicationBuilder builder)
    {
#region aspnetcore.tenancy.registration
        builder.AddMultiTenancyIntegration(options =>
        {
            options.TenantIdClaimType = "tenant";
            options.UsernameClaimType = "username";
            options.RequireTenant = true;
        });
#endregion
    }

    public static void UseTenancy(IApplicationBuilder app)
    {
#region aspnetcore.tenancy.pipeline
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMultiTenancyMiddleware();
#endregion
    }

    public static Guid CurrentTenant(ITenantService tenants)
    {
#region aspnetcore.tenancy.read
        Guid tenantId = tenants.TenantId;
        if (tenantId == Guid.Empty)
            throw new InvalidOperationException("No tenant is resolved for this request.");

        return tenantId;
#endregion
    }

    public static async Task RunForTenantAsync(Guid tenantId, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
    {
#region aspnetcore.tenancy.impersonate
        using IDisposable scope = TenantContext.Use(tenantId, "background-worker");
        await work(cancellationToken);
#endregion
    }

    public static void ConfigureGlobalization(WebApplicationBuilder builder)
    {
#region aspnetcore.globalization.registration
        builder.AddGlobalization();
#endregion
    }

    public static void UseGlobalization(IApplicationBuilder app)
    {
#region aspnetcore.globalization.pipeline
        app.UseGlobalization();
#endregion
    }

    public static void ConfigurePasswords(IServiceCollection services)
    {
#region aspnetcore.authentication.password
        services.Configure<IdentityOptions>(options => options.Password.RequiredLength = 12);
        services.Configure<IdentityPasswordOptions>(options =>
            options.RequiredRegexMatch = new Regex("[^a-zA-Z0-9]", RegexOptions.None, TimeSpan.FromMilliseconds(100)));
        services.AddScoped<IPasswordValidator<IdentityUser>, IdentityPasswordValidator<IdentityUser>>();
#endregion
    }

    [RequiresUnreferencedCode("OptionsBuilder.Bind reads the section by reflection.")]
    [RequiresDynamicCode("OptionsBuilder.Bind reads the section by reflection.")]
    public static void ConfigureJwt(IServiceCollection services, IConfiguration configuration)
    {
#region aspnetcore.authentication.jwt
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection("Jwt"))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
#endregion
    }
}
