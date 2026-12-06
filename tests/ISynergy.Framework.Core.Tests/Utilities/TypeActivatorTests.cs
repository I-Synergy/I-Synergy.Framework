using ISynergy.Framework.Core.Utilities;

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
        var first = TypeActivator.CreateInstance(typeof(WithDefaultConstructor));
        var second = TypeActivator.CreateInstance(typeof(WithDefaultConstructor));

        Assert.IsInstanceOfType<WithDefaultConstructor>(first);
        Assert.AreEqual("created", ((WithDefaultConstructor)first).Value);
        Assert.AreNotSame(first, second);
    }

    [TestMethod]
    public void CreateInstance_String_ReturnsEmptyString()
    {
        Assert.AreEqual(string.Empty, TypeActivator.CreateInstance(typeof(string)));
    }

    [TestMethod]
    public void CreateInstance_Struct_ReturnsDefaultValue()
    {
        var result = TypeActivator.CreateInstance(typeof(CounterStruct));

        Assert.AreEqual(default(CounterStruct), result);
    }

    [TestMethod]
    public void CreateInstance_NullableValueType_ThrowsArgumentException()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => TypeActivator.CreateInstance(typeof(int?)));

        StringAssert.Contains(exception.Message, "Unable to instantiate type");
    }

    [TestMethod]
    public void CreateInstance_TypeWithoutDefaultConstructor_ThrowsMissingMethodException()
    {
        Assert.ThrowsExactly<MissingMethodException>(() => TypeActivator.CreateInstance(typeof(WithoutDefaultConstructor)));
    }

    [TestMethod]
    public void CreateInstance_Generic_ReturnsTypedInstance()
    {
        var result = TypeActivator.CreateInstance<WithDefaultConstructor>();

        Assert.AreEqual("created", result.Value);
    }

    [TestMethod]
    public void CreateInstance_AssemblyQualifiedName_ReturnsInstanceOfThatType()
    {
        var name = typeof(WithDefaultConstructor).AssemblyQualifiedName!;

        var result = TypeActivator.CreateInstance(name);

        Assert.IsInstanceOfType<WithDefaultConstructor>(result);
    }

    [TestMethod]
    public void CreateInstance_UnknownAssemblyQualifiedName_ThrowsArgumentException()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => TypeActivator.CreateInstance("No.Such.Type, NoSuchAssembly"));

        StringAssert.Contains(exception.Message, "No.Such.Type");
    }
}
