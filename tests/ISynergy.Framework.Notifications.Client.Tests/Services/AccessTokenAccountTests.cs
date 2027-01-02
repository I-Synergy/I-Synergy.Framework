using ISynergy.Framework.Notifications.Client.Services;
using System.Buffers.Text;
using System.Text;

namespace ISynergy.Framework.Notifications.Client.Tests.Services;

[TestClass]
public class AccessTokenAccountTests
{
    [TestMethod]
    public void Read_Jwt_GetsTheSubject() =>
        Assert.AreEqual("42", AccessTokenAccount.Read($"e30.{Base64Url.EncodeToString(Encoding.UTF8.GetBytes("""{"sub":"42"}"""))}.signature"));

    [TestMethod]
    public void Read_NoToken_IsNobody() => Assert.IsNull(AccessTokenAccount.Read(null));

    [TestMethod]
    [DataRow("opaque")]
    [DataRow("a.!!!.c")]
    [DataRow("a.e30.c")]
    public void Read_UnreadableToken_IsStillSomebody(string accessToken) => Assert.IsNotNull(AccessTokenAccount.Read(accessToken));
}
