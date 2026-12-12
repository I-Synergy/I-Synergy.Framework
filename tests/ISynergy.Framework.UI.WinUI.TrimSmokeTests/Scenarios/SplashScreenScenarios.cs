using ISynergy.Framework.Mvvm.Abstractions.Commands;
using ISynergy.Framework.UI.ViewModels;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Scenarios for the splash screen ViewModel's command surface.
/// </summary>
public static class SplashScreenScenarios
{
    /// <summary>
    /// Returns the splash screen scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Splash: GetCommands exposes Close then Cancel", false, CommandsAreExposedAsync);
        yield return new SmokeScenario("Splash: the ViewModel is a command provider", false, IsCommandProviderAsync);
    }

    private static Task<string> CommandsAreExposedAsync()
    {
        var viewModel = new SplashScreenViewModel(new SmokeCommonServices(), NullLogger<SplashScreenViewModel>.Instance);
        var commands = viewModel.GetCommands().ToList();

        SmokeAssert.Equal(2, commands.Count, "GetCommands count");
        SmokeAssert.True(ReferenceEquals(commands[0], viewModel.CloseCommand), "first command is CloseCommand");
        SmokeAssert.True(ReferenceEquals(commands[1], viewModel.CancelCommand), "second command is CancelCommand");
        return Task.FromResult($"{commands.Count} commands: Close, Cancel");
    }

    private static Task<string> IsCommandProviderAsync()
    {
        var viewModel = new SplashScreenViewModel(new SmokeCommonServices(), NullLogger<SplashScreenViewModel>.Instance);
        SmokeAssert.True(viewModel is ICommandProvider, "SplashScreenViewModel implements ICommandProvider");
        return Task.FromResult(nameof(ICommandProvider));
    }
}
