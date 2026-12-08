using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Utilities;

[TestClass]
public class NetworkUtilityCancellationTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task GetInternetIPAddressAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await AssertCancelledAsync(() => NetworkUtility.GetInternetIPAddressAsync(cancellation.Token));
    }

    [TestMethod]
    public async Task IsInternetConnectionAvailable_CancelledToken_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await AssertCancelledAsync(() => NetworkUtility.IsInternetConnectionAvailable(cancellation.Token));
    }

    [TestMethod]
    public async Task IsUrlReachableAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await AssertCancelledAsync(() => NetworkUtility.IsUrlReachableAsync(new Uri("https://example.invalid/"), "GET", cancellation.Token));
    }

    [TestMethod]
    public async Task IsUrlReachableAsync_InvalidMethod_ThrowsArgumentException()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            NetworkUtility.IsUrlReachableAsync(new Uri("https://example.invalid/"), "BAD METHOD", TestContext.CancellationToken));
    }

    private static async Task AssertCancelledAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            return;
        }

        Assert.Fail("Expected OperationCanceledException when the caller cancels.");
    }
}
