using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Routing;
using Sample.Api.Data;
using Sample.Api.Entities;

namespace Sample.Api.Endpoints;

/// <summary>
/// Minimal API endpoints for <see cref="TestEntity"/> that use async EF Core calls throughout.
/// </summary>
public static class AsynchronousEndpoints
{
    private const string GetByIdRouteName = "GetAsynchronousById";

    /// <summary>
    /// Maps the endpoints under <c>/Asynchronous</c>.
    /// </summary>
    /// <param name="app">The route builder.</param>
    public static void MapAsynchronousEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/Asynchronous")
            .WithTags("Asynchronous");

        group.MapGet("", GetListAsync)
            .WithSummary("Get the 100 most recent entities")
            .Produces<List<TestEntity>>(StatusCodes.Status200OK);

        group.MapGet("{id}", GetByIdAsync)
            .WithName(GetByIdRouteName)
            .WithSummary("Get an entity by ID")
            .Produces<TestEntity>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status400BadRequest);

        group.MapPost("", CreateAsync)
            .WithSummary("Create an entity")
            .Accepts<TestEntity>("application/json")
            .Produces<TestEntity>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status415UnsupportedMediaType);
    }

    private static async Task<Ok<List<TestEntity>>> GetListAsync(
        [FromServices] TestDbContext context,
        CancellationToken cancellationToken = default)
    {
        var entities = await context.TestEntities
            .OrderByDescending(e => e.CreatedDate)
            .Take(100)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(entities);
    }

    private static async Task<Results<Ok<TestEntity>, NoContent>> GetByIdAsync(
        [FromServices] TestDbContext context,
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await context.TestEntities.FindAsync([id], cancellationToken);

        if (entity is null)
            return TypedResults.NoContent();

        return TypedResults.Ok(entity);
    }

    private static async Task<Created<TestEntity>> CreateAsync(
        [FromServices] TestDbContext context,
        [FromServices] LinkGenerator links,
        HttpContext httpContext,
        [FromBody] TestEntity entity,
        CancellationToken cancellationToken = default)
    {
        context.TestEntities.Add(entity);
        await context.SaveChangesAsync(cancellationToken);

        // Absolute Location header, as CreatedAtAction produced under MVC.
        var location = links.GetUriByName(httpContext, GetByIdRouteName, new RouteValueDictionary { ["id"] = entity.Id });

        return TypedResults.Created(location, entity);
    }
}
