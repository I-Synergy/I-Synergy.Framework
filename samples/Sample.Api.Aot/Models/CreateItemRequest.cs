using System.ComponentModel.DataAnnotations;

namespace Sample.Api.Aot.Models;

/// <summary>
/// The request body for creating an item.
/// </summary>
/// <remarks>
/// The attributes are on properties, not on constructor parameters, so the validation reads them from the properties.
/// </remarks>
public sealed class CreateItemRequest
{
    /// <summary>
    /// Gets the name of the item. Required, at most 100 characters.
    /// </summary>
    [Required]
    [StringLength(100)]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets the number of pieces. Must be between 1 and 1000.
    /// </summary>
    [Range(1, 1000)]
    public int Quantity { get; init; }
}
