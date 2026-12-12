namespace ISynergy.Framework.Skills.Cqrs.Examples;

/// <summary>Stand-in for the application's persistence, so the examples compile without a database.</summary>
public interface IOrderStore
{
    Task<int> AddAsync(string customerId, decimal amount, CancellationToken cancellationToken);

    Task CancelAsync(int orderId, CancellationToken cancellationToken);

    Task<OrderResponse?> FindAsync(int orderId, CancellationToken cancellationToken);
}
