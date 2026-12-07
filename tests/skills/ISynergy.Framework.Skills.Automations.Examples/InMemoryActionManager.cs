using ISynergy.Framework.Automations.Abstractions;

namespace ISynergy.Framework.Skills.Automations.Examples;

/// <summary>Stand-in for the application's action queue store, so the examples compile without a database.</summary>
public sealed class InMemoryActionManager : IActionManager
{
    private readonly List<IAction> _items = [];

    public Task<IAction> GetItemAsync(Guid actionId) =>
        Task.FromResult(_items.First(item => item.ActionId == actionId));

    public Task<bool> AddAsync(IAction automationQueue)
    {
        _items.Add(automationQueue);
        return Task.FromResult(true);
    }

    public Task<bool> RemoveAsync(Guid actionId) =>
        Task.FromResult(_items.RemoveAll(item => item.ActionId == actionId) > 0);

    public Task<bool> UpdateAsync(IAction automationQueue) => Task.FromResult(true);

    public Task<IAction> GetFirstUpcomingTaskAsync() => Task.FromResult(_items.First());

    public Task<List<IAction>> GetItemsAsync(bool onlyActive = true) =>
        Task.FromResult(_items.Where(item => !onlyActive || !item.Executed).ToList());

    public Task SetActionExcecutedAsync(Guid actionId) => Task.CompletedTask;

    public Task<DateTimeOffset?> GetTimePreviousCompletedTaskAsync(Guid automationId) =>
        Task.FromResult<DateTimeOffset?>(null);
}
