using ISynergy.Framework.CQRS.Commands;
using ISynergy.Framework.CQRS.Dispatchers;
using ISynergy.Framework.CQRS.Queries;
using ISynergy.Framework.CQRS.TestImplementations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.CQRS.Handlers;

[TestClass]
[RequiresUnreferencedCode("The reflection based query dispatch and handler registration paths are the subject of these tests.")]
[RequiresDynamicCode("The reflection based query dispatch and handler registration paths are the subject of these tests.")]
public class ErrorHandlingTests
{
    [TestMethod]
    public async Task CommandHandler_ThrowsException_PropagatesThroughDispatcher()
    {
        // Arrange
        var services = new ServiceCollection();
        var handlerMock = new Mock<ICommandHandler<TestCommand>>();

        handlerMock
            .Setup(h => h.HandleAsync(It.IsAny<TestCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Test exception"));

        services.AddScoped(_ => handlerMock.Object);
        var provider = services.BuildServiceProvider();

        var dispatcher = new CommandDispatcher(provider, Mock.Of<ILogger<CommandDispatcher>>());
        var command = new TestCommand();

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await dispatcher.DispatchAsync(command, TestContext.CancellationToken));

        Assert.AreEqual("Test exception", exception.Message);
    }

    [TestMethod]
    public async Task QueryHandler_ThrowsException_PropagatesThroughDispatcher()
    {
        // Arrange
        var services = new ServiceCollection();
        var handlerMock = new Mock<IQueryHandler<TestQuery, string>>();

        handlerMock
            .Setup(h => h.HandleAsync(It.IsAny<TestQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Test query exception"));

        services.AddScoped(_ => handlerMock.Object);
        var provider = services.BuildServiceProvider();

        var dispatcher = new QueryDispatcher(provider, Mock.Of<ILogger<QueryDispatcher>>());
        var query = new TestQuery();

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await dispatcher.DispatchAsync<string>(query, TestContext.CancellationToken));

        Assert.AreEqual("Test query exception", exception.Message);
    }

    public TestContext TestContext { get; set; }
}