using ISynergy.Framework.AspNetCore.Notifications.Push;
using System.Buffers.Text;
using System.Security.Cryptography;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Push;

[TestClass]
public class WebPushEncryptionTests
{
    /// <summary>The example of RFC 8291, section 5.</summary>
    [TestMethod]
    public void Encrypt_GivesTheExampleOfTheStandard()
    {
        var serverKey = Decode("BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8");
        using var key = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = Decode("yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw"),
            Q = new ECPoint { X = serverKey[1..33], Y = serverKey[33..] }
        });

        var result = WebPushEncryption.Encrypt(
            "When I grow up, I want to be a watermelon"u8,
            Decode("BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4"),
            Decode("BTBZMqHH6r4Tts7J_aSIgg"),
            key,
            Decode("DGv6ra1nlYgDCS1FRnbzlw"));

        Assert.AreEqual(
            "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN",
            Base64Url.EncodeToString(result));
    }

    [TestMethod]
    public void IsPublicKey_RefusesAPointThatIsNotOnTheCurve()
    {
        var value = new byte[65];
        value[0] = 4;
        value[64] = 1;

        Assert.IsFalse(WebPushEncryption.IsPublicKey(value));
        Assert.IsFalse(WebPushEncryption.IsPublicKey([4, 1]));
    }

    private static byte[] Decode(string value) => Base64Url.DecodeFromChars(value);
}
