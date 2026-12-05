using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Sample.ViewModels;
using Sample.Views;

namespace Sample.Extensions;

/// <summary>
/// Explicit registration of the sample's views, windows and view models. This replaces assembly scanning, which
/// the trimmer cannot follow. The parity test in <c>ISynergy.Framework.UI.Maui.Windows.Tests</c> compares this list
/// with what scanning finds, so a new view, window or view model that is not added here fails the build's tests.
/// </summary>
public static class SampleServiceCollectionExtensions
{
    /// <summary>
    /// Registers every view, window and view model of the sample.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection RegisterSampleTypes(this IServiceCollection services)
    {
        services.RegisterViewModel(typeof(CustomControlsViewModel));
        services.RegisterViewModel(typeof(DetailAViewModel));
        services.RegisterViewModel(typeof(DetailsViewModel));
        services.RegisterViewModel(typeof(DetailViewModel));
        services.RegisterViewModel(typeof(ForgotPasswordViewModel));
        services.RegisterViewModel(typeof(HelpViewModel));
        services.RegisterViewModel(typeof(InfoViewModel));
        services.RegisterViewModel(typeof(MauiControlsViewModel));
        services.RegisterViewModel(typeof(SettingsViewModel));
        services.RegisterViewModel(typeof(ShellViewModel));
        services.RegisterViewModel(typeof(SignInViewModel));
        services.RegisterViewModel(typeof(SignUpViewModel));
        services.RegisterViewModel(typeof(SlideShowViewModel));
        services.RegisterViewModel(typeof(TestExceptionViewModel));

        services.RegisterView(typeof(CustomControlsView));
        services.RegisterView(typeof(DetailAView));
        services.RegisterView(typeof(DetailsView));
        services.RegisterView(typeof(DetailView));
        services.RegisterView(typeof(HelpView));
        services.RegisterView(typeof(InfoView));
        services.RegisterView(typeof(MauiControlsView));
        services.RegisterView(typeof(SettingsView));
        services.RegisterView(typeof(ShellView));
        services.RegisterView(typeof(SignInView));
        services.RegisterView(typeof(SignUpView));
        services.RegisterView(typeof(SlideShowView));

        services.RegisterWindow(typeof(TestExceptionWindow));

        return services;
    }
}
