using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class LoggerExtensionsTests
{
    [TestMethod]
    public void CurrentLogLevel_WarningAndAboveEnabled_ReturnsWarning()
    {
        var logger = new Mock<ILogger>();
        logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>()))
            .Returns((LogLevel level) => level >= LogLevel.Warning);

        var level = logger.Object.CurrentLogLevel();

        Assert.AreEqual(LogLevel.Warning, level);
    }

    [TestMethod]
    public void CurrentLogLevel_NothingEnabled_ReturnsNone()
    {
        var logger = new Mock<ILogger>();
        logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(false);

        var level = logger.Object.CurrentLogLevel();

        Assert.AreEqual(LogLevel.None, level);
    }
}
