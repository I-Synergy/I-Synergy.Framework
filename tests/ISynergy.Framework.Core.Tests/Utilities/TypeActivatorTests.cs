using ISynergy.Framework.Core.Utilities;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Core.Tests.Utilities;

[TestClass]
public class TypeActivatorTests
{
    public sealed class WithDefaultConstructor
    {
        public string Value { get; } = "created";
    }

    public sealed class WithoutDefaultConstructor
    {
        public WithoutDefaultConstructor(int required) => Required = required;

        public int Required { get; }
    }

    public struct CounterStruct
    {
        public int Count;
    }

    [TestMethod]
    public void CreateInstance_TypeWithDefaultConstructor_ReturnsNewInstance()
    {
        var first = TypeActivator.CreateInstance<WithDefaultConstructor>();
        var second = TypeActivator.CreateInstance<WithDefaultConstructor>();

        Assert.AreEqual("created", first.Value);
        Assert.AreNotSame(first, second);
    }

    [TestMethod]
    public void CreateInstance_String_ReturnsEmptyString()
    {
        Assert.AreEqual(string.Empty, TypeActivator.CreateInstance<string>());
    }

    [TestMethod]
    public void CreateInstance_RuntimeType_ReturnsInstanceOfThatType()
    {
        var runtimeType = new WithDefaultConstructor().GetType();

        var result = TypeActivator.CreateInstance(runtimeType);

        Assert.IsInstanceOfType<WithDefaultConstructor>(result);
        Assert.AreEqual("created", ((WithDefaultConstructor)result).Value);
    }

    [TestMethod]
    public void CreateInstance_Struct_ReturnsDefaultValue()
    {
        var result = TypeActivator.CreateInstance<CounterStruct>();

        Assert.AreEqual(default(CounterStruct), result);
    }

    [TestMethod]
    public void CreateInstance_NullableValueType_ThrowsArgumentException()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => TypeActivator.CreateInstance<int?>());

        Assert.Contains("Unable to instantiate type", exception.Message);
    }

    [TestMethod]
    public void CreateInstance_TypeWithoutDefaultConstructor_ThrowsMissingMethodException()
    {
        Assert.ThrowsExactly<MissingMethodException>(() => TypeActivator.CreateInstance<WithoutDefaultConstructor>());
    }

    [TestMethod]
    public void CreateInstance_Generic_ReturnsTypedInstance()
    {
        var result = TypeActivator.CreateInstance<WithDefaultConstructor>();

        Assert.AreEqual("created", result.Value);
    }

    [TestMethod]
    [RequiresUnreferencedCode("TypeActivator.CreateInstance(string) resolves an arbitrary type by name.")]
    public void CreateInstance_AssemblyQualifiedName_ReturnsInstanceOfThatType()
    {
        var name = typeof(WithDefaultConstructor).AssemblyQualifiedName!;

        var result = TypeActivator.CreateInstance(name);

        Assert.IsInstanceOfType<WithDefaultConstructor>(result);
    }

    [TestMethod]
    [RequiresUnreferencedCode("TypeActivator.CreateInstance(string) resolves an arbitrary type by name.")]
    public void CreateInstance_UnknownAssemblyQualifiedName_ThrowsArgumentException()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => TypeActivator.CreateInstance("No.Such.Type, NoSuchAssembly"));

        Assert.Contains("No.Such.Type", exception.Message);
    }
}
