using ISynergy.Framework.CQRS.Abstractions.Commands;
using ISynergy.Framework.CQRS.Abstractions.Dispatchers;
using ISynergy.Framework.CQRS.Commands;
using ISynergy.Framework.CQRS.Queries;
using ISynergy.Framework.CQRS.TestImplementations;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.CQRS.Extensions;

[TestClass]
[RequiresUnreferencedCode("The reflection based query dispatch and handler registration paths are the subject of these tests.")]
[RequiresDynamicCode("The reflection based query dispatch and handler registration paths are the subject of these tests.")]
public class ServiceCollectionExtensionsTests
{
    [TestMethod]
    public void AddCQRS_RegistersDispatchers()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();

        // Act
        services.AddCQRS();
        var provider = services.BuildServiceProvider();

        // Assert
        var commandDispatcher = provider.GetService<ICommandDispatcher>();
        var queryDispatcher = provider.GetService<IQueryDispatcher>();

        Assert.IsNotNull(commandDispatcher);
        Assert.IsNotNull(queryDispatcher);
    }

    [TestMethod]
    public void AddHandlers_RegistersAllHandlersInAssembly()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCQRS();

        // Act
        services.AddHandlers(typeof(TestCommandHandler).Assembly);
        var provider = services.BuildServiceProvider();

        // Assert
        var commandHandler = provider.GetService<ICommandHandler<TestCommand>>();
        var commandWithResultHandler = provider.GetService<ICommandHandler<TestCommandWithResult, string>>();
        var queryHandler = provider.GetService<IQueryHandler<TestQuery, string>>();

        Assert.IsNotNull(commandHandler);
        Assert.IsNotNull(commandWithResultHandler);
        Assert.IsNotNull(queryHandler);
    }

    [TestMethod]
    public async Task CompleteIntegrationTest_CommandDispatcherWithHandlers()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCQRS();
        services.AddHandlers(typeof(TestCommandHandler).Assembly);
        var provider = services.BuildServiceProvider();

        var commandDispatcher = provider.GetRequiredService<ICommandDispatcher>();
        var command = new TestCommandWithResult { Input = "Integration Test" };

        // Act
        var result = await commandDispatcher.DispatchAsync<TestCommandWithResult, string>(command, TestContext.CancellationToken);

        // Assert
        Assert.AreEqual("Result: Integration Test", result);
    }

    [TestMethod]
    public async Task CompleteIntegrationTest_QueryDispatcherWithHandlers()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCQRS();
        services.AddHandlers(typeof(TestQueryHandler).Assembly);
        var provider = services.BuildServiceProvider();

        var queryDispatcher = provider.GetRequiredService<IQueryDispatcher>();
        var query = new TestQuery { Parameter = "Integration Query" };

        // Act
        var result = await queryDispatcher.DispatchAsync<string>(query, TestContext.CancellationToken);

        // Assert
        Assert.AreEqual("Query Result: Integration Query", result);
    }

    public TestContext TestContext { get; set; }
}