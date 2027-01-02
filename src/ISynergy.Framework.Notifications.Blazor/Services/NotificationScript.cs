using Microsoft.JSInterop;
using System.Diagnostics.CodeAnalysis;

// The callers handle a failure: what to do differs per call.
#pragma warning disable BL0016

namespace ISynergy.Framework.Notifications.Blazor.Services;

/// <summary>
/// The script of this package, loaded once.
/// </summary>
internal sealed class NotificationScript(IJSRuntime script) : IAsyncDisposable
{
    private const string Address = "./_content/I-Synergy.Framework.Notifications.Blazor/notifications.js";

    private Task<IJSObjectReference>? _module;

    /// <summary>Calls a function.</summary>
    public async Task InvokeVoidAsync(string function, params object?[] arguments) =>
        await (await GetModuleAsync()).InvokeVoidAsync(function, arguments);

    /// <summary>Calls a function that returns a value.</summary>
    public async Task<T> InvokeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        string function, CancellationToken cancellationToken, params object?[] arguments) =>
        await (await GetModuleAsync()).InvokeAsync<T>(function, cancellationToken, arguments);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_module is not { IsCompletedSuccessfully: true })
            return;

        try
        {
            await (await _module).DisposeAsync();
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            // The page is already gone.
        }
    }

    private Task<IJSObjectReference> GetModuleAsync()
    {
        // A load that failed, for example without a network, is tried again.
        if (_module is null or { IsFaulted: true } or { IsCanceled: true })
            _module = script.InvokeAsync<IJSObjectReference>("import", Address).AsTask();

        return _module;
    }
}
