using ISynergy.Framework.CQRS.Queries;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.CQRS.Tests.Queries;

[TestClass]
public class IQueryTests
{
    private sealed record GetNameQuery : IQuery<string>;

    [TestMethod]
    public void ResultType_QueryWithStringResult_ReturnsTypeOfResult()
    {
        IQuery<string> query = new GetNameQuery();

        Assert.AreEqual(typeof(string), query.ResultType);
    }
}
