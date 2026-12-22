using ISynergy.Framework.UI.Services;
using System.IO;
using System.Security.Cryptography;

namespace ISynergy.Framework.UI.WPF.Services;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class UpdatePackageVerificationTests
{
    private static readonly byte[] Content = [1, 2, 3, 4];

    private string _path = string.Empty;

    [TestInitialize]
    public void Initialize()
    {
        _path = Path.Combine(Path.GetTempPath(), "isynergy-update-" + Guid.NewGuid().ToString("N"));
        File.WriteAllBytes(_path, Content);
    }

    [TestCleanup]
    public void Cleanup() => File.Delete(_path);

    private static IReadOnlyCollection<string>? Unsigned(string path) => null;

    private static IReadOnlyCollection<string>? Signed(string path) => ["Contoso", "CN=Contoso, O=Contoso"];

    [TestMethod]
    public void Verify_NothingConfigured_Throws()
    {
        Assert.ThrowsExactly<InvalidOperationException>(
            () => UpdatePackageVerification.Verify(_path, null, " ", false, Signed));
    }

    [TestMethod]
    public void Verify_NothingConfiguredButUnverifiedAllowed_Succeeds()
    {
        UpdatePackageVerification.Verify(_path, null, null, true, Unsigned);
    }

    [TestMethod]
    public void Verify_MatchingHash_Succeeds()
    {
        UpdatePackageVerification.Verify(_path, SHA256.HashData(Content), null, false, Unsigned);
    }

    [TestMethod]
    public void Verify_DifferentHash_ThrowsEvenWhenUnverifiedAllowed()
    {
        Assert.ThrowsExactly<InvalidOperationException>(
            () => UpdatePackageVerification.Verify(_path, new byte[32], null, true, Signed));
    }

    [TestMethod]
    [DataRow("contoso")]
    [DataRow("CN=Contoso, O=Contoso")]
    public void Verify_TrustedSignatureFromExpectedPublisher_Succeeds(string publisher)
    {
        UpdatePackageVerification.Verify(_path, null, publisher, false, Signed);
    }

    [TestMethod]
    public void Verify_OtherPublisher_Throws()
    {
        Assert.ThrowsExactly<InvalidOperationException>(
            () => UpdatePackageVerification.Verify(_path, null, "Fabrikam", false, Signed));
    }

    [TestMethod]
    public void Verify_NoTrustedSignature_ThrowsEvenWhenHashMatches()
    {
        Assert.ThrowsExactly<InvalidOperationException>(
            () => UpdatePackageVerification.Verify(_path, SHA256.HashData(Content), "Contoso", false, Unsigned));
    }
}
