using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Enumerations;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.AspNetCore.Notifications.Models;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.AspNetCore.Notifications.Push;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

/// <summary>A real server on a free port of this computer, with the tables in a temporary file.</summary>
internal sealed class NotificationServer : IAsyncDisposable
{
    public static readonly NotificationAdministrator Administrator = new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "admin");

    private readonly string _database = Path.Combine(Path.GetTempPath(), $"notifications-{Guid.NewGuid():N}.db");
    private readonly WebApplication _application;

    private NotificationServer(Action<NotificationServerOptions>? configure, Action<NotificationPushOptions>? configurePush)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<TestDbContext>(options => options.UseSqlite($"Data Source={_database};Pooling=False"));
        builder.Services.AddSingleton<AuditTrail>();
        builder.Services.AddAuthentication(TestAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, null);
        builder.Services.AddAuthorizationBuilder().AddPolicy("Administrator", policy => policy.RequireAuthenticatedUser());
        var notifications = builder.AddNotificationServer<TestDbContext>(options =>
        {
            options.AdministratorPolicy = "Administrator";
            options.AuthenticationScheme = TestAuthenticationHandler.SchemeName;
            options.AllowedLinkHosts = ["example.com"];
            options.UseAudiences<TestAudiences>();
            options.UseAuditor<TestAuditor>();
            configure?.Invoke(options);
        });

        if (configurePush is not null)
        {
            notifications.AddPush(configurePush);
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
            builder.Services.AddHttpClient(PushSender.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => PushServices);
        }

        _application = builder.Build();
        _application.UseRouting();
        _application.UseAuthentication();
        _application.UseAuthorization();
        _application.UseRateLimiter();
        _application.MapNotifications();
    }

    public FakePushServices PushServices { get; } = new();

    public IServiceProvider Services => _application.Services;

    public string Address => _application.Urls.Single();

    public INotificationManager Manager => Services.GetRequiredService<INotificationManager>();

    public AuditTrail Audit => Services.GetRequiredService<AuditTrail>();

    public static async Task<NotificationServer> StartAsync(
        Action<NotificationServerOptions>? configure = null,
        Action<NotificationPushOptions>? configurePush = null)
    {
        var server = new NotificationServer(configure, configurePush);

        await server.UseDatabaseAsync(context => context.Database.EnsureCreatedAsync());
        await server._application.StartAsync();
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        // Disposing alone does not wait for the background work, which can still have the database open.
        await _application.StopAsync();
        await _application.DisposeAsync();
        File.Delete(_database);
    }

    public HttpClient CreateClient(Guid? userId = null, string? token = null)
    {
        var client = new HttpClient { BaseAddress = new Uri(Address) };

        if ((token ?? userId?.ToString()) is { } value)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", value);

        return client;
    }

    public async Task<Guid> AddUserAsync(string email)
    {
        var user = new TestUser { Id = Guid.NewGuid(), Email = email };

        await UseDatabaseAsync(async context =>
        {
            context.Users.Add(user);
            await context.SaveChangesAsync();
        });

        return user.Id;
    }

    public async Task UseDatabaseAsync(Func<TestDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<TestDbContext>());
    }

    public static NotificationDraft CreateDraft(NotificationAudiences audience, string? application = null, Guid? userId = null)
    {
        var draft = new NotificationDraft { Audience = audience, Application = application, UserId = userId };
        draft.Texts["en"] = new NotificationDraftText { Title = "Title", Body = "Body" };
        return draft;
    }

    public async Task<Guid> SendAsync(NotificationDraft draft)
    {
        var result = await Manager.SendAsync(draft, Administrator);
        Assert.AreSequenceEqual(Array.Empty<NotificationErrors>(), result.Errors.ToArray());
        return result.NotificationId!.Value;
    }
}
