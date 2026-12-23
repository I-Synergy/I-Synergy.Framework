#region event-sourcing.usings
using System.Diagnostics.CodeAnalysis;
using Amazon.Runtime;
using Amazon.S3;
using Azure.Core;
using Azure.Storage.Blobs;
using ISynergy.Framework.EventSourcing.Abstractions.Aggregates;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.EntityFramework.Extensions;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Azure.Extensions;
using ISynergy.Framework.EventSourcing.Storage.Extensions;
using ISynergy.Framework.EventSourcing.Storage.S3.Extensions;
using ISynergy.Framework.EventSourcing.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
#endregion

namespace ISynergy.Framework.Skills.EventSourcing.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-event-sourcing/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class EventSourcingExamples
{
    [RequiresUnreferencedCode("AddEventSourcingEntityFramework scans the event assembly by reflection. Use the overload that takes an explicit type map when trimming.")]
    [RequiresDynamicCode("EF Core needs dynamic code, so the event store is not Native AOT compatible.")]
    public static void RegisterEventStore(IServiceCollection services)
    {
#region event-sourcing.registration
        services.AddEventSourcingEntityFramework(
            options => options.UseInMemoryDatabase("events"),
            OrderJsonContext.Default,
            typeof(OrderPlaced).Assembly);
        services.AddAggregateRepository<Order, Guid>();
#endregion
    }

    public static void RegisterAzureArchive(IServiceCollection services, Uri serviceUri, TokenCredential credential)
    {
#region event-sourcing.archive-azure
        services.AddSingleton(new BlobServiceClient(serviceUri, credential));
        services.AddAzureEventArchiveStorage();
#endregion
    }

    public static void RegisterS3Archive(IServiceCollection services, string serviceUrl, string accessKey, string secretKey)
    {
#region event-sourcing.archive-s3
        services.AddSingleton(new AmazonS3Client(
            new BasicAWSCredentials(accessKey, secretKey),
            new AmazonS3Config { ServiceURL = serviceUrl, ForcePathStyle = true }));
        services.AddS3EventArchiveStorage("archive");
#endregion
    }

    public static void RegisterArchiving(IServiceCollection services, IConfiguration configuration)
    {
#region event-sourcing.archive-registration
        var factories = new Dictionary<string, Func<AggregateRoot<Guid>>>();
        DictionaryAggregateFactory.Register<Order>(factories);
        services.AddEventArchiving(configuration, factories);
#endregion
    }

    public static async Task<EventArchiveResult> ArchiveOldEventsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
#region event-sourcing.archive-job
        await using var scope = services.CreateAsyncScope();
        var archiver = scope.ServiceProvider.GetRequiredService<IEventArchiver>();

        return await archiver.ArchiveOldEventsAsync(cancellationToken);
#endregion
    }

    public static async Task<IReadOnlyList<EventRecord>> LoadFullHistoryAsync(IEventArchiveReader reader, Guid tenantId, Guid orderId, CancellationToken cancellationToken)
    {
#region event-sourcing.full-history
        return await reader.GetFullHistoryAsync(tenantId, nameof(Order), orderId, cancellationToken);
#endregion
    }

    public static async Task<List<EventRecord>> LoadHotEventsAsync(IEventStore store, Guid orderId, CancellationToken cancellationToken)
    {
#region event-sourcing.hot-events
        return await store.GetEventsForAggregateAsync(nameof(Order), orderId, cancellationToken: cancellationToken);
#endregion
    }

    public static void ConfigureTenantGuard(IServiceCollection services)
    {
#region event-sourcing.tenant-guard
        services.ConfigureEventSourcingTenantGuard(o => o.Mode = TenantGuardModes.Ambient);
#endregion
    }

    public static async Task<IReadOnlyList<EventRecord>> ReadHistoryInSystemScopeAsync(IEventArchiveReader reader, ILogger logger, Guid tenantId, Guid orderId, CancellationToken cancellationToken)
    {
#region event-sourcing.system-scope
        using (EventSourcingSystemScope.Begin("order history projection", logger))
        {
            return await reader.GetFullHistoryAsync(tenantId, nameof(Order), orderId, cancellationToken);
        }
#endregion
    }

    public static async Task CreateOrderAsync(IAggregateRepository<Order, Guid> repository, Guid orderId, decimal amount, CancellationToken cancellationToken)
    {
#region event-sourcing.repository
        var order = await repository.LoadAsync(orderId, cancellationToken) ?? new Order();
        order.Place(orderId, amount);
        await repository.SaveAsync(order, cancellationToken);
#endregion
    }
}
