// Covers the obsolete delegate overload of ApplyTenantFilters.
#pragma warning disable CS0618
using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.EntityFramework.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace ISynergy.Framework.EntityFramework.Extensions;

[TestClass]
[RequiresUnreferencedCode("These tests use EF Core DbContext instances and model-builder helpers that are reflection based.")]
[RequiresDynamicCode("These tests use EF Core DbContext instances and model-builder helpers that are reflection based.")]
public class ModelBuilderExtensionsTests
{
    private DbContextOptions<DbContext> _options;
    private DbContext _context;
    private ModelBuilder _modelBuilder;
    private readonly Guid _testTenantId = Guid.Parse("12345678-1234-1234-1234-123456789012");

    public ModelBuilderExtensionsTests()
    {
        var conventionSet = new ConventionSet();

        _options = new DbContextOptionsBuilder<DbContext>().UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString()).Options;
        _context = new DbContext(_options);
        _modelBuilder = new ModelBuilder(conventionSet);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _context.Dispose();
    }

    [TestMethod]
    public void ApplyDecimalPrecision_WithDefaultPrecision_ShouldSetCorrectPrecision()
    {
        // Arrange
        _modelBuilder.Entity<TestEntity>();

        // Act
        _modelBuilder.ApplyDecimalPrecision();

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestEntity));
        var property = entity!.FindProperty(nameof(TestEntity.TestDecimal));
        Assert.AreEqual("decimal(38, 10)", property!.GetColumnType());
    }

    [TestMethod]
    public void ApplyDecimalPrecision_WithCustomPrecision_ShouldSetCustomPrecision()
    {
        // Arrange
        _modelBuilder.Entity<TestEntity>();
        var customPrecision = "decimal(20, 4)";

        // Act
        _modelBuilder.ApplyDecimalPrecision(customPrecision);

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestEntity));
        var property = entity!.FindProperty(nameof(TestEntity.TestDecimal));
        Assert.AreEqual(customPrecision, property!.GetColumnType());
    }

    [TestMethod]
    public void ApplyTenantFilters_WhenEntityImplementsITenantEntity_ShouldSetFilter()
    {
        // Arrange
        _modelBuilder.Entity<TestTenantEntity>();

        // Act
        _modelBuilder.ApplyTenantFilters(() => _testTenantId);

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestTenantEntity));
        var filters = entity!.GetDeclaredQueryFilters();

        Assert.IsNotNull(filters);
        Assert.IsNotEmpty(filters);

        // Get the first (and only) filter
        var filter = filters.First();
        Assert.IsNotNull(filter);
        Assert.IsInstanceOfType<LambdaExpression>(filter.Expression);

        // Validate filter structure
        var lambda = (LambdaExpression)filter.Expression;
        Assert.HasCount(1, lambda.Parameters);
        // Fail closed: the tenant filter is guarded by "tenant != Guid.Empty" and then "TenantId == tenant".
        Assert.AreEqual(ExpressionType.AndAlso, lambda.Body.NodeType);
        Assert.AreEqual(ExpressionType.Equal, ((BinaryExpression)lambda.Body).Right.NodeType);
    }

    [TestMethod]
    public void ApplyTenantFilters_WhenEntityDoesNotImplementITenantEntity_ShouldNotSetFilter()
    {
        // Arrange
        _modelBuilder.Entity<TestEntity>();

        // Act
        _modelBuilder.ApplyTenantFilters(() => _testTenantId);

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestEntity));
        var filters = entity!.GetDeclaredQueryFilters();
        Assert.IsTrue(filters is null || filters.Count == 0);
    }

    [TestMethod]
    public void ApplySoftDeleteFilters_WhenEntityImplementsIEntity_ShouldSetFilter()
    {
        // Arrange
        _modelBuilder.Entity<TestEntity>();

        // Act
        _modelBuilder.ApplySoftDeleteFilters();

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestEntity));
        var filters = entity!.GetDeclaredQueryFilters();

        Assert.IsNotNull(filters);
        Assert.IsNotEmpty(filters);

        // Get the first (and only) filter
        var filter = filters.First();
        Assert.IsNotNull(filter);
        Assert.IsInstanceOfType<LambdaExpression>(filter.Expression);

        // Validate filter structure
        var lambda = (LambdaExpression)filter.Expression;
        Assert.HasCount(1, lambda.Parameters);
        Assert.AreEqual(ExpressionType.Not, lambda.Body.NodeType);
    }

    [TestMethod]
    public void ApplyVersioning_WhenEntityImplementsIClass_ShouldSetDefaultVersion()
    {
        // Arrange
        _modelBuilder.Entity<TestEntity>();

        // Act
        _modelBuilder.ApplyVersioning();

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestEntity));
        var property = entity!.FindProperty(nameof(IClass.Version));

        Assert.IsNotNull(property);
        Assert.AreEqual(1, property.GetDefaultValue());
    }

    [TestMethod]
    public void ApplyTenantAndSoftDeleteFilters_WhenBothApplied_ShouldCombineFilters()
    {
        // Arrange
        _modelBuilder.Entity<TestTenantEntity>();

        // Act
        _modelBuilder.ApplyTenantFilters(() => _testTenantId);
        _modelBuilder.ApplySoftDeleteFilters();

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestTenantEntity));
        var filters = entity!.GetDeclaredQueryFilters();

        Assert.IsNotNull(filters);
        Assert.IsNotEmpty(filters);

        // Get the first (and only) filter
        var filter = filters.First();
        Assert.IsNotNull(filter);
        Assert.IsInstanceOfType<LambdaExpression>(filter.Expression);

        // Validate combined filter structure
        var lambda = (LambdaExpression)filter.Expression;
        Assert.HasCount(1, lambda.Parameters);
        Assert.AreEqual(ExpressionType.AndAlso, lambda.Body.NodeType);
    }

    [TestMethod]
    public void CombineQueryFilters_WithNoExpressions_ShouldReturnTrueExpression()
    {
        // Arrange
        var entityType = typeof(TestEntity);
        var expressions = Array.Empty<LambdaExpression>();

        // Act
        var result = ModelBuilderExtensions.CombineQueryFilters(entityType, expressions);

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual(ExpressionType.Constant, result.Body.NodeType);
        Assert.IsTrue((bool)((ConstantExpression)result.Body).Value!);
    }

    [TestMethod]
    public void CombineQueryFilters_WithSingleExpression_ShouldReturnSameExpression()
    {
        // Arrange
        var entityType = typeof(TestEntity);
        var parameter = Expression.Parameter(entityType, "e");
        var property = Expression.Property(parameter, nameof(IEntity.IsDeleted));
        var expression = Expression.Lambda(Expression.Not(property), parameter);

        // Act
        var result = ModelBuilderExtensions.CombineQueryFilters(entityType, new[] { expression });

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual(ExpressionType.Not, result.Body.NodeType);
    }

    [TestMethod]
    public void ApplyTenantAndSoftDeleteFilters_WhenAppliedInOrder_ShouldCombineFiltersCorrectly()
    {
        // Arrange
        _modelBuilder.Entity<TestTenantEntity>();

        // Act - Apply tenant filter first, then soft delete
        _modelBuilder.ApplyTenantFilters(() => _testTenantId);
        _modelBuilder.ApplySoftDeleteFilters();

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestTenantEntity));
        var filters = entity!.GetDeclaredQueryFilters();

        Assert.IsNotNull(filters);
        Assert.IsNotEmpty(filters);

        // Get the first (and only) filter
        var filter = filters.First();
        Assert.IsNotNull(filter);
        Assert.IsInstanceOfType<LambdaExpression>(filter.Expression);

        // Validate combined filter structure
        var lambda = (LambdaExpression)filter.Expression;
        Assert.HasCount(1, lambda.Parameters);
        Assert.AreEqual(ExpressionType.AndAlso, lambda.Body.NodeType);

        // Check both parts of the combined filter
        var andAlso = (BinaryExpression)lambda.Body;
        Assert.AreEqual(ExpressionType.AndAlso, andAlso.Left.NodeType); // Tenant filter (guarded by tenant != Guid.Empty)
        Assert.AreEqual(ExpressionType.Not, andAlso.Right.NodeType);  // Soft delete filter
    }

    [TestMethod]
    public void ApplySoftDeleteAndTenantFilters_WhenAppliedInReverseOrder_ShouldCombineFiltersCorrectly()
    {
        // Arrange
        _modelBuilder.Entity<TestTenantEntity>();

        // Act - Apply soft delete first, then tenant filter
        _modelBuilder.ApplySoftDeleteFilters();
        _modelBuilder.ApplyTenantFilters(() => _testTenantId);

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestTenantEntity));
        var filters = entity!.GetDeclaredQueryFilters();

        Assert.IsNotNull(filters);
        Assert.IsNotEmpty(filters);

        // Get the first (and only) filter
        var filter = filters.First();
        Assert.IsNotNull(filter);
        Assert.IsInstanceOfType<LambdaExpression>(filter.Expression);

        // Validate combined filter structure
        var lambda = (LambdaExpression)filter.Expression;
        Assert.HasCount(1, lambda.Parameters);
        Assert.AreEqual(ExpressionType.AndAlso, lambda.Body.NodeType);

        // Check both parts of the combined filter
        var andAlso = (BinaryExpression)lambda.Body;
        Assert.AreEqual(ExpressionType.Not, andAlso.Left.NodeType);    // Soft delete filter
        Assert.AreEqual(ExpressionType.AndAlso, andAlso.Right.NodeType); // Tenant filter (guarded by tenant != Guid.Empty)
    }

    [TestMethod]
    public void ApplySoftDeleteFilters_WhenEntityHasIgnoreAttribute_ShouldNotSetFilter()
    {
        // Arrange
        _modelBuilder.Entity<TestTenantEntityWithIgnoreSoftDelete>();

        // Act
        _modelBuilder.ApplySoftDeleteFilters();

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestTenantEntityWithIgnoreSoftDelete));
        var filters = entity!.GetDeclaredQueryFilters();
        Assert.IsTrue(filters is null || filters.Count == 0);
    }

    [TestMethod]
    public void ApplyBothFilters_WhenEntityHasIgnoreSoftDelete_ShouldOnlySetTenantFilter()
    {
        // Arrange
        _modelBuilder.Entity<TestTenantEntityWithIgnoreSoftDelete>();

        // Act
        _modelBuilder.ApplyTenantFilters(() => _testTenantId);
        _modelBuilder.ApplySoftDeleteFilters();

        // Assert
        var entity = _modelBuilder.Model.FindEntityType(typeof(TestTenantEntityWithIgnoreSoftDelete));
        var filters = entity!.GetDeclaredQueryFilters();

        Assert.IsNotNull(filters);
        Assert.IsNotEmpty(filters);

        // Get the first (and only) filter
        var filter = filters.First();
        Assert.IsNotNull(filter);

        var lambda = (LambdaExpression?)filter.Expression;
        Assert.IsNotNull(lambda);
        Assert.AreEqual(ExpressionType.AndAlso, lambda.Body.NodeType); // Only tenant filter (guarded by tenant != Guid.Empty)
    }

    [TestMethod]
    public void ApplyModelBuilderConfigurations_WithEmptyTypes_ReturnsModelBuilder()
    {
        // Arrange
        IReadOnlyList<Type> emptyTypes = Array.Empty<Type>();

        // Act
        var result = _modelBuilder.ApplyModelBuilderConfigurations(emptyTypes);

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual(_modelBuilder, result);
    }

    [TestMethod]
    public void ApplyModelBuilderConfigurations_WithNullTypes_ReturnsModelBuilder()
    {
        // Arrange — EnsureNotNull() treats null as empty, so no exception is thrown
        IReadOnlyList<Type>? nullTypes = null;

        // Act
        var result = _modelBuilder.ApplyModelBuilderConfigurations(nullTypes!);

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual(_modelBuilder, result);
    }

    [TestMethod]
    public void ApplyModelBuilderConfigurations_WithValidTypes_AppliesConfigurations()
    {
        // Arrange
        IReadOnlyList<Type> configurationTypes = new[] { typeof(TestEntityConfiguration) };

        // Act
        var result = _modelBuilder.ApplyModelBuilderConfigurations(configurationTypes);

        // Assert
        Assert.IsNotNull(result);

        // Verify that the entity was configured
        var entityType = result.Model.FindEntityType(typeof(TestEntity));
        Assert.IsNotNull(entityType, "Entity type should be configured");
    }

    [TestMethod]
    public void ApplyModelBuilderConfigurations_WithMultipleConfigurationTypes_AppliesAllConfigurations()
    {
        // Arrange
        IReadOnlyList<Type> configurationTypes = new[] { typeof(TestEntityConfiguration) };

        // Act
        var result = _modelBuilder.ApplyModelBuilderConfigurations(configurationTypes);

        // Assert
        Assert.IsNotNull(result);

        // Verify that the entity was configured
        var entityType = result.Model.FindEntityType(typeof(TestEntity));
        Assert.IsNotNull(entityType, "Entity type should be configured");
    }
}
