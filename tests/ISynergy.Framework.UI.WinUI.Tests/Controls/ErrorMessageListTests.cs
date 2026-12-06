using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace ISynergy.Framework.UI.Controls;

[TestClass]
public class ErrorMessageListTests
{
    private static ObservableCollection<KeyValuePair<string, string>> Errors(params (string Key, string Message)[] errors) =>
        new(errors.Select(e => new KeyValuePair<string, string>(e.Key, e.Message)));

    [TestMethod]
    public void Attach_WithErrors_ShowsTheMessagesInOrder()
    {
        var list = new ErrorMessageList();

        list.Attach(Errors(("Name", "Name is required"), ("Age", "Age is invalid")));

        CollectionAssert.AreEqual(new[] { "Name is required", "Age is invalid" }, list.ToArray());
    }

    [TestMethod]
    public void Attach_WithNull_ShowsNoMessages()
    {
        var list = new ErrorMessageList();
        list.Attach(Errors(("Name", "Name is required")));

        list.Attach(null);

        Assert.AreEqual(0, list.Count);
    }

    [TestMethod]
    public void SourceChanged_ErrorAdded_AddsTheMessage()
    {
        var source = Errors(("Name", "Name is required"));
        var list = new ErrorMessageList();
        list.Attach(source);

        source.Add(new KeyValuePair<string, string>("Age", "Age is invalid"));

        CollectionAssert.AreEqual(new[] { "Name is required", "Age is invalid" }, list.ToArray());
    }

    [TestMethod]
    public void SourceChanged_ErrorRemoved_RemovesTheMessage()
    {
        var source = Errors(("Name", "Name is required"), ("Age", "Age is invalid"));
        var list = new ErrorMessageList();
        list.Attach(source);

        source.RemoveAt(0);

        CollectionAssert.AreEqual(new[] { "Age is invalid" }, list.ToArray());
    }

    [TestMethod]
    public void SourceChanged_SourceCleared_EmptiesTheList()
    {
        var source = Errors(("Name", "Name is required"));
        var list = new ErrorMessageList();
        list.Attach(source);

        source.Clear();

        Assert.AreEqual(0, list.Count);
    }

    [TestMethod]
    public void SourceChanged_MessagesUnchanged_DoesNotRaiseCollectionChanged()
    {
        var source = Errors(("Name", "Name is required"));
        var list = new ErrorMessageList();
        list.Attach(source);
        var raised = 0;
        ((INotifyCollectionChanged)list).CollectionChanged += (_, _) => raised++;

        // Replacing an error with another one that has the same message leaves the visible messages as they were.
        source[0] = new KeyValuePair<string, string>("OtherKey", "Name is required");

        Assert.AreEqual(0, raised);
        CollectionAssert.AreEqual(new[] { "Name is required" }, list.ToArray());
    }

    [TestMethod]
    public void SourceChanged_MessagesChanged_RaisesCollectionChanged()
    {
        var source = Errors(("Name", "Name is required"));
        var list = new ErrorMessageList();
        list.Attach(source);
        var raised = 0;
        ((INotifyCollectionChanged)list).CollectionChanged += (_, _) => raised++;

        source.Add(new KeyValuePair<string, string>("Age", "Age is invalid"));

        Assert.IsTrue(raised > 0);
    }

    [TestMethod]
    public void Attach_AnotherSource_StopsFollowingThePreviousSource()
    {
        var first = Errors(("Name", "Name is required"));
        var second = Errors(("Age", "Age is invalid"));
        var list = new ErrorMessageList();
        list.Attach(first);

        list.Attach(second);
        first.Add(new KeyValuePair<string, string>("Other", "Ignored"));

        CollectionAssert.AreEqual(new[] { "Age is invalid" }, list.ToArray());
    }

    [TestMethod]
    public void Attach_AnotherSource_FollowsTheNewSource()
    {
        var first = Errors(("Name", "Name is required"));
        var second = Errors(("Age", "Age is invalid"));
        var list = new ErrorMessageList();
        list.Attach(first);
        list.Attach(second);

        second.Add(new KeyValuePair<string, string>("Other", "Added"));

        CollectionAssert.AreEqual(new[] { "Age is invalid", "Added" }, list.ToArray());
    }

    [TestMethod]
    public void Attach_Null_StopsFollowingThePreviousSource()
    {
        var source = Errors(("Name", "Name is required"));
        var list = new ErrorMessageList();
        list.Attach(source);
        list.Attach(null);

        source.Add(new KeyValuePair<string, string>("Age", "Age is invalid"));

        Assert.AreEqual(0, list.Count);
    }
}
