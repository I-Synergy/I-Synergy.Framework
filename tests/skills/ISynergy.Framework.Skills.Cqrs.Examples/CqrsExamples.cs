using System.Diagnostics.CodeAnalysis;

#region cqrs.usings
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.CQRS.Abstractions.Commands;
using ISynergy.Framework.CQRS.Abstractions.Dispatchers;
using ISynergy.Framework.CQRS.Commands;
using ISynergy.Framework.CQRS.Extensions;
using ISynergy.Framework.CQRS.Queries;
using Microsoft.Extensions.DependencyInjection;
#endregion

namespace ISynergy.Framework.Skills.Cqrs.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-cqrs/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
public static class CqrsExamples
{
    [RequiresUnreferencedCode("AddHandlers scans assemblies for handler types.")]
    public static void RegisterCqrs(IServiceCollection services)
    {
#region cqrs.registration
        services.AddCQRS();
        services.AddHandlers(typeof(CreateOrderCommandHandler).Assembly);
#endregion
    }

    [RequiresUnreferencedCode("AddCommandNotifications and AddCQRSLogging reflect over handler registrations.")]
    [RequiresDynamicCode("AddCQRSLogging constructs decorator types at run time.")]
    public static void RegisterDecorators(IServiceCollection services)
    {
#region cqrs.decorators
        services.AddScoped<IMessengerService, MessengerService>();
        services.AddCommandNotifications();
        services.AddCQRSLogging();
#endregion
    }

    public static void RegisterManually(IServiceCollection services)
    {
#region cqrs.manual-registration
        services.AddScoped<ICommandHandler<CreateOrderCommand, int>, CreateOrderCommandHandler>();
        services.AddScoped<ICommandHandler<CancelOrderCommand>, CancelOrderCommandHandler>();
        services.AddScoped<IQueryHandler<GetOrderByIdQuery, OrderResponse?>, GetOrderByIdQueryHandler>();
#endregion
    }

    public static async Task DispatchAsync(ICommandDispatcher commands, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
#region cqrs.dispatch-command
        int orderId = await commands.DispatchAsync<CreateOrderCommand, int>(new CreateOrderCommand("C-100", 49.90m), cancellationToken);
        await commands.DispatchAsync(new CancelOrderCommand(orderId), cancellationToken);
#endregion

#region cqrs.dispatch-query
        OrderResponse? order = await queries.DispatchAsync<GetOrderByIdQuery, OrderResponse?>(new GetOrderByIdQuery(orderId), cancellationToken);
#endregion
    }
}
