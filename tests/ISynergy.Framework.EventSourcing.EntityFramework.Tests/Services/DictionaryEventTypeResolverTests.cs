using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

[TestClass]
public class DictionaryEventTypeResolverTests
{
    [TestMethod]
    public void GetTypeName_RegisteredType_ReturnsTheRegisteredKey()
    {
        var resolver = new DictionaryEventTypeResolver(new Dictionary<string, Type>
        {
            [nameof(OrderPlaced)] = typeof(OrderPlaced),
        });

        Assert.AreEqual(nameof(OrderPlaced), resolver.GetTypeName(typeof(OrderPlaced)));
    }

    [TestMethod]
    public void GetTypeName_UnregisteredType_Throws()
    {
        var resolver = new DictionaryEventTypeResolver(new Dictionary<string, Type>
        {
            [nameof(OrderPlaced)] = typeof(OrderPlaced),
        });

        Assert.ThrowsExactly<InvalidOperationException>(() => resolver.GetTypeName(typeof(OrderShipped)));
    }

    [TestMethod]
    public void Resolve_ReadAliasAndWriteName_BothReturnTheType()
    {
        var resolver = new DictionaryEventTypeResolver(
            new Dictionary<string, Type>
            {
                [typeof(OrderPlaced).FullName!] = typeof(OrderPlaced),
                [nameof(OrderPlaced)] = typeof(OrderPlaced),
            },
            new Dictionary<Type, string> { [typeof(OrderPlaced)] = typeof(OrderPlaced).FullName! });

        Assert.AreEqual(typeof(OrderPlaced), resolver.Resolve(typeof(OrderPlaced).FullName!));
        Assert.AreEqual(typeof(OrderPlaced), resolver.Resolve(nameof(OrderPlaced)));
    }

    [TestMethod]
    public void GetTypeNames_ReadAlias_ListsWriteNameFirstThenAliases()
    {
        var resolver = new DictionaryEventTypeResolver(
            new Dictionary<string, Type>
            {
                [typeof(OrderPlaced).FullName!] = typeof(OrderPlaced),
                [nameof(OrderPlaced)] = typeof(OrderPlaced),
            },
            new Dictionary<Type, string> { [typeof(OrderPlaced)] = typeof(OrderPlaced).FullName! });

        CollectionAssert.AreEqual(
            new[] { typeof(OrderPlaced).FullName!, nameof(OrderPlaced) },
            resolver.GetTypeNames(typeof(OrderPlaced)).ToArray());
    }

    [TestMethod]
    public void Constructor_WriteNameThatIsNotAReadNameOfTheType_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new DictionaryEventTypeResolver(
            new Dictionary<string, Type>(),
            new Dictionary<Type, string> { [typeof(OrderPlaced)] = nameof(OrderPlaced) }));
    }

    [TestMethod]
    public void Constructor_TypeRegisteredUnderTwoKeys_ThrowsWithoutExplicitWriteNames()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new DictionaryEventTypeResolver(new Dictionary<string, Type>
        {
            ["First"] = typeof(OrderPlaced),
            ["Second"] = typeof(OrderPlaced),
        }));
    }
}
