using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Abstractions.Services;

namespace ISynergy.Framework.UI;

/// <summary>
/// The framework services a Blazor <see cref="Application"/> depends on, grouped into one parameter so that the
/// base constructor stays within the parameter limit.
/// </summary>
/// <param name="SettingsService">The settings service.</param>
/// <param name="DialogService">The dialog service.</param>
/// <param name="NavigationService">The navigation service.</param>
/// <param name="LifecycleService">The application lifecycle service.</param>
public sealed record ApplicationServices(
    ISettingsService SettingsService,
    IDialogService DialogService,
    INavigationService NavigationService,
    IApplicationLifecycleService LifecycleService);
