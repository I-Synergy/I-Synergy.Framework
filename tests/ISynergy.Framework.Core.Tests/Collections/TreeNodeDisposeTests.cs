using ISynergy.Framework.Core.Enumerations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Collections;

/// <summary>
/// Tests for the refactored <see cref="TreeNode{TKey, TModel}"/> dispose logic
/// (extracted DisposeChildren helper + BottomUp / TopDown traversal).
/// </summary>
[TestClass]
public class TreeNodeDisposeTests
{
    private static readonly string[] ExpectedRootLog = ["root"];

    private static readonly string[] ChildBeforeRoot = ["child", "root"];
    private static readonly string[] RootBeforeChild = ["root", "child"];
    private static readonly string[] ChildrenBeforeRoot = ["child1", "child2", "root"];
    private static readonly string[] LeafOnly = ["leaf"];
    private static readonly string[] DeepestFirst = ["grandchild", "child", "root"];

    /// <summary>
    /// Model that records the order in which nodes are disposed.
    /// </summary>
    private sealed class DisposableModel : IDisposable
    {
        private readonly string _name;
        private readonly List<string> _log;

        public DisposableModel(string name, List<string> log)
        {
            _name = name;
            _log = log;
        }

        public void Dispose() => _log.Add(_name);
    }

    [TestMethod]
    public void Dispose_BottomUp_DisposesChildrenBeforeParent()
    {
        var log = new List<string>();

        var root = new TreeNode<Guid, DisposableModel>(new DisposableModel("root", log));
        root.DisposeTraversal = UpDownTraversalTypes.BottomUp;
        var child = root.AddChild(new DisposableModel("child", log));
        child.DisposeTraversal = UpDownTraversalTypes.BottomUp;

        root.Dispose();

        Assert.AreSequenceEqual(ChildBeforeRoot, log);
    }

    [TestMethod]
    public void Dispose_TopDown_DisposesParentBeforeChildren()
    {
        var log = new List<string>();

        var root = new TreeNode<Guid, DisposableModel>(new DisposableModel("root", log));
        root.DisposeTraversal = UpDownTraversalTypes.TopDown;
        var child = root.AddChild(new DisposableModel("child", log));
        child.DisposeTraversal = UpDownTraversalTypes.TopDown;

        root.Dispose();

        Assert.AreSequenceEqual(RootBeforeChild, log);
    }

    [TestMethod]
    public void Dispose_MultipleChildren_DisposesEveryChild()
    {
        var log = new List<string>();

        var root = new TreeNode<Guid, DisposableModel>(new DisposableModel("root", log));
        root.DisposeTraversal = UpDownTraversalTypes.BottomUp;
        root.AddChild(new DisposableModel("child1", log));
        root.AddChild(new DisposableModel("child2", log));

        root.Dispose();

        Assert.AreSequenceEqual(ChildrenBeforeRoot, log);
    }

    [TestMethod]
    public void Dispose_LeafNode_DisposesDataOnly()
    {
        var log = new List<string>();

        var leaf = new TreeNode<Guid, DisposableModel>(new DisposableModel("leaf", log));

        leaf.Dispose();

        Assert.AreSequenceEqual(LeafOnly, log);
    }

    [TestMethod]
    public void Dispose_NestedBottomUp_DeepestChildrenFirst()
    {
        var log = new List<string>();

        var root = new TreeNode<Guid, DisposableModel>(new DisposableModel("root", log));
        root.DisposeTraversal = UpDownTraversalTypes.BottomUp;
        var child = root.AddChild(new DisposableModel("child", log));
        child.DisposeTraversal = UpDownTraversalTypes.BottomUp;
        var grandchild = child.AddChild(new DisposableModel("grandchild", log));
        grandchild.DisposeTraversal = UpDownTraversalTypes.BottomUp;

        root.Dispose();

        Assert.AreSequenceEqual(DeepestFirst, log);
    }

    [TestMethod]
    public void Dispose_NonDisposableData_SkipsTraversalWithoutThrowing()
    {
        // Space is not IDisposable, so the DisposeChildren branch is skipped entirely:
        // child nodes must not be traversed/disposed and the call must not throw.
        var root = new TreeNode<Guid, ISynergy.Framework.Core.Data.Space>(
            new ISynergy.Framework.Core.Data.Space { Name = "root" });
        root.DisposeTraversal = UpDownTraversalTypes.BottomUp;
        var child = root.AddChild(new ISynergy.Framework.Core.Data.Space { Name = "child" });

        root.Dispose();

        // Data is not IDisposable, so the child is not traversed and is not disposed.
        Assert.IsFalse(child.IsDisposed);
        Assert.IsTrue(root.IsDisposed);
    }


    [TestMethod]
    public void Dispose_CalledTwice_DisposesModelOnlyOnce()
    {
        var log = new List<string>();
        var root = new TreeNode<Guid, DisposableModel>(new DisposableModel("root", log));

        root.Dispose();
        root.Dispose();

        Assert.AreSequenceEqual(ExpectedRootLog, log);
    }
}
