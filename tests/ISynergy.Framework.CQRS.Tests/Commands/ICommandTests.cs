using ISynergy.Framework.CQRS.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.CQRS.Tests.Commands;

[TestClass]
public class ICommandTests
{
    private sealed record CreateNumberCommand : ICommand<int>;

    [TestMethod]
    public void ResultType_CommandWithInt32Result_ReturnsTypeOfResult()
    {
        ICommand<int> command = new CreateNumberCommand();

        Assert.AreEqual(typeof(int), command.ResultType);
    }
}
