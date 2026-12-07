using ISynergy.Framework.AspNetCore.ViewModels.Base;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.AspNetCore.Tests.ViewModels;

[TestClass]
public class BaseViewModelTests
{
    [TestMethod]
    public void Constructor_NewViewModel_IsNotInitialized()
    {
        var viewModel = CreateViewModel("EUR");

        Assert.IsFalse(viewModel.IsInitialized);
    }

    [TestMethod]
    public async Task InitializeAsync_DerivedViewModelMarksItInitialized_ReportsInitialized()
    {
        var viewModel = CreateViewModel("EUR");

        await viewModel.InitializeAsync();

        Assert.IsTrue(viewModel.IsInitialized);
    }

    [TestMethod]
    public void Constructor_CurrencySymbol_IsExposed()
    {
        var viewModel = CreateViewModel("EUR");

        Assert.AreEqual("EUR", viewModel.CurrencySymbol);
    }

    private static TestViewModel CreateViewModel(string currencySymbol) =>
        new(new Mock<IWebHostEnvironment>().Object, new MemoryCache(new MemoryCacheOptions()), currencySymbol);

    private sealed class TestViewModel(IWebHostEnvironment environment, IMemoryCache cache, string currencySymbol)
        : BaseViewModel(environment, cache, currencySymbol, "Test")
    {
        public override Task InitializeAsync()
        {
            IsInitialized = true;
            return Task.CompletedTask;
        }
    }
}
