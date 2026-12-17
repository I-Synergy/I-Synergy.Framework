/*
 * ============================================================================
 * EXAMPLE 1: Complete RESTful API with ASP.NET Core
 * ============================================================================
 *
 * This example demonstrates a production-ready blog API with:
 * - ASP.NET Core Web API controllers and minimal APIs
 * - Wolverine message handling (commands/queries)
 * - MartenDB document storage
 * - JWT authentication and authorization
 * - Request validation and error handling
 * - API versioning and OpenAPI documentation
 *
 * Technologies:
 * - ASP.NET Core 8.0+
 * - Wolverine for CQRS
 * - MartenDB for persistence
 * - JWT Bearer authentication
 * - Data Annotations and IValidatableObject for request validation
 *
 * Lines: ~550
 * Complexity: Intermediate
 */

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using System.ComponentModel.DataAnnotations;
using Marten;
using Wolverine;

// ============================================================================
// PROGRAM.CS - Application Startup
// ============================================================================

var builder = WebApplication.CreateBuilder(args);

// Configure services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

// Configure JWT authentication. Required settings throw at startup; there are no fallback values.
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = Encoding.UTF8.GetBytes(jwtSettings["SecretKey"]
    ?? throw new InvalidOperationException("JwtSettings:SecretKey is required (user secrets or environment variable)."));
if (secretKey.Length < 32)
    throw new InvalidOperationException("JwtSettings:SecretKey must be at least 32 bytes (256 bits).");
var jwtIssuer = jwtSettings["Issuer"]
    ?? throw new InvalidOperationException("JwtSettings:Issuer is required.");
var jwtAudience = jwtSettings["Audience"]
    ?? throw new InvalidOperationException("JwtSettings:Audience is required.");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(secretKey),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

// Rate limit login attempts per client IP to slow brute-force attacks
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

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

app.UseAuthentication();   // identifies the caller, so the limiter can partition by it
app.UseRateLimiter();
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

public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
    public DateTime CreatedAt { get; set; }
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
    bool? PublishedOnly = null);

public record GetPostByIdQuery(Guid Id);

public record LoginCommand(string Email, string Password);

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

public record LoginRequest(string Email, string Password);

public record LoginResponse(string Token, string Email, string Name);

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

        var queryable = _session.Query<Post>();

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

public class AuthService
{
    private readonly IConfiguration _configuration;

    public AuthService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public string GenerateJwtToken(string userId, string email, string name, string role)
    {
        var jwtSettings = _configuration.GetSection("JwtSettings");
        var secretKey = Encoding.UTF8.GetBytes(jwtSettings["SecretKey"]
            ?? throw new InvalidOperationException("JwtSettings:SecretKey is required."));
        var issuer = jwtSettings["Issuer"]
            ?? throw new InvalidOperationException("JwtSettings:Issuer is required.");
        var audience = jwtSettings["Audience"]
            ?? throw new InvalidOperationException("JwtSettings:Audience is required.");

        var tokenHandler = new JwtSecurityTokenHandler();
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Email, email),
                new Claim(ClaimTypes.Name, name),
                new Claim(ClaimTypes.Role, role)
            }),
            Issuer = issuer,
            Audience = audience,
            Expires = DateTime.UtcNow.AddHours(8),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(secretKey),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }
}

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
        // Anonymous callers see published posts only; drafts need an authenticated request
        var scoped = User.Identity?.IsAuthenticated == true
            ? query
            : query with { PublishedOnly = true };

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

        // Drafts are not disclosed to anonymous callers
        if (result == null || (!result.IsPublished && User.Identity?.IsAuthenticated != true))
            return NotFound();
        return Ok(result);
    }

    [Authorize]
    [HttpPost]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PostResponse>> Create([FromBody] CreatePostRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "unknown";
        var userName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown User";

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
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "unknown";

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
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "unknown";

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

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly IQuerySession _session;
    private readonly IPasswordHasher<User> _passwordHasher;

    public AuthController(
        AuthService authService,
        IQuerySession session,
        IPasswordHasher<User> passwordHasher)
    {
        _authService = authService;
        _session = session;
        _passwordHasher = passwordHasher;
    }

    [EnableRateLimiting("login")]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        // Users are stored with a PasswordHasher<User> hash; no credentials are built in.
        // Users are created by your registration flow, which calls HashPassword before storing.
        var user = await _session.Query<User>()
            .Where(x => x.Email == request.Email)
            .FirstOrDefaultAsync(cancellationToken);

        if (user == null ||
            _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password)
                == PasswordVerificationResult.Failed)
        {
            return Unauthorized();
        }

        var token = _authService.GenerateJwtToken(
            user.Id.ToString(),
            user.Email,
            user.Name,
            user.Role);

        return Ok(new LoginResponse(token, user.Email, user.Name));
    }
}
