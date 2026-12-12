using Sample.Api.Aot.Models;
using System.Collections.Concurrent;

namespace Sample.Api.Aot.Data;

/// <summary>
/// A thread-safe in-memory store for <see cref="ItemModel"/> values. Data is lost when the process stops.
/// </summary>
internal sealed class ItemStore
{
    private readonly ConcurrentDictionary<Guid, ItemModel> _items = new();

    /// <summary>
    /// Creates an item with a new identifier and stores it.
    /// </summary>
    /// <param name="name">The name of the item.</param>
    /// <param name="quantity">The number of pieces.</param>
    /// <returns>The stored item.</returns>
    public ItemModel Add(string name, int quantity)
    {
        var item = new ItemModel(Guid.NewGuid(), name, quantity);

        _items[item.Id] = item;

        return item;
    }

    /// <summary>
    /// Finds an item by its identifier.
    /// </summary>
    /// <param name="id">The identifier of the item.</param>
    /// <returns>The item, or <c>null</c> when no item has this identifier.</returns>
    public ItemModel? Find(Guid id) =>
        _items.TryGetValue(id, out var item) ? item : null;
}
