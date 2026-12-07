using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.ObjectModel;

namespace ISynergy.Framework.UI;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class SelectionItemListTests
{
    [TestMethod]
    public void Attach_WithItems_CopiesTheItemsInOrder()
    {
        var list = new SelectionItemList();

        list.Attach(new List<object?> { "a", 2, null });

        Assert.AreSequenceEqual(new object?[] { "a", 2, null }, list.ToArray());
    }

    [TestMethod]
    public void Attach_WithNull_EmptiesTheList()
    {
        var list = new SelectionItemList();
        list.Attach(new List<object?> { "a" });

        list.Attach(null);

        Assert.IsEmpty(list);
    }

    [TestMethod]
    public void Attach_SourceThatDoesNotNotify_CopiesOnceAndDoesNotFollow()
    {
        var source = new List<object?> { "a" };
        var list = new SelectionItemList();
        list.Attach(source);

        source.Add("b");

        Assert.AreSequenceEqual(new object?[] { "a" }, list.ToArray());
    }

    [TestMethod]
    public void SourceChanged_ItemAdded_CopiesTheItem()
    {
        var source = new ObservableCollection<object?> { "a" };
        var list = new SelectionItemList();
        list.Attach(source);

        source.Add("b");

        Assert.AreSequenceEqual(new object?[] { "a", "b" }, list.ToArray());
    }

    [TestMethod]
    public void SourceChanged_ItemRemoved_RemovesTheItem()
    {
        var source = new ObservableCollection<object?> { "a", "b" };
        var list = new SelectionItemList();
        list.Attach(source);

        source.Remove("a");

        Assert.AreSequenceEqual(new object?[] { "b" }, list.ToArray());
    }

    [TestMethod]
    public void SourceChanged_SourceCleared_EmptiesTheList()
    {
        var source = new ObservableCollection<object?> { "a", "b" };
        var list = new SelectionItemList();
        list.Attach(source);

        source.Clear();

        Assert.IsEmpty(list);
    }

    [TestMethod]
    public void Attach_AnotherSource_ReplacesTheItemsAndStopsFollowingThePreviousSource()
    {
        var first = new ObservableCollection<object?> { "a" };
        var second = new ObservableCollection<object?> { "x", "y" };
        var list = new SelectionItemList();
        list.Attach(first);

        list.Attach(second);
        first.Add("ignored");

        Assert.AreSequenceEqual(new object?[] { "x", "y" }, list.ToArray());
    }

    [TestMethod]
    public void Attach_AnotherSource_FollowsTheNewSource()
    {
        var first = new ObservableCollection<object?> { "a" };
        var second = new ObservableCollection<object?> { "x" };
        var list = new SelectionItemList();
        list.Attach(first);
        list.Attach(second);

        second.Add("y");

        Assert.AreSequenceEqual(new object?[] { "x", "y" }, list.ToArray());
    }

    [TestMethod]
    public void Attach_NonNotifyingSourceAfterNotifyingSource_StopsFollowingThePreviousSource()
    {
        var first = new ObservableCollection<object?> { "a" };
        var list = new SelectionItemList();
        list.Attach(first);

        list.Attach(new List<object?> { "z" });
        first.Add("ignored");

        Assert.AreSequenceEqual(new object?[] { "z" }, list.ToArray());
    }
}
