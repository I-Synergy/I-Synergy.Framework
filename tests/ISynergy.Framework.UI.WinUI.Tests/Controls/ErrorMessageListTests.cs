using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace ISynergy.Framework.UI.Controls;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class ErrorMessageListTests
{
    private static readonly string[] NameAndAgeMessages = ["Name is required", "Age is invalid"];
    private static readonly string[] AgeMessages = ["Age is invalid"];
    private static readonly string[] NameMessages = ["Name is required"];
    private static readonly string[] AgeAndAddedMessages = ["Age is invalid", "Added"];

    private static ObservableCollection<KeyValuePair<string, string>> Errors(params (string Key, string Message)[] errors) =>
        new(errors.Select(e => new KeyValuePair<string, string>(e.Key, e.Message)));

    [TestMethod]
    public void Attach_WithErrors_ShowsTheMessagesInOrder()
    {
        var list = new ErrorMessageList();

        list.Attach(Errors(("Name", "Name is required"), ("Age", "Age is invalid")));

        Assert.AreSequenceEqual(NameAndAgeMessages, list.ToArray());
    }

    [TestMethod]
    public void Attach_WithNull_ShowsNoMessages()
    {
        var list = new ErrorMessageList();
        list.Attach(Errors(("Name", "Name is required")));

        list.Attach(null);

        Assert.IsEmpty(list);
    }

    [TestMethod]
    public void SourceChanged_ErrorAdded_AddsTheMessage()
    {
        var source = Errors(("Name", "Name is required"));
        var list = new ErrorMessageList();
        list.Attach(source);

        source.Add(new KeyValuePair<string, string>("Age", "Age is invalid"));

        Assert.AreSequenceEqual(NameAndAgeMessages, list.ToArray());
    }

    [TestMethod]
    public void SourceChanged_ErrorRemoved_RemovesTheMessage()
    {
        var source = Errors(("Name", "Name is required"), ("Age", "Age is invalid"));
        var list = new ErrorMessageList();
        list.Attach(source);

        source.RemoveAt(0);

        Assert.AreSequenceEqual(AgeMessages, list.ToArray());
    }

    [TestMethod]
    public void SourceChanged_SourceCleared_EmptiesTheList()
    {
        var source = Errors(("Name", "Name is required"));
        var list = new ErrorMessageList();
        list.Attach(source);

        source.Clear();

        Assert.IsEmpty(list);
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
        Assert.AreSequenceEqual(NameMessages, list.ToArray());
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

        Assert.IsGreaterThan(0, raised);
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

        Assert.AreSequenceEqual(AgeMessages, list.ToArray());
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

        Assert.AreSequenceEqual(AgeAndAddedMessages, list.ToArray());
    }

    [TestMethod]
    public void Attach_Null_StopsFollowingThePreviousSource()
    {
        var source = Errors(("Name", "Name is required"));
        var list = new ErrorMessageList();
        list.Attach(source);
        list.Attach(null);

        source.Add(new KeyValuePair<string, string>("Age", "Age is invalid"));

        Assert.IsEmpty(list);
    }
}
