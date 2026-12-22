using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Verifies the Authenticode signature of a file with the Windows trust provider (<c>WinVerifyTrust</c>).
/// </summary>
internal static partial class AuthenticodeSignature
{
    private const uint UiNone = 2;
    private const uint RevokeWholeChain = 1;
    private const uint ChoiceFile = 1;
    private const uint StateActionVerify = 1;
    private const uint StateActionClose = 2;
    private const uint RevocationCheckChainExcludeRoot = 0x80;

    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    /// <summary>
    /// Returns the common name and subject of the signer when the signature of the file is valid and chains to a
    /// trusted root; otherwise <c>null</c>.
    /// </summary>
    public static IReadOnlyCollection<string>? GetTrustedSignerNames(string path)
    {
        var filePath = Marshal.StringToHGlobalUni(path);
        var fileInfo = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());

        try
        {
            Marshal.StructureToPtr(
                new WinTrustFileInfo { StructSize = (uint)Marshal.SizeOf<WinTrustFileInfo>(), FilePath = filePath },
                fileInfo,
                false);

            var data = new WinTrustData
            {
                StructSize = (uint)Marshal.SizeOf<WinTrustData>(),
                UiChoice = UiNone,
                RevocationChecks = RevokeWholeChain,
                UnionChoice = ChoiceFile,
                File = fileInfo,
                StateAction = StateActionVerify,
                ProviderFlags = RevocationCheckChainExcludeRoot
            };

            var action = GenericVerifyV2;
            var noWindow = new IntPtr(-1);
            var status = WinVerifyTrust(noWindow, ref action, ref data);

            try
            {
                return status == 0 ? ReadSignerNames(data.StateData) : null;
            }
            finally
            {
                data.StateAction = StateActionClose;
                _ = WinVerifyTrust(noWindow, ref action, ref data);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(fileInfo);
            Marshal.FreeHGlobal(filePath);
        }
    }

    // Reads the certificate from the verification state, so that it is the signer that was just verified.
    private static string[]? ReadSignerNames(IntPtr stateData)
    {
        var providerData = WTHelperProvDataFromStateData(stateData);
        if (providerData == IntPtr.Zero)
            return null;

        var signer = WTHelperGetProvSignerFromChain(providerData, 0, 0, 0);
        if (signer == IntPtr.Zero)
            return null;

        var providerCertificate = WTHelperGetProvCertFromChain(signer, 0);
        if (providerCertificate == IntPtr.Zero)
            return null;

        // CRYPT_PROVIDER_CERT starts with a DWORD size followed by the certificate context pointer.
        var context = Marshal.ReadIntPtr(providerCertificate, IntPtr.Size);
        if (context == IntPtr.Zero)
            return null;

        using var certificate = new X509Certificate2(context);

        return [certificate.GetNameInfo(X509NameType.SimpleName, false), certificate.Subject];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustFileInfo
    {
        public uint StructSize;
        public IntPtr FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint StructSize;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr File;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int WinVerifyTrust(IntPtr window, ref Guid action, ref WinTrustData data);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr WTHelperProvDataFromStateData(IntPtr stateData);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr WTHelperGetProvSignerFromChain(IntPtr providerData, uint signerIndex, int counterSigner, uint counterSignerIndex);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr WTHelperGetProvCertFromChain(IntPtr signer, uint certificateIndex);
}
