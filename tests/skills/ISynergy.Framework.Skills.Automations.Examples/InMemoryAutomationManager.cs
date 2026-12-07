using ISynergy.Framework.Automations;
using ISynergy.Framework.Automations.Abstractions;

namespace ISynergy.Framework.Skills.Automations.Examples;

/// <summary>Stand-in for the application's automation store, so the examples compile without a database.</summary>
public sealed class InMemoryAutomationManager : IAutomationManager
{
    private readonly List<Automation> _items = [];

    public Task<Automation> GetItemAsync(Guid automationId) =>
        Task.FromResult(_items.First(item => item.AutomationId == automationId));

    public Task<bool> AddAsync(Automation automation)
    {
        _items.Add(automation);
        return Task.FromResult(true);
    }

    public Task<bool> RemoveAsync(Guid automationId) =>
        Task.FromResult(_items.RemoveAll(item => item.AutomationId == automationId) > 0);

    public Task<bool> UpdateAsync(Automation automation) => Task.FromResult(true);

    public Task<List<Automation>> GetItemsAsync() => Task.FromResult(_items.ToList());
}
