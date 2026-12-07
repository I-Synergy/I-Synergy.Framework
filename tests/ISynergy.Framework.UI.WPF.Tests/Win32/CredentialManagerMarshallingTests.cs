using ISynergy.Framework.UI.Enumerations;
using ISynergy.Framework.UI.Models;
using ISynergy.Framework.UI.Win32;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace ISynergy.Framework.UI.WPF.Win32;

/// <summary>
/// Exercises the CredentialManager marshalling helpers against in-memory native buffers only.
/// CredRead, CredWrite, CredDelete and CredEnumerate are never called, so the Windows credential store is not touched.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("Reflects over private nested native structures of CredentialManager.")]
[RequiresDynamicCode("Marshals private nested native structures of CredentialManager through reflection.")]
[OSCondition(OperatingSystems.Windows)]
public class CredentialManagerMarshallingTests
{
    private const BindingFlags AnyStatic = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const BindingFlags AnyInstance = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    private static Type NativeCredentialType =>
        typeof(CredentialManager).GetNestedType("NativeCredential", BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("NativeCredential nested type not found.");

    private static Type CriticalHandleType =>
        typeof(CredentialManager).GetNestedType("CriticalCredentialHandle", BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("CriticalCredentialHandle nested type not found.");

    [TestMethod]
    public void NativeCredential_SizeAndOffsets_MatchWin32CredentialLayout()
    {
        var type = NativeCredentialType;
        var is64Bit = IntPtr.Size == 8;

        Assert.AreEqual(is64Bit ? 80 : 52, Marshal.SizeOf(type));
        Assert.AreEqual(is64Bit ? 40 : 28, Marshal.OffsetOf(type, "CredentialBlob").ToInt32());
        Assert.AreEqual(is64Bit ? 72 : 48, Marshal.OffsetOf(type, "UserName").ToInt32());
    }

    [TestMethod]
    public void ReadCredential_InMemoryNativeCredential_ReturnsDecodedCredential()
    {
        const string resource = "ISynergy.Framework.Tests.Marshalling.Resource";
        const string username = "marshalling-user";
        const string password = "p@ss-ünïcode-123";
        var allocations = new List<IntPtr>();

        try
        {
            var native = CreateNativeCredential(resource, username, password, allocations);
            var method = typeof(CredentialManager).GetMethod("ReadCredential", AnyStatic, null, [NativeCredentialType], null);
            Assert.IsNotNull(method);

            var credential = method.Invoke(null, [native]) as Credential;

            Assert.IsNotNull(credential);
            Assert.AreEqual(CredentialTypes.Generic, credential.CredentialType);
            Assert.AreEqual(resource, credential.Resource);
            Assert.AreEqual(username, credential.Username);
            Assert.AreEqual(password, credential.Password);
        }
        finally
        {
            FreeAll(allocations);
        }
    }

    [TestMethod]
    public void ReadCredential_EmptyPasswordBlob_ReturnsNull()
    {
        var allocations = new List<IntPtr>();

        try
        {
            var native = CreateNativeCredential("ISynergy.Framework.Tests.Marshalling.Empty", "user", string.Empty, allocations);
            var method = typeof(CredentialManager).GetMethod("ReadCredential", AnyStatic, null, [NativeCredentialType], null);
            Assert.IsNotNull(method);

            var credential = method.Invoke(null, [native]);

            Assert.IsNull(credential);
        }
        finally
        {
            FreeAll(allocations);
        }
    }

    [TestMethod]
    public void CriticalCredentialHandle_GetCredential_ReadsStructureFromUnmanagedPointer()
    {
        const string resource = "ISynergy.Framework.Tests.Marshalling.Handle";
        const string username = "handle-user";
        const string password = "handle-secret";
        var allocations = new List<IntPtr>();
        var handleField = typeof(CriticalHandle).GetField("handle", AnyInstance);
        Assert.IsNotNull(handleField, "CriticalHandle.handle field not found; refusing to create a handle that could call CredFree.");

        var native = CreateNativeCredential(resource, username, password, allocations);
        var structure = NativeCredentialType;
        var pointer = Marshal.AllocCoTaskMem(Marshal.SizeOf(structure));
        allocations.Add(pointer);
        Marshal.StructureToPtr(native, pointer, false);

        var handle = Activator.CreateInstance(CriticalHandleType, pointer)!;
        try
        {
            var getCredential = CriticalHandleType.GetMethod("GetCredential", AnyInstance);
            Assert.IsNotNull(getCredential);

            var credential = getCredential.Invoke(handle, null);

            Assert.AreEqual(resource, Marshal.PtrToStringUni(GetFieldValue<IntPtr>(credential, "TargetName")));
            Assert.AreEqual(username, Marshal.PtrToStringUni(GetFieldValue<IntPtr>(credential, "UserName")));
            Assert.AreEqual((uint)(Encoding.Unicode.GetByteCount(password)), GetFieldValue<uint>(credential, "CredentialBlobSize"));
        }
        finally
        {
            // Detach the pointer before disposal so ReleaseHandle never calls CredFree on memory this test owns.
            handleField.SetValue(handle, IntPtr.Zero);
            ((IDisposable)handle).Dispose();
            FreeAll(allocations);
        }
    }

    [TestMethod]
    public void BinaryConverter_NativeCredential_RoundTripsThroughByteArray()
    {
        const string resource = "ISynergy.Framework.Tests.Marshalling.RoundTrip";
        var allocations = new List<IntPtr>();

        try
        {
            var native = CreateNativeCredential(resource, "round-user", "round-secret", allocations);
            var toByteArray = typeof(ISynergy.Framework.UI.Converters.BinaryConverter).GetMethod("ToByteArray", AnyStatic)!.MakeGenericMethod(NativeCredentialType);
            var fromByteArray = typeof(ISynergy.Framework.UI.Converters.BinaryConverter).GetMethod("FromByteArray", AnyStatic)!.MakeGenericMethod(NativeCredentialType);

            var bytes = (byte[])toByteArray.Invoke(null, [native])!;
            var restored = fromByteArray.Invoke(null, [bytes])!;

            Assert.HasCount(Marshal.SizeOf(NativeCredentialType), bytes);
            Assert.AreEqual(resource, Marshal.PtrToStringUni(GetFieldValue<IntPtr>(restored, "TargetName")));
        }
        finally
        {
            FreeAll(allocations);
        }
    }

    private static object CreateNativeCredential(string resource, string username, string password, List<IntPtr> allocations)
    {
        var native = Activator.CreateInstance(NativeCredentialType)!;
        var passwordBytes = Encoding.Unicode.GetBytes(password);
        var blob = Marshal.AllocCoTaskMem(Math.Max(passwordBytes.Length, 2));
        allocations.Add(blob);
        Marshal.Copy(passwordBytes, 0, blob, passwordBytes.Length);

        var targetName = Marshal.StringToCoTaskMemUni(resource);
        allocations.Add(targetName);
        var userName = Marshal.StringToCoTaskMemUni(username);
        allocations.Add(userName);

        SetFieldValue(native, "Type", CredentialTypes.Generic);
        SetFieldValue(native, "TargetName", targetName);
        SetFieldValue(native, "UserName", userName);
        SetFieldValue(native, "CredentialBlob", blob);
        SetFieldValue(native, "CredentialBlobSize", (uint)passwordBytes.Length);

        return native;
    }

    private static void SetFieldValue(object instance, string name, object value)
    {
        var field = NativeCredentialType.GetField(name, AnyInstance)
            ?? throw new InvalidOperationException($"Field {name} not found.");
        field.SetValue(instance, value);
    }

    private static T GetFieldValue<T>(object? instance, string name)
    {
        var field = instance?.GetType().GetField(name, AnyInstance)
            ?? throw new InvalidOperationException($"Field {name} not found.");
        return (T)field.GetValue(instance)!;
    }

    private static void FreeAll(List<IntPtr> allocations)
    {
        foreach (var allocation in allocations)
        {
            Marshal.FreeCoTaskMem(allocation);
        }

        allocations.Clear();
    }
}
