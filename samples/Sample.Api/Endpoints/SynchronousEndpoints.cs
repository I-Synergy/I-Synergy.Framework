using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Sample.Api.Data;
using Sample.Api.Entities;

namespace Sample.Api.Endpoints;

/// <summary>
/// Minimal API endpoints for <see cref="TestEntity"/> that use synchronous EF Core calls throughout.
/// </summary>
public static class SynchronousEndpoints
{
    private const string GetByIdRouteName = "GetSynchronousById";

    /// <summary>
    /// Maps the endpoints under <c>/Synchronous</c>.
    /// </summary>
    /// <param name="app">The route builder.</param>
    public static void MapSynchronousEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/Synchronous")
            .WithTags("Synchronous");

        group.MapGet("", GetList)
            .WithSummary("Get the 100 most recent entities")
            .Produces<List<TestEntity>>(StatusCodes.Status200OK);

        group.MapGet("{id}", GetById)
            .WithName(GetByIdRouteName)
            .WithSummary("Get an entity by ID")
            .Produces<TestEntity>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status400BadRequest);

        group.MapPost("", Create)
            .WithSummary("Create an entity")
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
            .ToList();

        return TypedResults.Ok(entities);
    }

    private static Results<Ok<TestEntity>, NoContent> GetById(
        TestDbContext context,
        [FromRoute] int id)
    {
        var entity = context.TestEntities.Find(id);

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
        context.SaveChanges();

        // Absolute Location header, as CreatedAtAction produced under MVC.
        var location = links.GetUriByName(httpContext, GetByIdRouteName, new RouteValueDictionary { ["id"] = entity.Id });

        return TypedResults.Created(location, entity);
    }
}
