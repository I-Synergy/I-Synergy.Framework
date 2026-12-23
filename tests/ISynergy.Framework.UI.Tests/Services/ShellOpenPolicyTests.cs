using System.IO;

namespace ISynergy.Framework.UI.Services;

[TestClass]
public class ShellOpenPolicyTests
{
    [TestMethod]
    [DataRow("setup.exe")]
    [DataRow("run.bat")]
    [DataRow("run.CMD")]
    [DataRow("script.ps1")]
    [DataRow("macro.vbs")]
    [DataRow("installer.msi")]
    [DataRow("shortcut.lnk")]
    [DataRow("page.hta")]
    [DataRow("library.dll")]
    [DataRow("app.jar")]
    [DataRow("tweak.reg")]
    [DataRow("link.url")]
    public void IsShellOpenAllowed_BlockedByDefault_ReturnsFalse(string fileName)
    {
        var policy = new ShellOpenPolicy();

        Assert.IsFalse(policy.IsShellOpenAllowed(Path.Combine("C:\\Downloads", fileName)));
    }

    // Bare file names, so that the result depends on the extension on every platform.
    [TestMethod]
    [DataRow("tool.py")]
    [DataRow("setup.appinstaller")]
    [DataRow("panel.settingcontent-ms")]
    [DataRow("disk.iso")]
    [DataRow("disk.vhdx")]
    [DataRow("letter.docm")]
    [DataRow("book.XLSM")]
    [DataRow("page.html")]
    [DataRow("image.svg")]
    [DataRow("run.command")]
    [DataRow("launcher.desktop")]
    public void IsShellOpenAllowed_ActiveContentTypes_ReturnsFalse(string fileName)
    {
        Assert.IsFalse(new ShellOpenPolicy().IsShellOpenAllowed(fileName));
    }

    [TestMethod]
    [DataRow("report.pdf")]
    [DataRow("photo.jpg")]
    [DataRow("notes.docx")]
    [DataRow("data.txt")]
    public void IsShellOpenAllowed_DocumentTypes_ReturnsTrue(string fileName)
    {
        var policy = new ShellOpenPolicy();

        Assert.IsTrue(policy.IsShellOpenAllowed(Path.Combine("C:\\Downloads", fileName)));
    }

    [TestMethod]
    public void IsShellOpenAllowed_TrailingDotOrSpace_IsStillBlocked()
    {
        var policy = new ShellOpenPolicy();

        Assert.IsFalse(policy.IsShellOpenAllowed("C:\\Downloads\\setup.exe."));
        Assert.IsFalse(policy.IsShellOpenAllowed("C:\\Downloads\\setup.exe "));
    }

    [TestMethod]
    public void IsShellOpenAllowed_AlternateDataStream_IsBlocked()
    {
        var policy = new ShellOpenPolicy();

        Assert.IsFalse(policy.IsShellOpenAllowed("C:\\Downloads\\setup.exe:readme.txt"));
    }

    [TestMethod]
    public void IsShellOpenAllowed_ExtensionWithoutDot_IsBlocked()
    {
        var policy = new ShellOpenPolicy(additionalBlockedExtensions: ["xyz"], allowedExtensions: null);

        Assert.IsFalse(policy.IsShellOpenAllowed("C:\\Downloads\\file.XYZ"));
    }

    [TestMethod]
    public void IsShellOpenAllowed_NoExtension_ReturnsTrue()
    {
        var policy = new ShellOpenPolicy();

        Assert.IsTrue(policy.IsShellOpenAllowed("C:\\Downloads\\README"));
    }

    [TestMethod]
    public void IsShellOpenAllowed_AdditionalBlockedExtension_IsBlocked()
    {
        var policy = new ShellOpenPolicy(additionalBlockedExtensions: [".csv"], allowedExtensions: null);

        Assert.IsFalse(policy.IsShellOpenAllowed("C:\\Downloads\\book.csv"));
        Assert.IsTrue(new ShellOpenPolicy().IsShellOpenAllowed("C:\\Downloads\\book.csv"));
    }

    [TestMethod]
    public void IsShellOpenAllowed_ExplicitlyAllowedExecutable_ReturnsTrue()
    {
        var policy = new ShellOpenPolicy(additionalBlockedExtensions: null, allowedExtensions: [".msi"]);

        Assert.IsTrue(policy.IsShellOpenAllowed("C:\\Downloads\\installer.msi"));
        Assert.IsFalse(policy.IsShellOpenAllowed("C:\\Downloads\\setup.exe"));
    }

    [TestMethod]
    public void Constructor_AllowedExtensionWithoutDot_OverridesBlocklist()
    {
        var policy = new ShellOpenPolicy(null, ["EXE"]);

        Assert.IsTrue(policy.IsShellOpenAllowed("C:\\Downloads\\tool.exe"));
        Assert.Contains(".exe", policy.AllowedExtensions);
        Assert.DoesNotContain(".exe", policy.BlockedExtensions);
    }

    [TestMethod]
    public void IsShellOpenAllowed_NullOrWhiteSpacePath_Throws()
    {
        var policy = new ShellOpenPolicy();

        Assert.ThrowsExactly<ArgumentException>(() => policy.IsShellOpenAllowed(" "));
    }

    [TestMethod]
    public void GetSafeFileName_DirectoryTraversal_ReturnsLastSegment()
    {
        Assert.AreEqual("evil.exe", ShellOpenPolicy.GetSafeFileName("..\\..\\evil.exe"));
        Assert.AreEqual("evil.exe", ShellOpenPolicy.GetSafeFileName("../../evil.exe"));
        Assert.AreEqual("evil.exe", ShellOpenPolicy.GetSafeFileName("C:\\Windows\\evil.exe"));
    }

    [TestMethod]
    public void GetSafeFileName_InvalidCharacters_AreReplaced()
    {
        Assert.AreEqual("a_b.txt", ShellOpenPolicy.GetSafeFileName("a:b.txt"));
    }

    [TestMethod]
    public void GetSafeFileName_EmptyInput_ReturnsEmpty()
    {
        Assert.AreEqual(string.Empty, ShellOpenPolicy.GetSafeFileName(".."));
        Assert.AreEqual(string.Empty, ShellOpenPolicy.GetSafeFileName(string.Empty));
    }

    [TestMethod]
    public void Default_IsReplaceable()
    {
        var original = ShellOpenPolicy.Default;
        try
        {
            var custom = new ShellOpenPolicy(null, [".exe"]);
            ShellOpenPolicy.Default = custom;

            Assert.AreSame(custom, ShellOpenPolicy.Default);
        }
        finally
        {
            ShellOpenPolicy.Default = original;
        }
    }
}
