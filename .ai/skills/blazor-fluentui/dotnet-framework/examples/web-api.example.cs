/*
 * ============================================================================
 * EXAMPLE 1: Complete RESTful API with ASP.NET Core
 * ============================================================================
 *
 * This example demonstrates a production-ready blog API with:
 * - ASP.NET Core Web API controllers and minimal APIs
 * - Wolverine message handling (commands/queries)
 * - MartenDB document storage
 * - Token validation with OpenIddict, and authorization
 * - Request validation and error handling
 * - API versioning and OpenAPI documentation
 *
 * Technologies:
 * - ASP.NET Core 8.0+
 * - Wolverine for CQRS
 * - MartenDB for persistence
 * - OpenIddict token validation
 * - Data Annotations and IValidatableObject for request validation
 *
 * Lines: ~550
 * Complexity: Intermediate
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;
using Marten;
using OpenIddict.Validation.AspNetCore;
using Wolverine;

// ============================================================================
// PROGRAM.CS - Application Startup
// ============================================================================

var builder = WebApplication.CreateBuilder(args);

// Configure services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

// Validate access tokens with OpenIddict. Tokens are issued by OpenIddict in the identity service (authorization code
// flow with PKCE); this API only validates them, so no signing secret is configured here.
// Required settings throw at startup; there are no fallback values.
// Packages: OpenIddict.Validation.AspNetCore and OpenIddict.Validation.SystemNetHttp.
builder.Services.AddOpenIddict()
    .AddValidation(options =>
    {
        options.SetIssuer(builder.Configuration["Identity:Authority"]
            ?? throw new InvalidOperationException("Identity:Authority is required."));
        options.AddAudiences(builder.Configuration["Identity:Audience"]
            ?? throw new InvalidOperationException("Identity:Audience is required."));
        options.UseSystemNetHttp();
        options.UseAspNetCore();
    });

builder.Services.AddAuthentication(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);

builder.Services.AddAuthorization();

// Configure MartenDB. The connection string is required; there is no fallback password.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

builder.Services.AddMarten(opts =>
{
    opts.Connection(connectionString);
    opts.AutoCreateSchemaObjects = Marten.Schema.AutoCreate.CreateOrUpdate;

    // Configure Post document
    opts.Schema.For<Post>()
        .Identity(x => x.Id)
        .Index(x => x.Title)
        .Index(x => x.AuthorId)
        .Index(x => x.CreatedAt)
        .Index(x => x.IsPublished);
});

// Configure Wolverine
builder.Host.UseWolverine();

var app = builder.Build();

// Configure middleware pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// ============================================================================
// DOMAIN ENTITIES
// ============================================================================

public class Post
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string AuthorId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public bool IsPublished { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public List<string> Tags { get; set; } = new();

    public static Post Create(string title, string content, string authorId, string authorName)
    {
        return new Post
        {
            Id = Guid.NewGuid(),
            Title = title,
            Content = content,
            AuthorId = authorId,
            AuthorName = authorName,
            IsPublished = false,
            CreatedAt = DateTime.UtcNow,
            Tags = new List<string>()
        };
    }

    public void Update(string title, string content, List<string> tags)
    {
        Title = title;
        Content = content;
        Tags = tags ?? new List<string>();
        UpdatedAt = DateTime.UtcNow;
    }

    public void Publish()
    {
        IsPublished = true;
        PublishedAt = DateTime.UtcNow;
    }
}

// ============================================================================
// COMMANDS & QUERIES
// ============================================================================

public record CreatePostCommand(
    string Title,
    string Content,
    List<string> Tags,
    string AuthorId,
    string AuthorName);

public record UpdatePostCommand(
    Guid Id,
    string Title,
    string Content,
    List<string> Tags,
    string AuthorId);

public record DeletePostCommand(Guid Id, string AuthorId);

public record PublishPostCommand(Guid Id, string AuthorId);

public record GetPostsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? PublishedOnly = null)
{
    // Set by the controller from the token, never bound from the request
    [BindNever]
    public string? CallerId { get; init; }
}

public record GetPostByIdQuery(Guid Id);

// ============================================================================
// DTOs
// ============================================================================

public record PostResponse(
    Guid Id,
    string Title,
    string Content,
    string AuthorId,
    string AuthorName,
    bool IsPublished,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? PublishedAt,
    List<string> Tags);

public record PagedResult<T>(
    List<T> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages);

public sealed record CreatePostRequest : IValidatableObject
{
    [Required, MaxLength(200)]
    public string Title { get; init; } = string.Empty;

    [Required, MinLength(10)]
    public string Content { get; init; } = string.Empty;

    public List<string>? Tags { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Tags?.Any(tag => tag.Length > 50) == true)
            yield return new ValidationResult("Each tag cannot exceed 50 characters", new[] { nameof(Tags) });
    }
}

public sealed record UpdatePostRequest
{
    [Required, MaxLength(200)]
    public string Title { get; init; } = string.Empty;

    [Required, MinLength(10)]
    public string Content { get; init; } = string.Empty;

    public List<string>? Tags { get; init; }
}

// ============================================================================
// COMMAND HANDLERS
// ============================================================================

public class CreatePostHandler
{
    private readonly IDocumentSession _session;
    private readonly ILogger<CreatePostHandler> _logger;

    public CreatePostHandler(IDocumentSession session, ILogger<CreatePostHandler> logger)
    {
        _session = session;
        _logger = logger;
    }

    public async Task<PostResponse> Handle(CreatePostCommand command)
    {
        _logger.LogInformation("Creating post with title: {Title}", command.Title);

        var post = Post.Create(
            command.Title,
            command.Content,
            command.AuthorId,
            command.AuthorName);

        post.Tags = command.Tags ?? new List<string>();

        _session.Store(post);
        await _session.SaveChangesAsync();

        _logger.LogInformation("Post created with ID: {PostId}", post.Id);

        return MapToResponse(post);
    }

    private static PostResponse MapToResponse(Post post) =>
        new(post.Id, post.Title, post.Content, post.AuthorId, post.AuthorName,
            post.IsPublished, post.CreatedAt, post.UpdatedAt, post.PublishedAt, post.Tags);
}

public class UpdatePostHandler
{
    private readonly IDocumentSession _session;
    private readonly ILogger<UpdatePostHandler> _logger;

    public UpdatePostHandler(IDocumentSession session, ILogger<UpdatePostHandler> logger)
    {
        _session = session;
        _logger = logger;
    }

    public async Task<PostResponse?> Handle(UpdatePostCommand command)
    {
        _logger.LogInformation("Updating post with ID: {PostId}", command.Id);

        var post = await _session.LoadAsync<Post>(command.Id);
        if (post == null)
        {
            _logger.LogWarning("Post with ID {PostId} not found", command.Id);
            return null;
        }

        if (post.AuthorId != command.AuthorId)
        {
            _logger.LogWarning("User {UserId} not authorized to update post {PostId}",
                command.AuthorId, command.Id);
            throw new UnauthorizedAccessException("Not authorized to update this post");
        }

        post.Update(command.Title, command.Content, command.Tags ?? new List<string>());

        _session.Update(post);
        await _session.SaveChangesAsync();

        _logger.LogInformation("Post updated successfully: {PostId}", post.Id);

        return new PostResponse(
            post.Id, post.Title, post.Content, post.AuthorId, post.AuthorName,
            post.IsPublished, post.CreatedAt, post.UpdatedAt, post.PublishedAt, post.Tags);
    }
}

public class DeletePostHandler
{
    private readonly IDocumentSession _session;
    private readonly ILogger<DeletePostHandler> _logger;

    public DeletePostHandler(IDocumentSession session, ILogger<DeletePostHandler> logger)
    {
        _session = session;
        _logger = logger;
    }

    public async Task<bool> Handle(DeletePostCommand command)
    {
        _logger.LogInformation("Deleting post with ID: {PostId}", command.Id);

        var post = await _session.LoadAsync<Post>(command.Id);
        if (post == null) return false;

        if (post.AuthorId != command.AuthorId)
        {
            throw new UnauthorizedAccessException("Not authorized to delete this post");
        }

        _session.Delete(post);
        await _session.SaveChangesAsync();

        _logger.LogInformation("Post deleted successfully: {PostId}", command.Id);
        return true;
    }
}

// ============================================================================
// QUERY HANDLERS
// ============================================================================

public class GetPostsHandler
{
    private readonly IQuerySession _session;
    private readonly ILogger<GetPostsHandler> _logger;

    public GetPostsHandler(IQuerySession session, ILogger<GetPostsHandler> logger)
    {
        _session = session;
        _logger = logger;
    }

    public async Task<PagedResult<PostResponse>> Handle(GetPostsQuery query)
    {
        // Bound the page so one anonymous request cannot pull the whole collection
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        _logger.LogInformation("Retrieving posts - Page: {Page}, PageSize: {PageSize}",
            page, pageSize);

        // A draft is visible to its author only
        var callerId = query.CallerId ?? string.Empty;
        IQueryable<Post> queryable = _session.Query<Post>()
            .Where(x => x.IsPublished || x.AuthorId == callerId);

        // Apply filters
        if (query.PublishedOnly == true)
            queryable = queryable.Where(x => x.IsPublished);

        if (!string.IsNullOrWhiteSpace(query.Search))
            queryable = queryable.Where(x =>
                x.Title.Contains(query.Search) || x.Content.Contains(query.Search));

        // Get total count
        var totalCount = await queryable.CountAsync();

        // Apply pagination and ordering
        var posts = await queryable
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var responses = posts.Select(p => new PostResponse(
            p.Id, p.Title, p.Content, p.AuthorId, p.AuthorName,
            p.IsPublished, p.CreatedAt, p.UpdatedAt, p.PublishedAt, p.Tags)).ToList();

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PagedResult<PostResponse>(responses, totalCount, page, pageSize, totalPages);
    }
}

public class GetPostByIdHandler
{
    private readonly IQuerySession _session;

    public GetPostByIdHandler(IQuerySession session)
    {
        _session = session;
    }

    public async Task<PostResponse?> Handle(GetPostByIdQuery query)
    {
        var post = await _session.LoadAsync<Post>(query.Id);
        if (post == null) return null;

        return new PostResponse(
            post.Id, post.Title, post.Content, post.AuthorId, post.AuthorName,
            post.IsPublished, post.CreatedAt, post.UpdatedAt, post.PublishedAt, post.Tags);
    }
}

// ============================================================================
// AUTHENTICATION
// ============================================================================

// Sign-in and token issuance belong to OpenIddict in the identity service. Add no password grant and no endpoint that
// mints a token here. OpenIddict keeps the JWT claim names, so the controllers read "sub" and "name".

// ============================================================================
// CONTROLLERS
// ============================================================================

[ApiController]
[Route("api/[controller]")]
public class PostsController : ControllerBase
{
    private readonly IMessageBus _messageBus;
    private readonly ILogger<PostsController> _logger;

    public PostsController(IMessageBus messageBus, ILogger<PostsController> logger)
    {
        _messageBus = messageBus;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<PostResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<PostResponse>>> GetAll(
        [FromQuery] GetPostsQuery query)
    {
        // The handler returns published posts plus the caller's own drafts
        var scoped = query with { CallerId = User.FindFirst("sub")?.Value };

        var result = await _messageBus.InvokeAsync<PagedResult<PostResponse>>(scoped);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PostResponse>> GetById(Guid id)
    {
        var query = new GetPostByIdQuery(id);
        var result = await _messageBus.InvokeAsync<PostResponse?>(query);

        // A draft is a 404 for everyone except its author
        var callerId = User.FindFirst("sub")?.Value;
        if (result == null || (!result.IsPublished && result.AuthorId != callerId))
            return NotFound();
        return Ok(result);
    }

    [Authorize]
    [HttpPost]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PostResponse>> Create([FromBody] CreatePostRequest request)
    {
        // No shared fallback id: callers without the claim would own each other's posts
        if (User.FindFirst("sub")?.Value is not { Length: > 0 } userId)
            return Unauthorized();

        var userName = User.FindFirst("name")?.Value ?? "Unknown User";

        var command = new CreatePostCommand(
            request.Title,
            request.Content,
            request.Tags ?? new List<string>(),
            userId,
            userName);

        var result = await _messageBus.InvokeAsync<PostResponse>(command);

        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [Authorize]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PostResponse>> Update(
        Guid id,
        [FromBody] UpdatePostRequest request)
    {
        if (User.FindFirst("sub")?.Value is not { Length: > 0 } userId)
            return Unauthorized();

        var command = new UpdatePostCommand(
            id,
            request.Title,
            request.Content,
            request.Tags ?? new List<string>(),
            userId);

        try
        {
            var result = await _messageBus.InvokeAsync<PostResponse?>(command);
            if (result == null) return NotFound();
            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [Authorize]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        if (User.FindFirst("sub")?.Value is not { Length: > 0 } userId)
            return Unauthorized();

        var command = new DeletePostCommand(id, userId);

        try
        {
            var success = await _messageBus.InvokeAsync<bool>(command);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
