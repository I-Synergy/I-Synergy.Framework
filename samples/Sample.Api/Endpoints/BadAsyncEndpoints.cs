using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Routing;
using Sample.Api.Data;
using Sample.Api.Entities;

namespace Sample.Api.Endpoints;

/// <summary>
/// Minimal API endpoints for <see cref="TestEntity"/> that block on async EF Core calls.
/// </summary>
/// <remarks>
/// This is the anti-pattern case that <c>ApiBenchmarks</c> measures. The blocking calls (<c>.Result</c>,
/// <c>GetAwaiter().GetResult()</c>) are kept on purpose. Do not copy them into production code.
/// </remarks>
public static class BadAsyncEndpoints
{
    private const string GetByIdRouteName = "GetBadAsyncById";

    /// <summary>
    /// Maps the endpoints under <c>/BadAsync</c>.
    /// </summary>
    /// <param name="app">The route builder.</param>
    public static void MapBadAsyncEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/BadAsync")
            .WithTags("BadAsync");

        group.MapGet("", GetList)
            .WithSummary("Get the 100 most recent entities (blocks on async calls)")
            .Produces<List<TestEntity>>(StatusCodes.Status200OK);

        group.MapGet("{id}", GetById)
            .WithName(GetByIdRouteName)
            .WithSummary("Get an entity by ID (blocks on async calls)")
            .Produces<TestEntity>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status400BadRequest);

        group.MapPost("", Create)
            .WithSummary("Create an entity (blocks on async calls)")
            .Accepts<TestEntity>("application/json")
            .Produces<TestEntity>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status415UnsupportedMediaType);
    }

    private static Ok<List<TestEntity>> GetList(TestDbContext context)
    {
        var entities = context.TestEntities
            .OrderByDescending(e => e.CreatedDate)
            .Take(100)
            .ToListAsync()
            .Result;

        return TypedResults.Ok(entities);
    }

    private static Results<Ok<TestEntity>, NoContent> GetById(
        TestDbContext context,
        [FromRoute] int id)
    {
        var entity = context.TestEntities.FindAsync(id).Result;

        if (entity is null)
            return TypedResults.NoContent();

        return TypedResults.Ok(entity);
    }

    private static Created<TestEntity> Create(
        TestDbContext context,
        LinkGenerator links,
        HttpContext httpContext,
        [FromBody] TestEntity entity)
    {
        context.TestEntities.Add(entity);
        context.SaveChangesAsync(httpContext.RequestAborted).GetAwaiter().GetResult();

        // Absolute Location header, as CreatedAtAction produced under MVC.
        var location = links.GetUriByName(httpContext, GetByIdRouteName, new RouteValueDictionary { ["id"] = entity.Id });

        return TypedResults.Created(location, entity);
    }
}
