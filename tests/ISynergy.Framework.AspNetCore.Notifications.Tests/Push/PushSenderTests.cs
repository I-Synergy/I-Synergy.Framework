using ISynergy.Framework.AspNetCore.Notifications.Push;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using System.Net;
using System.Net.Http.Headers;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Push;

[TestClass]
public class PushSenderTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero));

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(HttpStatusCode.ServiceUnavailable)]
    [DataRow(HttpStatusCode.TooManyRequests)]
    public async Task TemporaryRefusal_IsTriedAgainAfterAPause(HttpStatusCode refusal)
    {
        var (answer, attempts) = await SendAsync(attempt => new HttpResponseMessage(attempt == 1 ? refusal : HttpStatusCode.OK));

        Assert.AreEqual(HttpStatusCode.OK, answer!.StatusCode);
        Assert.HasCount(2, attempts);
        Assert.AreEqual(TimeSpan.FromSeconds(1), attempts[1] - attempts[0]);
    }

    [TestMethod]
    public async Task TemporaryRefusal_ThatStays_IsReturnedAfterTheLastAttempt()
    {
        var (answer, attempts) = await SendAsync(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        Assert.AreEqual(HttpStatusCode.InternalServerError, answer!.StatusCode);
        Assert.HasCount(3, attempts);
    }

    [TestMethod]
    public async Task DefiniteRefusal_IsNotTriedAgain()
    {
        var (answer, attempts) = await SendAsync(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        Assert.AreEqual(HttpStatusCode.Forbidden, answer!.StatusCode);
        Assert.HasCount(1, attempts);
    }

    [TestMethod]
    [DataRow(7, 7)]
    [DataRow(3600, 30)]
    public async Task PauseThatTheServiceAsksFor_IsKeptUpToALimit(int asked, int expected)
    {
        var (_, attempts) = await SendAsync(attempt => Refuse(attempt, new RetryConditionHeaderValue(TimeSpan.FromSeconds(asked))));

        Assert.AreEqual(TimeSpan.FromSeconds(expected), attempts[1] - attempts[0]);
    }

    [TestMethod]
    [DataRow(5, 5)]
    [DataRow(-60, 0)]
    public async Task MomentThatTheServiceNames_IsAwaitedUnlessItHasPassed(int asked, int expected)
    {
        var moment = _clock.GetUtcNow().AddSeconds(asked);
        var (_, attempts) = await SendAsync(attempt => Refuse(attempt, new RetryConditionHeaderValue(moment)));

        Assert.AreEqual(TimeSpan.FromSeconds(expected), attempts[1] - attempts[0]);
    }

    [TestMethod]
    public async Task ServiceThatCannotBeReached_GivesNoAnswerAfterTheLastAttempt()
    {
        var (answer, attempts) = await SendAsync(attempt => throw (attempt == 1 ? new TaskCanceledException("Too slow.") : new HttpRequestException("No network.")));

        Assert.IsNull(answer);
        Assert.HasCount(3, attempts);
    }

    [TestMethod]
    public async Task Cancellation_StopsWithoutANextAttempt()
    {
        using var cancellation = new CancellationTokenSource();
        var attempts = 0;
        using var handler = new Handler(_ =>
        {
            attempts++;
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });
        var sender = new PushSender(new Factory(handler), _clock, NullLogger<PushSender>.Instance);

        await Assert.ThrowsAsync<OperationCanceledException>(() => sender.SendAsync(CreateRequest, cancellation.Token));
        Assert.AreEqual(1, attempts);
    }

    private static HttpRequestMessage CreateRequest() => new(HttpMethod.Post, "https://push.example.com/1");

    private static HttpResponseMessage Refuse(int attempt, RetryConditionHeaderValue pause)
    {
        if (attempt > 1)
            return new HttpResponseMessage(HttpStatusCode.OK);

        var answer = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        answer.Headers.RetryAfter = pause;
        return answer;
    }

    /// <summary>Sends one request and moves the clock on a second at a time, until there is an answer.</summary>
    private async Task<(HttpResponseMessage? Answer, List<DateTimeOffset> Attempts)> SendAsync(Func<int, HttpResponseMessage> answer)
    {
        List<DateTimeOffset> attempts = [];
        using var handler = new Handler(_ =>
        {
            attempts.Add(_clock.GetUtcNow());
            return answer(attempts.Count);
        });

        var sending = new PushSender(new Factory(handler), _clock, NullLogger<PushSender>.Instance).SendAsync(CreateRequest, TestContext.CancellationToken);

        // Everything up to the pause runs at once, because the handler answers at once.
        while (!sending.IsCompleted)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(20, TestContext.CancellationToken);
        }

        return (await sending, attempts);
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                return Task.FromResult(answer(request));
            }
            catch (Exception exception)
            {
                return Task.FromException<HttpResponseMessage>(exception);
            }
        }
    }
}
