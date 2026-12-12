using Microsoft.AspNetCore.Components;

namespace ISynergy.Framework.UI.Blazor.Tests.Services;

/// <summary>
/// Navigation manager with a fixed base address, for services that read <see cref="NavigationManager.BaseUri"/>.
/// </summary>
internal sealed class TestNavigationManager : NavigationManager
{
    public TestNavigationManager(string baseUri, string uri)
    {
        Initialize(baseUri, uri);
    }
}
