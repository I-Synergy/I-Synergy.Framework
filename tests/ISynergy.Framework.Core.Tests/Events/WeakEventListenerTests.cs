using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Events;

[TestClass]
public class WeakEventListenerTests
{
    private sealed class Subscriber
    {
    }

    [TestMethod]
    public void Constructor_NullInstance_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new WeakEventListener<Subscriber, EventArgs>(null!));
    }

    [TestMethod]
    public void OnEvent_LiveInstance_InvokesOnEventActionWithInstanceSourceAndArguments()
    {
        var subscriber = new Subscriber();
        var source = new object();
        var eventArgs = EventArgs.Empty;
        Subscriber? receivedInstance = null;
        object? receivedSource = null;
        EventArgs? receivedArgs = null;

        var listener = new WeakEventListener<Subscriber, EventArgs>(subscriber)
        {
            OnEventAction = (instance, eventSource, args) =>
            {
                receivedInstance = instance;
                receivedSource = eventSource;
                receivedArgs = args;
            }
        };

        listener.OnEvent(source, eventArgs);

        Assert.AreSame(subscriber, receivedInstance);
        Assert.AreSame(source, receivedSource);
        Assert.AreSame(eventArgs, receivedArgs);
        GC.KeepAlive(subscriber);
    }

    [TestMethod]
    public void OnEvent_LiveInstanceWithoutOnEventAction_DoesNotDetach()
    {
        var subscriber = new Subscriber();
        var detached = false;
        var listener = new WeakEventListener<Subscriber, EventArgs>(subscriber)
        {
            OnDetachAction = _ => detached = true
        };

        listener.OnEvent(null, EventArgs.Empty);

        Assert.IsFalse(detached);
        GC.KeepAlive(subscriber);
    }

    [TestMethod]
    public void OnEvent_CollectedInstance_DetachesAndDoesNotInvokeOnEventAction()
    {
        var listener = CreateListenerForCollectableInstance();
        var onEventInvoked = false;
        WeakEventListener<Subscriber, EventArgs>? detachedListener = null;
        listener.OnEventAction = (_, _, _) => onEventInvoked = true;
        listener.OnDetachAction = detached => detachedListener = detached;

        CollectGarbage();
        listener.OnEvent(null, EventArgs.Empty);

        Assert.AreSame(listener, detachedListener);
        Assert.IsFalse(onEventInvoked);
        Assert.IsNull(listener.OnDetachAction);
    }

    [TestMethod]
    public void Detach_WithOnDetachAction_InvokesActionWithListenerAndClearsIt()
    {
        var subscriber = new Subscriber();
        var listener = new WeakEventListener<Subscriber, EventArgs>(subscriber);
        WeakEventListener<Subscriber, EventArgs>? detachedListener = null;
        listener.OnDetachAction = detached => detachedListener = detached;

        listener.Detach();

        Assert.AreSame(listener, detachedListener);
        Assert.IsNull(listener.OnDetachAction);
        GC.KeepAlive(subscriber);
    }

    [TestMethod]
    public void Detach_WithoutOnDetachAction_LeavesActionNull()
    {
        var subscriber = new Subscriber();
        var listener = new WeakEventListener<Subscriber, EventArgs>(subscriber);

        listener.Detach();

        Assert.IsNull(listener.OnDetachAction);
        GC.KeepAlive(subscriber);
    }

    private static WeakEventListener<Subscriber, EventArgs> CreateListenerForCollectableInstance()
    {
        // The subscriber is only referenced by the listener's weak reference once this method returns.
        return new WeakEventListener<Subscriber, EventArgs>(new Subscriber());
    }

    private static void CollectGarbage()
    {
        for (var i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }
}
