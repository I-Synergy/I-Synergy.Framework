namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// The application type that <c>WindowsAppSdkHostBuilder&lt;TApp&gt;</c> is closed over. It is never started: the
/// scenarios only build the host, so the framework's registrations are exercised without starting the lifecycle.
/// </summary>
public sealed partial class SmokeHostApplication : ISynergy.Framework.UI.Application
{
    /// <inheritdoc />
    protected override Task InitializeApplicationAsync() => Task.CompletedTask;
}
