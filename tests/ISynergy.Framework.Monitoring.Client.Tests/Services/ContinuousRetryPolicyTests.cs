using ISynergy.Framework.Monitoring.Client.Services;
using RetryContext = Microsoft.AspNetCore.SignalR.Client.RetryContext;

namespace ISynergy.Framework.Monitoring.Client.Tests.Services;

[TestClass]
public class ContinuousRetryPolicyTests
{
    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(3, 10)]
    [DataRow(100_000, 60)]
    public void NextRetryDelay_NeverStopsAndStaysWithinAMinute(int previousRetries, int longestSeconds)
    {
        var delay = new ContinuousRetryPolicy().NextRetryDelay(new RetryContext { PreviousRetryCount = previousRetries });

        Assert.IsNotNull(delay);
        Assert.IsInRange(TimeSpan.FromSeconds(longestSeconds / 2d), TimeSpan.FromSeconds(longestSeconds), delay.Value);
    }
}
