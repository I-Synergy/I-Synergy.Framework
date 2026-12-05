using ISynergy.Framework.Mvvm.Extensions;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Scenarios for view and view model resolution through the view registry and the naming convention.
/// </summary>
public static class ViewResolutionScenarios
{
    /// <summary>
    /// Returns the view resolution scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Registry: built-in views and windows resolve by name after ConfigureServices", false, BuiltInTypesResolveAsync);
        yield return new SmokeScenario("Registry: a view type registered at run time resolves by name", false, RegisteredTypeResolvesAsync);
        yield return new SmokeScenario("Naming: SingleSelectionView maps to SingleSelectionViewModel", false, ViewMapsToViewModelAsync);
    }

    private static Task<string> BuiltInTypesResolveAsync()
    {
        using var host = SmokeHostFactory.Build();

        var single = SmokeAssert.NotNull("SingleSelectionView".GetRelatedViewType(), "SingleSelectionView registry entry");
        var multiple = SmokeAssert.NotNull("MultipleSelectionView".GetRelatedViewType(), "MultipleSelectionView registry entry");
        var note = SmokeAssert.NotNull("NoteWindow".GetRelatedViewType(), "NoteWindow registry entry");

        SmokeAssert.Equal(typeof(ISynergy.Framework.UI.SingleSelectionView), single, "SingleSelectionView type");
        SmokeAssert.Equal(typeof(ISynergy.Framework.UI.MultipleSelectionView), multiple, "MultipleSelectionView type");
        SmokeAssert.Equal(typeof(ISynergy.Framework.UI.NoteWindow), note, "NoteWindow type");

        return Task.FromResult($"{single.Name}, {multiple.Name}, {note.Name}");
    }

    private static Task<string> RegisteredTypeResolvesAsync()
    {
        ViewModelExtensions.RegisterViewType(typeof(SmokeView));
        var resolved = SmokeAssert.NotNull(nameof(SmokeView).GetRelatedViewType(), "SmokeView registry entry");
        SmokeAssert.Equal(typeof(SmokeView), resolved, "SmokeView type");
        return Task.FromResult(resolved.FullName ?? resolved.Name);
    }

    private static Task<string> ViewMapsToViewModelAsync()
    {
        var viewModelName = typeof(ISynergy.Framework.UI.SingleSelectionView).GetRelatedViewModel();
        SmokeAssert.Equal("SingleSelectionViewModel", viewModelName, "related view model name");
        return Task.FromResult(viewModelName);
    }
}
