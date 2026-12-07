namespace ISynergy.Framework.UI.Maui;

/// <summary>
/// Makes <see cref="IPlatformApplication.Current"/> point at a test double for the duration of a test and restores the
/// previous value on dispose, so controls that resolve services from the running application can be built headless.
/// </summary>
internal sealed partial class PlatformApplicationScope : IDisposable
{
    private readonly IPlatformApplication? _previous = IPlatformApplication.Current;

    public PlatformApplicationScope(IServiceProvider services)
    {
        IPlatformApplication.Current = new FakePlatformApplication(services);
    }

    public void Dispose() => IPlatformApplication.Current = _previous;

    private sealed class FakePlatformApplication(IServiceProvider services) : IPlatformApplication
    {
        public IServiceProvider Services { get; } = services;

        public IApplication Application => null!;
    }
}
