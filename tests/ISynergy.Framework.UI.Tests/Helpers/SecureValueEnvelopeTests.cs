namespace ISynergy.Framework.UI.Helpers;

[TestClass]
public class SecureValueEnvelopeTests
{
    private static byte[] Iv() => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];

    private static byte[] CipherTextWithTag() => [0x10, 0x20, 0x30, 0x40, 0x50, 0x60, 0x70, 0x80, 0x90, 0xA0, 0xB0, 0xC0, 0xD0, 0xE0, 0xF0, 0x01, 0x11, 0x22, 0x33, 0x44];

    [TestMethod]
    public void Seal_WritesVersionPrefix()
    {
        var sealed_ = SecureValueEnvelope.Seal(Iv(), CipherTextWithTag());

        Assert.StartsWith("v1:", sealed_, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Seal_ThenTryOpen_RoundTripsIvAndCipherText()
    {
        var sealed_ = SecureValueEnvelope.Seal(Iv(), CipherTextWithTag());

        var opened = SecureValueEnvelope.TryOpen(sealed_, out var iv, out var cipherText);

        Assert.IsTrue(opened);
        CollectionAssert.AreEqual(Iv(), iv);
        CollectionAssert.AreEqual(CipherTextWithTag(), cipherText);
    }

    [TestMethod]
    public void Seal_ProducesIvFirstThenCipherTextInBase64()
    {
        var sealed_ = SecureValueEnvelope.Seal(Iv(), CipherTextWithTag());

        var payload = Convert.FromBase64String(sealed_["v1:".Length..]);

        CollectionAssert.AreEqual(Iv(), payload.AsSpan(0, 12).ToArray());
        CollectionAssert.AreEqual(CipherTextWithTag(), payload.AsSpan(12).ToArray());
    }

    [TestMethod]
    public void Seal_WithWrongIvLength_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            SecureValueEnvelope.Seal(new byte[11], CipherTextWithTag()));
    }

    [TestMethod]
    public void Seal_WithCipherTextShorterThanTag_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            SecureValueEnvelope.Seal(Iv(), new byte[15]));
    }

    [TestMethod]
    public void Seal_WithNullArguments_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => SecureValueEnvelope.Seal(null!, CipherTextWithTag()));
        Assert.ThrowsExactly<ArgumentNullException>(() => SecureValueEnvelope.Seal(Iv(), null!));
    }

    [TestMethod]
    public void IsEnvelope_ReturnsTrue_ForPrefixedValue()
    {
        Assert.IsTrue(SecureValueEnvelope.IsEnvelope("v1:AAAA"));
    }

    [TestMethod]
    public void IsEnvelope_ReturnsFalse_ForLegacyPlaintext()
    {
        // A JWT, an ISO-8601 expiry and an environment name are all legacy plaintext shapes.
        Assert.IsFalse(SecureValueEnvelope.IsEnvelope("eyJhbGciOiJIUzI1NiJ9.e30.signature"));
        Assert.IsFalse(SecureValueEnvelope.IsEnvelope("2026-12-17T10:00:00.0000000+00:00"));
        Assert.IsFalse(SecureValueEnvelope.IsEnvelope("Production"));
    }

    [TestMethod]
    public void IsEnvelope_IsCaseSensitive()
    {
        Assert.IsFalse(SecureValueEnvelope.IsEnvelope("V1:AAAA"));
    }

    [TestMethod]
    public void TryOpen_ReturnsFalse_ForLegacyPlaintext()
    {
        var opened = SecureValueEnvelope.TryOpen("eyJhbGciOiJIUzI1NiJ9.e30.signature", out var iv, out var cipherText);

        Assert.IsFalse(opened);
        Assert.AreEqual(0, iv.Length);
        Assert.AreEqual(0, cipherText.Length);
    }

    [TestMethod]
    public void TryOpen_ReturnsFalse_ForInvalidBase64()
    {
        Assert.IsFalse(SecureValueEnvelope.TryOpen("v1:not*base64!", out _, out _));
    }

    [TestMethod]
    public void TryOpen_ReturnsFalse_WhenPayloadCannotHoldIvAndTag()
    {
        // 27 bytes: one byte short of IV (12) + tag (16).
        var shortPayload = "v1:" + Convert.ToBase64String(new byte[27]);

        Assert.IsFalse(SecureValueEnvelope.TryOpen(shortPayload, out _, out _));
    }

    [TestMethod]
    public void TryOpen_ReturnsFalse_ForEmptyPayload()
    {
        Assert.IsFalse(SecureValueEnvelope.TryOpen("v1:", out _, out _));
    }

    [TestMethod]
    public void TryOpen_AcceptsMinimumLengthPayload()
    {
        // Exactly IV (12) + tag (16) with an empty plaintext.
        var minimum = "v1:" + Convert.ToBase64String(new byte[28]);

        var opened = SecureValueEnvelope.TryOpen(minimum, out var iv, out var cipherText);

        Assert.IsTrue(opened);
        Assert.AreEqual(12, iv.Length);
        Assert.AreEqual(16, cipherText.Length);
    }

    [TestMethod]
    public void TryOpen_RoundTripsForAnyLengthSeal()
    {
        // Exercises the Base64 buffer sizing across padding boundaries (payload lengths mod 3).
        for (var length = 16; length < 80; length++)
        {
            var cipherText = new byte[length];
            for (var i = 0; i < length; i++)
                cipherText[i] = (byte)(i * 7);

            var sealed_ = SecureValueEnvelope.Seal(Iv(), cipherText);

            Assert.IsTrue(SecureValueEnvelope.TryOpen(sealed_, out var iv, out var opened), $"length {length}");
            CollectionAssert.AreEqual(Iv(), iv);
            CollectionAssert.AreEqual(cipherText, opened);
        }
    }
}
