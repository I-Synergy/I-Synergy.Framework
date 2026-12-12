using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.UI.Extensions;

/// <summary>
/// Tests for the view model registration of <see cref="ReflectionExtensions"/>.
/// </summary>
[TestClass]
public class ReflectionExtensionsTests
{
    public interface ISampleViewModel : IViewModel
    {
    }

    public sealed class SampleViewModel : ViewModel, ISampleViewModel
    {
        public SampleViewModel(ICommonServices commonServices, ILogger<ViewModel> logger)
            : base(commonServices, logger)
        {
        }
    }

    public sealed class UnnamedViewModel : ViewModel
    {
        public UnnamedViewModel(ICommonServices commonServices, ILogger<ViewModel> logger)
            : base(commonServices, logger)
        {
        }
    }

    private static ServiceDescriptor? Find(IServiceCollection services, Type serviceType) =>
        services.FirstOrDefault(d => d.ServiceType == serviceType);

    [TestMethod]
    public void RegisterViewModel_WithLifetime_RegistersTypeAndNamedAbstractionWithThatLifetime()
    {
        var services = new ServiceCollection();

        services.RegisterViewModel(typeof(SampleViewModel), ServiceLifetime.Singleton);

        var type = Find(services, typeof(SampleViewModel));
        var abstraction = Find(services, typeof(ISampleViewModel));
        Assert.IsNotNull(type);
        Assert.IsNotNull(abstraction);
        Assert.AreEqual(ServiceLifetime.Singleton, type.Lifetime);
        Assert.AreEqual(ServiceLifetime.Singleton, abstraction.Lifetime);
        Assert.AreEqual(typeof(SampleViewModel), abstraction.ImplementationType);
    }

    [TestMethod]
    public void RegisterViewModel_WithTransientLifetime_UsesTransientForEveryRegistration()
    {
        var services = new ServiceCollection();

        services.RegisterViewModel(typeof(SampleViewModel), ServiceLifetime.Transient);

        Assert.IsTrue(services.All(d => d.Lifetime == ServiceLifetime.Transient));
        Assert.IsNotNull(Find(services, typeof(ISampleViewModel)));
    }

    [TestMethod]
    public void RegisterViewModel_WithLifetimeAndNoNamedAbstraction_RegistersTheTypeItself()
    {
        var services = new ServiceCollection();

        services.RegisterViewModel(typeof(UnnamedViewModel), ServiceLifetime.Scoped);

        var type = Find(services, typeof(UnnamedViewModel));
        Assert.IsNotNull(type);
        Assert.AreEqual(ServiceLifetime.Scoped, type.Lifetime);
        Assert.IsNull(Find(services, typeof(IUnnamedViewModel)));
    }

    [TestMethod]
    public void RegisterViewModel_WithLifetimeAndExistingRegistration_KeepsTheExistingRegistration()
    {
        var services = new ServiceCollection();
        services.AddTransient<ISampleViewModel, SampleViewModel>();

        services.RegisterViewModel(typeof(SampleViewModel), ServiceLifetime.Singleton);

        var abstractions = services.Where(d => d.ServiceType == typeof(ISampleViewModel)).ToList();
        Assert.HasCount(1, abstractions);
        Assert.AreEqual(ServiceLifetime.Transient, abstractions[0].Lifetime);
    }

    [TestMethod]
    public void RegisterViewModel_WithoutLifetime_RegistersTypeAndNamedAbstractionAsScoped()
    {
        var services = new ServiceCollection();

        services.RegisterViewModel(typeof(SampleViewModel));

        Assert.AreEqual(ServiceLifetime.Scoped, Find(services, typeof(SampleViewModel))?.Lifetime);
        Assert.AreEqual(ServiceLifetime.Scoped, Find(services, typeof(ISampleViewModel))?.Lifetime);
    }

    private interface IUnnamedViewModel
    {
    }
}
