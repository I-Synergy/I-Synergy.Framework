using Microsoft.Extensions.Options;
using NuGet.Versioning;
using NugetUnlister.Abstractions;
using NugetUnlister.Models;
using NugetUnlister.Options;
using System.Text.RegularExpressions;
using System.Net.Http.Json;

namespace NugetUnlister.Services;

internal partial class NugetService(IHttpClientFactory httpClientFactory, IOptions<NugetOptions> options) : INugetService
{
    private const int MaxPackageIdLength = 100;
    private const string ApiKeyHeaderName = "X-NuGet-ApiKey";

    private readonly NugetOptions _nugetOptions = options.Value;

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex PackageIdPattern();

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+){0,3}(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();

    public async Task<NugetResponse?> GetIndexAsync(string packageId, CancellationToken cancellationToken = default)
    {
        using HttpClient client = httpClientFactory.CreateClient();
        Uri url = new Uri($"https://api.nuget.org/v3-flatcontainer/{packageId.ToLowerInvariant()}/index.json");
        HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
        HttpResponseMessage response = await client.SendAsync(request, cancellationToken);

        if (response.IsSuccessStatusCode)
        {
            if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
                return default;

            return await response.Content.ReadFromJsonAsync(NugetJsonContext.Default.NugetResponse, cancellationToken);
        }

        return default;
    }

    public async Task<List<PackageVersion>> ListVersionAsync(string packageId, CancellationToken cancellationToken = default)
    {
        var response = await GetIndexAsync(packageId, cancellationToken);

        if (response is null)
            return new List<PackageVersion>();

        return response.Versions.Select(version => new PackageVersion(packageId, version, true)).ToList();
    }

    public async Task UnlistPackageAsync(string packageId, string version, CancellationToken cancellationToken = default)
    {
        ValidatePackageId(packageId);
        ValidateVersion(version);

        if (string.IsNullOrEmpty(_nugetOptions.ApiKey))
            throw new InvalidOperationException("A NuGet API key is required to unlist a package.");

        Uri url = new Uri($"https://www.nuget.org/api/v2/package/{Uri.EscapeDataString(packageId)}/{Uri.EscapeDataString(version)}");

        using HttpClient client = httpClientFactory.CreateClient();
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Delete, url);
        request.Headers.TryAddWithoutValidation(ApiKeyHeaderName, _nugetOptions.ApiKey);

        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static void ValidatePackageId(string packageId)
    {
        if (string.IsNullOrEmpty(packageId) || packageId.Length > MaxPackageIdLength || !PackageIdPattern().IsMatch(packageId))
            throw new ArgumentException($"'{packageId}' is not a valid package id.", nameof(packageId));
    }

    private static void ValidateVersion(string version)
    {
        if (string.IsNullOrEmpty(version) || !VersionPattern().IsMatch(version) || !NuGetVersion.TryParse(version, out _))
            throw new ArgumentException($"'{version}' is not a valid NuGet version.", nameof(version));
    }
}
