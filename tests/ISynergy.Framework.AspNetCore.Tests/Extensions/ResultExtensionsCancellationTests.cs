using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net;
using System.Net.Http;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

[TestClass]
public class ResultExtensionsCancellationTests
{
    [TestMethod]
    public async Task ToResult_CancelledToken_ThrowsInsteadOfReadingTheBody()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ObservingContent() };
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => response.ToResult(TestJsonContext.Default.Result, cancellation.Token));
    }

    [TestMethod]
    public async Task ToPaginatedResult_CancelledToken_ThrowsInsteadOfReadingTheBody()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ObservingContent() };
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => response.ToPaginatedResult(TestJsonContext.Default.PaginatedResultInt32, cancellation.Token));
    }

    private sealed class ObservingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return stream.WriteAsync("{}"u8.ToArray(), cancellationToken).AsTask();
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
