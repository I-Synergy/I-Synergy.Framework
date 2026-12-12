namespace Sample.Api.Aot.Models;

/// <summary>
/// An item stored in memory by the sample.
/// </summary>
/// <param name="Id">The identifier of the item.</param>
/// <param name="Name">The name of the item.</param>
/// <param name="Quantity">The number of pieces of the item.</param>
public sealed record ItemModel(Guid Id, string Name, int Quantity);
