using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Sample.Api.Aot.Data;
using Sample.Api.Aot.Models;

namespace Sample.Api.Aot.Endpoints;

/// <summary>
/// Minimal API endpoints that create and read items held in memory.
/// </summary>
public static class ItemEndpoints
{
    private const string GetItemByIdRouteName = "GetItemById";

    /// <summary>
    /// Maps the endpoints <c>POST /items</c> and <c>GET /items/{id}</c>.
    /// </summary>
    /// <param name="app">The route builder.</param>
    public static void MapItemEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/items")
            .WithTags("Items")
            .RequireRateLimiting("api");

        group.MapPost("", CreateItem)
            .WithName("CreateItem")
            .WithSummary("Create an item and return its absolute location")
            .Accepts<CreateItemRequest>("application/json")
            .Produces<ItemModel>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status429TooManyRequests);

        group.MapGet("{id:guid}", GetItemById)
            .WithName(GetItemByIdRouteName)
            .WithSummary("Get an item by its identifier")
            .Produces<ItemModel>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status429TooManyRequests);
    }

    private static Created<ItemModel> CreateItem(
        [FromBody] CreateItemRequest request,
        [FromServices] ItemStore store,
        [FromServices] LinkGenerator linkGenerator,
        HttpContext httpContext)
    {
        var item = store.Add(request.Name, request.Quantity);

        var routeValues = new RouteValueDictionary { ["id"] = item.Id };
        var location = linkGenerator.GetUriByName(httpContext, GetItemByIdRouteName, routeValues)
            ?? throw new InvalidOperationException("The location of the created item could not be built.");

        return TypedResults.Created(location, item);
    }

    private static Results<Ok<ItemModel>, NotFound> GetItemById(
        Guid id,
        [FromServices] ItemStore store)
    {
        var item = store.Find(id);

        if (item is null)
            return TypedResults.NotFound();

        return TypedResults.Ok(item);
    }
}
