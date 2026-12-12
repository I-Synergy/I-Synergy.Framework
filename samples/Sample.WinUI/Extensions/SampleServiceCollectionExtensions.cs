using ISynergy.Framework.UI.Extensions;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Sample.ViewModels;
using Sample.Views;

namespace Sample.Extensions;

/// <summary>
/// Explicit registration of the sample's views, windows and view models. This replaces assembly scanning, which
/// the trimmer cannot follow. The parity test in <c>ISynergy.Framework.UI.WinUI.Tests</c> compares this list with
/// what scanning finds, so a new view, window or view model that is not added here fails the tests.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "The parity test reads the IL of RegisterSampleTypes; coverage instrumentation would rewrite it.")]
public static class SampleServiceCollectionExtensions
{
    /// <summary>
    /// Registers every view, window and view model of the sample.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection RegisterSampleTypes(this IServiceCollection services)
    {
        services.RegisterViewModel(typeof(AuthenticationViewModel));
        services.RegisterViewModel(typeof(ChartsViewModel));
        services.RegisterViewModel(typeof(ConvertersViewModel));
        services.RegisterViewModel(typeof(DetailAViewModel));
        services.RegisterViewModel(typeof(DetailBViewModel));
        services.RegisterViewModel(typeof(DetailCViewModel));
        services.RegisterViewModel(typeof(DetailViewModel));
        services.RegisterViewModel(typeof(DetailsViewModel));
        services.RegisterViewModel(typeof(ForgotPasswordViewModel));
        services.RegisterViewModel(typeof(InfoViewModel));
        services.RegisterViewModel(typeof(PivotViewModel));
        services.RegisterViewModel(typeof(SelectionTestViewModel));
        services.RegisterViewModel(typeof(SettingsViewModel));
        services.RegisterViewModel(typeof(ShellViewModel));
        services.RegisterViewModel(typeof(SignInViewModel));
        services.RegisterViewModel(typeof(SignUpViewModel));
        services.RegisterViewModel(typeof(SlideShowViewModel));
        services.RegisterViewModel(typeof(TestExceptionViewModel));
        services.RegisterViewModel(typeof(TestItemsListViewModel));
        services.RegisterViewModel(typeof(TestViewModel));
        services.RegisterViewModel(typeof(TreeNodeViewModel));
        services.RegisterViewModel(typeof(ValidationViewModel));

        services.RegisterView(typeof(AuthenticationView));
        services.RegisterView(typeof(ChartsView));
        services.RegisterView(typeof(ConvertersView));
        services.RegisterView(typeof(DetailAView));
        services.RegisterView(typeof(DetailBView));
        services.RegisterView(typeof(DetailCView));
        services.RegisterView(typeof(DetailView));
        services.RegisterView(typeof(DetailsView));
        services.RegisterView(typeof(InfoView));
        services.RegisterView(typeof(PivotView));
        services.RegisterView(typeof(SelectionTestView));
        services.RegisterView(typeof(ShellView));
        services.RegisterView(typeof(SlideShowView));
        services.RegisterView(typeof(TestItemsListView));
        services.RegisterView(typeof(TreeNodeView));
        services.RegisterView(typeof(ValidationView));
        services.RegisterView(typeof(SettingsView));

        services.RegisterWindow(typeof(TestWindow));
        services.RegisterWindow(typeof(ForgotPasswordWindow));

        return services;
    }
}
