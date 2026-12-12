using ISynergy.Framework.UI.Extensions;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace ISynergy.Framework.UI.Extensions;

// The sample registers its views, windows and view models explicitly so that they survive trimming. This test fails
// when a sample view, window or view model is added without being registered: scanning finds it, the explicit list
// does not, and the trimmed app would then fail at run time.
//
// The sample is an unpackaged WinUI application. Running any of its code in this test host starts the Windows App SDK
// auto-initializer of the sample's module, which needs the packaged runtime and fails here. Scanning only reads
// metadata and works, so the explicit list is read from the IL of RegisterSampleTypes instead of being executed.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class SampleRegistrationParityTests
{
    private const string RegistrationClass = "Sample.Extensions.SampleServiceCollectionExtensions";
    private const string RegistrationMethod = "RegisterSampleTypes";

    private const byte Nop = 0x00;
    private const byte LdArg0 = 0x02;
    private const byte LdLoc0 = 0x06;
    private const byte StLoc0 = 0x0A;
    private const byte BrS = 0x2B;
    private const byte Ret = 0x2A;
    private const byte Call = 0x28;
    private const byte LdToken = 0xD0;

    private static Assembly _sample = null!;

    // The sample is loaded from the file next to the test, because the test host cannot resolve it by name.
    [ClassInitialize]
    [RequiresUnreferencedCode("Assembly scanning is the reference these tests compare against; it runs on the JIT only.")]
    public static void LoadSample(TestContext _) =>
        _sample = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Sample.dll"));

    [TestMethod]
    [RequiresUnreferencedCode("Assembly scanning is the reference these tests compare against; it runs on the JIT only.")]
    public void RegisterSampleTypes_MatchesAssemblyScanning()
    {
        var assemblies = new[] { _sample };

        var scanned = assemblies.ToViewTypes()
            .Concat(assemblies.ToWindowTypes())
            .Concat(assemblies.ToViewModelTypes())
            .Distinct()
            .ToList();

        var registered = RegisteredTypes(_sample).Distinct().ToList();

        var missing = scanned.Except(registered).Select(t => $"not registered: {t.FullName}");
        var extra = registered.Except(scanned).Select(t => $"registered but not scanned: {t.FullName}");

        Assert.IsNotEmpty(scanned, "Scanning found no sample types; the assembly is wrong.");
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, missing.Concat(extra)));
    }

    /// <summary>
    /// The types that <c>RegisterSampleTypes</c> names. Each <c>typeof(T)</c> compiles to <c>ldtoken T</c>, so the
    /// tokens are resolved from the method body. The reader accepts only the opcodes that this method uses and fails
    /// on anything else, so a change to the method cannot silently weaken the check.
    /// </summary>
    [RequiresUnreferencedCode("Assembly scanning is the reference these tests compare against; it runs on the JIT only.")]
    private static List<Type> RegisteredTypes(Assembly sample)
    {
        var method = sample.GetType(RegistrationClass, throwOnError: true)!
            .GetMethod(RegistrationMethod, BindingFlags.Public | BindingFlags.Static)
            ?? throw new InvalidOperationException($"{RegistrationClass}.{RegistrationMethod} not found.");

        var il = method.GetMethodBody()?.GetILAsByteArray()
            ?? throw new InvalidOperationException($"{RegistrationMethod} has no body.");

        var types = new List<Type>();

        for (var offset = 0; offset < il.Length;)
        {
            var opcode = il[offset];

            switch (opcode)
            {
                case LdToken:
                    types.Add(sample.ManifestModule.ResolveType(BitConverter.ToInt32(il, offset + 1)));
                    offset += 5;
                    break;
                case Call:
                    offset += 5;
                    break;
                case LdArg0:
                case LdLoc0:
                case StLoc0:
                case Ret:
                case Nop:
                    offset += 1;
                    break;
                case BrS: // Debug builds branch from the body to the return: one-byte operand
                    offset += 2;
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Unexpected IL opcode 0x{opcode:X2} at offset {offset} in {RegistrationMethod}; extend the reader.");
            }
        }

        return types;
    }
}
