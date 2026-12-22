using ISynergy.Framework.UI.Services;
using System.IO;

namespace ISynergy.Framework.UI.WPF.Services;

/// <summary>
/// Runs the Windows trust check against a signed file of the .NET runtime and against an unsigned file.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class AuthenticodeSignatureTests
{
    [TestMethod]
    public void GetTrustedSignerNames_SignedRuntimeAssembly_ReturnsTheSigner()
    {
        var names = AuthenticodeSignature.GetTrustedSignerNames(typeof(object).Assembly.Location);

        Assert.IsNotNull(names);
        Assert.IsTrue(names.Any(name => name.Contains("Microsoft Corporation", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void GetTrustedSignerNames_UnsignedFile_ReturnsNull()
    {
        var path = Path.Combine(Path.GetTempPath(), "isynergy-unsigned-" + Guid.NewGuid().ToString("N") + ".exe");
        File.WriteAllBytes(path, [1, 2, 3, 4]);

        try
        {
            Assert.IsNull(AuthenticodeSignature.GetTrustedSignerNames(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
