using ISynergy.Framework.Core.Collections;

namespace Sample.Models;

/// <summary>
/// A node of the publication tree. A XAML item template cannot name the generic <c>TreeNode&lt;TKey, TModel&gt;</c> as
/// its <c>x:DataType</c>, so every node of the sample's tree is of this non-generic type.
/// </summary>
public partial class PublicationNode : TreeNode<Guid, PublicationItem>
{
    /// <summary>
    /// Initializes a root node.
    /// </summary>
    /// <param name="data">The item of the node.</param>
    public PublicationNode(PublicationItem data)
        : base(data)
    {
    }

    private PublicationNode(PublicationItem data, PublicationNode parent)
        : base(data, parent)
    {
    }

    /// <summary>
    /// Adds a child node for the item.
    /// </summary>
    /// <param name="data">The item of the child node.</param>
    /// <returns>The new child node.</returns>
    public PublicationNode Add(PublicationItem data)
    {
        var node = new PublicationNode(data, this);
        Children.Add(node);
        return node;
    }
}
