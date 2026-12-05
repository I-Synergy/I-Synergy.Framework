using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.Storage.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.EventSourcing.Storage.Tests.Services;

public sealed class Widget : AggregateRoot<Guid>
{
    protected override void When(IDomainEvent @event)
    {
    }
}

public abstract class AbstractGadget : AggregateRoot<Guid>
{
}

public sealed class NotAnAggregate
{
}

[TestClass]
public class AggregateFactoryTests
{
    [TestMethod]
    public void Dictionary_KnownName_InvokesTheFactoryEachTime()
    {
        var factory = new DictionaryAggregateFactory(new Dictionary<string, Func<AggregateRoot<Guid>>>
        {
            [nameof(Widget)] = () => new Widget()
        });

        var first = factory.Create(nameof(Widget));
        var second = factory.Create(nameof(Widget));

        Assert.IsInstanceOfType<Widget>(first);
        Assert.IsInstanceOfType<Widget>(second);
        Assert.AreNotSame(first, second);
    }

    [TestMethod]
    public void Dictionary_UnknownName_ReturnsNull()
    {
        var factory = new DictionaryAggregateFactory(new Dictionary<string, Func<AggregateRoot<Guid>>>());

        Assert.IsNull(factory.Create("Missing"));
    }

    [TestMethod]
    public void Dictionary_NamesAreMatchedExactly()
    {
        var factory = new DictionaryAggregateFactory(new Dictionary<string, Func<AggregateRoot<Guid>>>
        {
            [nameof(Widget)] = () => new Widget()
        });

        Assert.IsNull(factory.Create("widget"));
    }

    [TestMethod]
    public void Dictionary_NullMap_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new DictionaryAggregateFactory(null!));
    }

    [TestMethod]
    public void Register_Default_RegistersFullNameAndShortName()
    {
        var factories = new Dictionary<string, Func<AggregateRoot<Guid>>>();

        DictionaryAggregateFactory.Register<Widget>(factories);
        var factory = new DictionaryAggregateFactory(factories);

        Assert.IsInstanceOfType<Widget>(factory.Create(typeof(Widget).FullName!));
        Assert.IsInstanceOfType<Widget>(factory.Create(nameof(Widget)));
    }

    [TestMethod]
    public void Register_WithNameOverride_RegistersTheOverrideAndShortName()
    {
        var factories = new Dictionary<string, Func<AggregateRoot<Guid>>>();

        DictionaryAggregateFactory.Register<Widget>(factories, "Gizmo");
        var factory = new DictionaryAggregateFactory(factories);

        Assert.IsInstanceOfType<Widget>(factory.Create("Gizmo"));
        Assert.IsInstanceOfType<Widget>(factory.Create(nameof(Widget)));
        Assert.IsNull(factory.Create(typeof(Widget).FullName!));
    }

    [TestMethod]
    public void Register_SameNameTwice_ThrowsAndLeavesTheMapUnchanged()
    {
        var factories = new Dictionary<string, Func<AggregateRoot<Guid>>>();
        DictionaryAggregateFactory.Register<Widget>(factories, "Gizmo");

        // The short name "Widget" is already taken by the first registration.
        Assert.ThrowsExactly<ArgumentException>(() => DictionaryAggregateFactory.Register<Widget>(factories, "Other"));

        Assert.AreEqual(2, factories.Count);
        Assert.IsFalse(factories.ContainsKey("Other"));
    }

    [TestMethod]
    public void Register_NullMap_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => DictionaryAggregateFactory.Register<Widget>(null!));
    }

    [TestMethod]
    public void Dictionary_UnknownAbstractOrNonAggregateName_ReturnsNull()
    {
        var factory = new DictionaryAggregateFactory(new Dictionary<string, Func<AggregateRoot<Guid>>>());

        Assert.IsNull(factory.Create("DoesNotExist"));
        Assert.IsNull(factory.Create(nameof(AbstractGadget)));
        Assert.IsNull(factory.Create(nameof(NotAnAggregate)));
    }
}
