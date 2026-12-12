namespace ISynergy.Framework.UI.Maui.Settings;

/// <summary>
/// A synchronization context that runs posted callbacks inline and records what they throw. An <c>async void</c>
/// method reports its unhandled exception by posting to the context, so this shows whether one escaped.
/// </summary>
internal sealed class RecordingSynchronizationContext : SynchronizationContext
{
    /// <summary>Gets the exceptions that escaped posted callbacks.</summary>
    public List<Exception> Exceptions { get; } = [];

    /// <inheritdoc />
    public override void Post(SendOrPostCallback d, object? state)
    {
        try
        {
            d(state);
        }
        catch (Exception exception)
        {
            Exceptions.Add(exception);
        }
    }
}
