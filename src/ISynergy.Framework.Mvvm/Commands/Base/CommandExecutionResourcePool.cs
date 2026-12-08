using System.Collections.Concurrent;

namespace ISynergy.Framework.Mvvm.Commands.Base;

/// <summary>
/// Owns the process-wide, allocation-reducing resources shared by every <see cref="BaseAsyncRelayCommand"/>:
/// pooled weak references and continuation token sources.
/// </summary>
/// <remarks>
/// Extracted from <see cref="BaseAsyncRelayCommand"/> so that per-command lifecycle logic is not
/// entangled with the static pooling/caching machinery (including its cleanup timer and process-exit hook).
/// The public and protected surface of <see cref="BaseAsyncRelayCommand"/> is unchanged.
/// </remarks>
internal static class CommandExecutionResourcePool
{
    private const int MaxPoolSize = 50;

    private static readonly ConcurrentQueue<WeakReference<BaseAsyncRelayCommand>> _weakReferencePool = new();
    private static readonly ConcurrentQueue<CancellationTokenSource> _continuationCtsPool = new();

    /// <summary>
    /// Rents a weak reference that tracks <paramref name="command"/>.
    /// </summary>
    public static WeakReference<BaseAsyncRelayCommand> RentWeakReference(BaseAsyncRelayCommand command)
    {
        if (!_weakReferencePool.TryDequeue(out var weakReference) || weakReference is null)
            return new WeakReference<BaseAsyncRelayCommand>(command);

        weakReference.SetTarget(command);
        return weakReference;
    }

    /// <summary>
    /// Rents a continuation cancellation token source.
    /// </summary>
    public static CancellationTokenSource RentContinuationTokenSource() =>
        _continuationCtsPool.TryDequeue(out var cts) && cts is not null
            ? cts
            : new CancellationTokenSource();

    /// <summary>
    /// Returns pooled resources to their respective pools.
    /// </summary>
    public static void Return(WeakReference<BaseAsyncRelayCommand> weakReference, CancellationTokenSource cts)
    {
        // Reset the CTS if it was used
        if (cts.IsCancellationRequested)
        {
            cts = new CancellationTokenSource();
        }

        // Return to pools if not too large
        if (_weakReferencePool.Count < MaxPoolSize)
        {
            _weakReferencePool.Enqueue(weakReference);
        }

        if (_continuationCtsPool.Count < MaxPoolSize)
        {
            _continuationCtsPool.Enqueue(cts);
        }
        else
        {
            cts.Dispose();
        }
    }

    /// <summary>
    /// Releases all pooled resources.
    /// </summary>
    public static void Cleanup()
    {
        // Clean up pooled resources
        while (_weakReferencePool.TryDequeue(out _)) { /* drain the pool */ }

        while (_continuationCtsPool.TryDequeue(out var cts))
        {
            cts.Dispose();
        }
    }
}
