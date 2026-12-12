using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.Mvvm.Commands.Base;
using ISynergy.Framework.Mvvm.Enumerations;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.Skills.Mvvm.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-mvvm/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class MvvmExamples
{
#region mvvm.viewmodel
    public sealed class CounterViewModel : ViewModel
    {
        private readonly IDialogService _dialogService;

        public CounterViewModel(
            ICommonServices commonServices,
            IDialogService dialogService,
            ILogger<CounterViewModel> logger)
            : base(commonServices, logger)
        {
            _dialogService = dialogService;

            IncrementCommand = new RelayCommand(() => Counter++);
            DecrementCommand = new RelayCommand(() => Counter--, () => Counter > 0);
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => Counter > 0);
        }

        public int Counter
        {
            get => GetValue<int>();
            set => SetValue(value);
        }

        public RelayCommand IncrementCommand { get; }
        public RelayCommand DecrementCommand { get; }
        public AsyncRelayCommand SaveCommand { get; }

        private async Task SaveAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _dialogService.ShowInformationAsync($"Counter is {Counter}", "Saved");
        }
    }
#endregion

    public static IReadOnlyList<AsyncRelayCommand> CreateCommands()
    {
#region mvvm.commands
        var refresh = new AsyncRelayCommand(RefreshAsync);
        var load = new AsyncRelayCommand(LoadAsync, TimeSpan.FromSeconds(30));
        var poll = new AsyncRelayCommand(PollAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
#endregion

        return [refresh, load, poll];
    }

    public static void LogCommandExceptions(ILogger logger)
    {
#region mvvm.exceptions
        CommandExceptionDispatcher.UnhandledCommandException += (sender, e) =>
            logger.LogError(e.Exception, "A command failed");
#endregion
    }

    public static void StartAndCancel()
    {
#region mvvm.cancel
        var command = new AsyncRelayCommand(LoadAsync, TimeSpan.FromMinutes(2));

        command.Execute(null);
        command.Cancel();
#endregion
    }

    private static Task RefreshAsync() => Task.CompletedTask;

    private static Task PollAsync() => Task.CompletedTask;

    private static Task LoadAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
