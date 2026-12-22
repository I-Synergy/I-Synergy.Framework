using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

[TestClass]
public class ImageHelperExtensionsTests
{
    private static IHtmlHelper CreateHtmlHelper()
    {
        var file = Mock.Of<IFileInfo>(f => f.Exists);
        var files = Mock.Of<IFileProvider>(p => p.GetFileInfo(It.IsAny<string>()) == file);
        var environment = Mock.Of<IWebHostEnvironment>(e => e.WebRootFileProvider == files);
        var services = new ServiceCollection().AddSingleton(environment).BuildServiceProvider();
        var viewContext = new ViewContext { HttpContext = new DefaultHttpContext { RequestServices = services } };

        return Mock.Of<IHtmlHelper>(h => h.ViewContext == viewContext);
    }

    [TestMethod]
    public void InlineImageAsync_InvalidAttributeName_Throws()
    {
        var attributes = new Dictionary<string, object?> { ["not a name"] = "x" };

        Assert.ThrowsExactly<ArgumentException>(() =>
            CreateHtmlHelper().InlineImageAsync("missing.png", "logo.png", attributes));
    }

    [TestMethod]
    public void InlineImageAsync_ValidAttributeNames_AreRendered()
    {
        var attributes = new Dictionary<string, object?> { ["data-id"] = "42" };

        var html = CreateHtmlHelper().InlineImageAsync("missing.png", "logo.png", attributes);

        Assert.Contains("data-id=\"42\"", html.ToString());
    }
}
