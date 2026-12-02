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

#pragma warning disable IL2026 // The reflection factory is the subject of these tests.
    [TestMethod]
    public void Reflection_FindsAggregateByShortName()
    {
        var aggregate = new ReflectionAggregateFactory().Create(nameof(Widget));

        Assert.IsInstanceOfType<Widget>(aggregate);
    }

    [TestMethod]
    public void Reflection_UnknownAbstractOrNonAggregateName_ReturnsNull()
    {
        var factory = new ReflectionAggregateFactory();

        Assert.IsNull(factory.Create("DoesNotExist"));
        Assert.IsNull(factory.Create(nameof(AbstractGadget)));
        Assert.IsNull(factory.Create(nameof(NotAnAggregate)));
    }
#pragma warning restore IL2026
}
