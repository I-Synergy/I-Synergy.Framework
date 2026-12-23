using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.EntityFramework.Attributes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using System.Linq.Expressions;
using System.Reflection;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Extensions;

/// <summary>
/// Extension methods for <see cref="ModelBuilder"/> that configure EF Core models.
/// </summary>
public static class ModelBuilderExtensions
{
    /// <summary>
    /// Applies decimal column precision to all decimal properties in the model.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="currencyPrecision">The SQL column type string for decimal precision. Defaults to <c>decimal(38, 10)</c>.</param>
    /// <returns>The <paramref name="modelBuilder"/> for chaining.</returns>
    /// <remarks>
    /// This method calls <see cref="Type.GetProperties()"/> at runtime and is not AOT-safe.
    /// Applications publishing with Native AOT should use EF Core compiled models
    /// (<c>dotnet ef dbcontext optimize</c>) and register them via <c>UseModel()</c> in
    /// <c>OnConfiguring</c> to avoid runtime model-building reflection.
    /// </remarks>
    public static ModelBuilder ApplyDecimalPrecision(this ModelBuilder modelBuilder, string currencyPrecision = "decimal(38, 10)")
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var decimalProperties = entityType.ClrType.GetProperties()
                .Where(p => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) == typeof(decimal))
                // A column type configured before this call is kept. The annotation is read directly,
                // because the GetColumnType extension requires a relational provider.
                .Where(p => entityType.FindProperty(p.Name)?.FindAnnotation("Relational:ColumnType")?.Value is null)
                .ToList();

            foreach (var property in decimalProperties)
            {
                modelBuilder
                    .Entity(entityType.Name)
                    .Property(property.Name)
                    .HasColumnType(currencyPrecision);
            }
        }

        return modelBuilder;
    }

    /// <summary>
    /// Gives every entity type that implements <see cref="IEntity"/> and is not decorated with
    /// <see cref="IgnoreVersioningAttribute"/> a default <c>Version</c> of 1.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <returns>The <paramref name="modelBuilder"/> for chaining.</returns>
    /// <remarks>
    /// This method does not configure a concurrency token, and nothing increments <c>Version</c> for you.
    /// Without a token, two updates to the same row do not conflict. To detect lost updates, configure
    /// <c>Property(e =&gt; e.Version).IsConcurrencyToken()</c> yourself and increment the version when you change a row.
    /// This is a schema change, so it is not applied here.
    /// This method calls <c>Type.GetCustomAttributes(Type, bool)</c> at runtime and is not AOT-safe.
    /// Applications publishing with Native AOT should use EF Core compiled models
    /// (<c>dotnet ef dbcontext optimize</c>) and register them via <c>UseModel()</c> in
    /// <c>OnConfiguring</c> to avoid runtime model-building reflection.
    /// </remarks>
    [RequiresUnreferencedCode("Builds EF Core model configuration through reflection and expression trees; EF Core itself is not trim compatible.")]
    public static ModelBuilder ApplyVersioning(this ModelBuilder modelBuilder)
    {
        var clrTypes = modelBuilder.Model.GetEntityTypes()
            .Select(et => et.ClrType)
            .Where(t => typeof(IEntity).IsAssignableFrom(t) && t.GetCustomAttributes(typeof(IgnoreVersioningAttribute), true).Length == 0)
            .ToList();

        // Apply default version
        foreach (var type in clrTypes.Where(t => typeof(IClass).IsAssignableFrom(t)).EnsureNotNull())
        {
            modelBuilder.Entity(type)
                .Property<int>(nameof(IClass.Version))
                .HasDefaultValue(1);
        }

        return modelBuilder;
    }

    /// <summary>
    /// Applies a global query filter scoping all <see cref="ITenantEntity"/> entities to the current tenant.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="tenantId">A delegate that returns the current tenant identifier at query execution time.</param>
    /// <returns>The <paramref name="modelBuilder"/> for chaining.</returns>
    /// <remarks>
    /// <para>
    /// EF Core builds the model once per context type and reuses it for every later instance. The delegate is
    /// therefore fixed at that first build: it is called on each query, but whatever it captures (for example a
    /// scoped tenant service of the first context) is the same for every later context. Use the overload that
    /// takes the context so each context reads its own tenant, or a delegate that reads only ambient state
    /// (for example a static or <see cref="AsyncLocal{T}"/> value).
    /// </para>
    /// <para>
    /// This method constructs LINQ expression trees at runtime and is not AOT-safe.
    /// Applications publishing with Native AOT should define query filters directly
    /// in <c>OnModelCreating</c> using the strongly-typed
    /// <c>HasQueryFilter&lt;T&gt;(Expression&lt;Func&lt;T, bool&gt;&gt;)</c> overload instead of calling this helper.
    /// </para>
    /// </remarks>
    [RequiresUnreferencedCode("Builds EF Core model configuration through reflection and expression trees; EF Core itself is not trim compatible.")]
    [RequiresDynamicCode("Builds EF Core model configuration through expression trees and dynamic binding at run time; EF Core itself is not Native AOT compatible.")]
    [Obsolete("The model is cached per context type, so the delegate keeps what it captured from the first context. Use ApplyTenantFilters(this, context => context.CurrentTenantId).")]
    public static ModelBuilder ApplyTenantFilters(this ModelBuilder modelBuilder, Func<Guid> tenantId)
    {
        ArgumentNullException.ThrowIfNull(tenantId);

        // Invoking a constant delegate works for static method groups too; no instance is needed.
        var tenantValue = Expression.Invoke(Expression.Constant(tenantId));

        return ApplyTenantQueryFilters(modelBuilder, tenantValue);
    }

    /// <summary>
    /// Applies a global query filter scoping all <see cref="ITenantEntity"/> entities to the tenant of the context
    /// instance that runs the query.
    /// </summary>
    /// <typeparam name="TContext">The DbContext type.</typeparam>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="context">The context whose model is being built. Pass <c>this</c> from <c>OnModelCreating</c>.</param>
    /// <param name="tenantId">Selects the tenant from the context, for example <c>context =&gt; context.CurrentTenantId</c>.</param>
    /// <returns>The <paramref name="modelBuilder"/> for chaining.</returns>
    /// <remarks>
    /// The filter refers to the context, and EF Core evaluates it against the context instance that runs each query,
    /// so a cached model still filters each context by its own tenant.
    /// This method constructs LINQ expression trees at runtime and is not AOT-safe.
    /// </remarks>
    [RequiresUnreferencedCode("Builds EF Core model configuration through reflection and expression trees; EF Core itself is not trim compatible.")]
    [RequiresDynamicCode("Builds EF Core model configuration through expression trees and dynamic binding at run time; EF Core itself is not Native AOT compatible.")]
    public static ModelBuilder ApplyTenantFilters<TContext>(
        this ModelBuilder modelBuilder,
        TContext context,
        Expression<Func<TContext, Guid>> tenantId)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tenantId);

        var tenantValue = ReplacingExpressionVisitor.Replace(
            tenantId.Parameters[0],
            Expression.Constant(context, typeof(TContext)),
            tenantId.Body);

        return ApplyTenantQueryFilters(modelBuilder, tenantValue);
    }

    /// <summary>
    /// Adds <c>e =&gt; e.TenantId == tenantValue</c> to every <see cref="ITenantEntity"/> entity type, combined with any filter already set.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="tenantValue">The expression that yields the tenant identifier.</param>
    [RequiresUnreferencedCode("Builds EF Core model configuration through reflection and expression trees; EF Core itself is not trim compatible.")]
    [RequiresDynamicCode("Builds EF Core model configuration through expression trees and dynamic binding at run time; EF Core itself is not Native AOT compatible.")]
    private static ModelBuilder ApplyTenantQueryFilters(ModelBuilder modelBuilder, Expression tenantValue)
    {
        var clrTypes = modelBuilder.Model.GetEntityTypes().Select(et => et.ClrType).ToList();

        foreach (var type in clrTypes.Where(t => typeof(ITenantEntity).IsAssignableFrom(t)))
        {
            var parameter = Expression.Parameter(type, "e");
            var tenantIdProperty = Expression.Property(parameter, nameof(ITenantEntity.TenantId));
            // Fail closed: an empty tenant (Guid.Empty, e.g. a tenantless principal) matches no rows,
            // so rows stored with TenantId == Guid.Empty are never visible to it.
            var hasTenant = Expression.NotEqual(tenantValue, Expression.Constant(Guid.Empty));
            var tenantFilter = Expression.Lambda(
                Expression.AndAlso(hasTenant, Expression.Equal(tenantIdProperty, tenantValue)),
                parameter);
            var entityType = modelBuilder.Model.FindEntityType(type);

            if (entityType is null)
                continue;

            var existingFilter = entityType.GetDeclaredQueryFilters()?.FirstOrDefault();

            if (existingFilter is null)
            {
                modelBuilder.Entity(type).HasQueryFilter(tenantFilter);
            }
            else
            {
                // Filter out nulls to satisfy the non-nullable IEnumerable<LambdaExpression> parameter
                var filters = new[] { existingFilter.Expression, tenantFilter }
                    .OfType<LambdaExpression>();

                var combinedFilter = CombineQueryFilters(type, filters);

                modelBuilder.Entity(type).HasQueryFilter(combinedFilter);
            }
        }

        return modelBuilder;
    }

    /// <summary>
    /// Applies a global soft-delete query filter to all entity types that implement <see cref="IEntity"/>
    /// and are not decorated with <see cref="IgnoreSoftDeleteAttribute"/>.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <returns>The <paramref name="modelBuilder"/> for chaining.</returns>
    /// <remarks>
    /// This method constructs LINQ expression trees at runtime using <see cref="Expression.Lambda(Expression,ParameterExpression[])"/>
    /// and is not AOT-safe. Applications publishing with Native AOT should define query filters directly
    /// in <c>OnModelCreating</c> using the strongly-typed
    /// <c>HasQueryFilter&lt;T&gt;(Expression&lt;Func&lt;T, bool&gt;&gt;)</c> overload instead of calling this helper.
    /// </remarks>
    [RequiresUnreferencedCode("Builds EF Core model configuration through reflection and expression trees; EF Core itself is not trim compatible.")]
    [RequiresDynamicCode("Builds EF Core model configuration through expression trees and dynamic binding at run time; EF Core itself is not Native AOT compatible.")]
    public static ModelBuilder ApplySoftDeleteFilters(this ModelBuilder modelBuilder)
    {
        var clrTypes = modelBuilder.Model.GetEntityTypes()
            .Select(et => et.ClrType)
            .Where(t => typeof(IEntity).IsAssignableFrom(t) && t.GetCustomAttributes(typeof(IgnoreSoftDeleteAttribute), true).Length == 0)
            .ToList();

        foreach (var type in clrTypes.Where(t => typeof(IEntity).IsAssignableFrom(t)).EnsureNotNull())
        {
            var parameter = Expression.Parameter(type, "e");
            var isDeletedProperty = Expression.Property(parameter, nameof(IEntity.IsDeleted));
            var notExpression = Expression.Not(isDeletedProperty);
            var softDeleteFilter = Expression.Lambda(notExpression, parameter);
            var entityType = modelBuilder.Model.FindEntityType(type);

            if (entityType is null)
                continue;

            var existingFilters = entityType.GetDeclaredQueryFilters();
            var existingFilter = existingFilters?.FirstOrDefault();

            if (existingFilter is null)
            {
                modelBuilder.Entity(type).HasQueryFilter(softDeleteFilter);
            }
            else
            {
                // Filter out nulls to satisfy the non-nullable IEnumerable<LambdaExpression> parameter
                var filters = new[] { existingFilter.Expression, softDeleteFilter }
                    .OfType<LambdaExpression>();

                var combinedFilter = CombineQueryFilters(type, filters);

                modelBuilder.Entity(type).HasQueryFilter(combinedFilter);
            }
        }

        return modelBuilder;
    }

    // This is an expansion on the limitation in EFCore as described in ConvertFilterExpression<T>.
    // Since EFCore currently only allows 1 HasQueryFilter() call (and ignores all previous calls),
    // we need to create a single lambda expression for all filters.
    // See: https://github.com/aspnet/EntityFrameworkCore/issues/10275
    /// <summary>
    /// Combines multiple query filter lambda expressions into a single <c>AndAlso</c> expression.
    /// </summary>
    /// <param name="entityType">The CLR type of the entity the filter applies to.</param>
    /// <param name="expressions">The lambda expressions to combine.</param>
    /// <returns>A single <see cref="LambdaExpression"/> that is the logical AND of all supplied expressions.</returns>
    /// <remarks>
    /// This method constructs LINQ expression trees at runtime and is not AOT-safe.
    /// </remarks>
    [RequiresDynamicCode("Builds EF Core model configuration through expression trees and dynamic binding at run time; EF Core itself is not Native AOT compatible.")]
    public static LambdaExpression CombineQueryFilters(Type entityType, IEnumerable<LambdaExpression> expressions)
    {
        var parameter = Expression.Parameter(entityType);

        // Get the expressions list and ensure it's not null
        var filterExpressions = expressions.EnsureNotNull().ToList();

        if (filterExpressions.Count == 0)
            return Expression.Lambda(Expression.Constant(true), parameter);

        // Start with the first expression
        var firstExpr = filterExpressions[0];
        var combinedExpr = ReplacingExpressionVisitor.Replace(
            firstExpr.Parameters.Single(),
            parameter,
            firstExpr.Body);

        // Combine the rest of the expressions with AndAlso
        for (int i = 1; i < filterExpressions.Count; i++)
        {
            var expression = ReplacingExpressionVisitor.Replace(
                filterExpressions[i].Parameters.Single(),
                parameter,
                filterExpressions[i].Body);

            combinedExpr = Expression.AndAlso(combinedExpr, expression);
        }

        return Expression.Lambda(combinedExpr, parameter);
    }

    /// <summary>
    /// Applies the supplied <see cref="IEntityTypeConfiguration{TEntity}"/> implementation types to the
    /// <paramref name="modelBuilder"/> without performing any assembly scanning.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="configurationTypes">
    /// An explicit list of types that implement <see cref="IEntityTypeConfiguration{TEntity}"/>.
    /// Each type must have a public parameterless constructor.
    /// </param>
    /// <returns>The <paramref name="modelBuilder"/> for chaining.</returns>
    /// <remarks>
    /// <para>
    /// This overload takes the configuration types explicitly, so no assembly scan is needed.
    /// The caller supplies the types It is still reflection-based and not trim or
    /// Native AOT compatible, because EF Core is not.
    /// </para>
    /// <para>
    /// <c>Activator.CreateInstance</c> is still used internally, so the method requires each configuration type to
    /// have a public parameterless constructor.
    /// </para>
    /// <example>
    /// <code>
    /// modelBuilder.ApplyModelBuilderConfigurations(new List&lt;Type&gt;
    /// {
    ///     typeof(UserEntityConfiguration),
    ///     typeof(OrderEntityConfiguration),
    /// });
    /// </code>
    /// </example>
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// Thrown when a type in <paramref name="configurationTypes"/> does not implement
    /// <see cref="IEntityTypeConfiguration{TEntity}"/> or cannot be instantiated.
    /// </exception>
    [RequiresUnreferencedCode("Builds EF Core model configuration through reflection and expression trees; EF Core itself is not trim compatible.")]
    [RequiresDynamicCode("Builds EF Core model configuration through expression trees and dynamic binding at run time; EF Core itself is not Native AOT compatible.")]
    public static ModelBuilder ApplyModelBuilderConfigurations(this ModelBuilder modelBuilder, IReadOnlyList<Type> configurationTypes)
    {
        var configurationInterface = typeof(IEntityTypeConfiguration<>);

        foreach (var type in configurationTypes.EnsureNotNull())
        {
            if (!type.IsClass || type.IsAbstract)
                throw new ArgumentException($"Type '{type.FullName}' must be a non-abstract class.", nameof(configurationTypes));

            var implementsInterface = type.GetInterfaces().Any(i =>
                i.IsGenericType &&
                i.GetGenericTypeDefinition() == configurationInterface);

            if (!implementsInterface)
                throw new ArgumentException($"Type '{type.FullName}' does not implement IEntityTypeConfiguration<>.", nameof(configurationTypes));

            var instance = Activator.CreateInstance(type)
                ?? throw new ArgumentException($"Could not create an instance of type '{type.FullName}'.", nameof(configurationTypes));

            modelBuilder.ApplyConfiguration((dynamic)instance);
        }

        return modelBuilder;
    }
}
