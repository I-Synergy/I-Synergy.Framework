using ISynergy.Framework.AspNetCore.Notifications.Push;
using ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;
using System.Net;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Push;

[TestClass]
public class PushTokenResponseTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("""{"access_token":"token","expires_in":3600}""", 55)]
    [DataRow("""{"access_token":"token","expires_in":"86400"}""", 1435)]
    [DataRow("""{"access_token":"token"}""", 55)]
    [DataRow("""{"access_token":"token","expires_in":240}""", 2)]
    public async Task Token_IsUsedUntilShortlyBeforeItExpires(string json, int minutes)
    {
        using var response = FakePushServices.CreateJson(HttpStatusCode.OK, json);

        Assert.AreEqual(("token", TimeSpan.FromMinutes(minutes)), await PushTokenResponse.ReadAsync(response, "Google", TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow(200, "{}")]
    [DataRow(200, "null")]
    [DataRow(200, """{"access_token":""}""")]
    [DataRow(200, """{"access_token":12}""")]
    [DataRow(200, "[]")]
    [DataRow(200, "not json")]
    [DataRow(401, """{"error":"the secret that was sent"}""")]
    public async Task AnswerWithoutAToken_FailsWithoutRepeatingTheAnswer(int status, string json)
    {
        using var response = FakePushServices.CreateJson((HttpStatusCode)status, json);

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => PushTokenResponse.ReadAsync(response, "Google", TestContext.CancellationToken));

        Assert.StartsWith("Google", exception.Message);
        Assert.DoesNotContain("the secret that was sent", exception.Message);
    }

    [TestMethod]
    public async Task NoAnswer_Fails() =>
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => PushTokenResponse.ReadAsync(null, "Google", TestContext.CancellationToken));
}
