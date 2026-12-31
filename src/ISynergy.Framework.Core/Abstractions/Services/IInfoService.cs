using System.Reflection;

namespace ISynergy.Framework.Core.Abstractions.Services;

/// <summary>
/// Interface IInfoService
/// </summary>
public interface IInfoService
{
    /// <summary>
    /// Gets the application path.
    /// </summary>
    /// <value>The application path.</value>
    string ApplicationPath { get; }
    /// <summary>
    /// Gets the name of the company.
    /// </summary>
    /// <value>The name of the company.</value>
    string CompanyName { get; }
    /// <summary>
    /// Gets the name of the product.
    /// </summary>
    /// <value>The name of the product.</value>
    string ProductName { get; }
    /// <summary>
    /// Gets the name of this application or service itself. Several of them can belong to one product, so
    /// <see cref="ProductName"/> does not tell them apart. An implementation that does not set it gives the product name.
    /// </summary>
    /// <value>The name of the loaded assembly.</value>
    string ApplicationName => ProductName;
    /// <summary>
    /// Gets the copy rights.
    /// </summary>
    /// <value>The copy rights detail.</value>
    string Copyrights { get; }
    /// <summary>
    /// Gets the product version.
    /// </summary>
    /// <value>The product version.</value>
    Version ProductVersion { get; }
    /// <summary>
    /// Loads the assembly into the Version service.
    /// </summary>
    /// <param name="assembly"></param>
    void LoadAssembly(Assembly assembly);
}
