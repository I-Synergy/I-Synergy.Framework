using Microsoft.Extensions.Options;
using NugetUnlister.Abstractions;
using NugetUnlister.Models;
using NugetUnlister.Options;
using System.Diagnostics;
using System.Net.Http.Json;

namespace NugetUnlister.Services;

internal class NugetService(IHttpClientFactory httpClientFactory, IOptions<NugetOptions> options) : INugetService
{
    private readonly NugetOptions _nugetOptions = options.Value;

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

    public Task UnlistPackageAsync(string packageId, string version, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            using (Process process = new Process())
            {
                process.StartInfo.FileName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "nuget.exe");
                process.StartInfo.Arguments = $"delete {packageId} {version} -src https://api.nuget.org/v3/index.json  -apikey {_nugetOptions.ApiKey} -NonInteractive";
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.CreateNoWindow = true;
                process.StartInfo.RedirectStandardError = true;
                process.StartInfo.RedirectStandardInput = true;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.WindowStyle = ProcessWindowStyle.Hidden;
                process.Start();
                StreamWriter streamWriter = process.StandardInput;
                StreamReader outputReader = process.StandardOutput;
                StreamReader errorReader = process.StandardError;
                while (!outputReader.EndOfStream)
                {
                    var text = outputReader.ReadLine();
                    streamWriter.WriteLine(text);
                }

                while (!errorReader.EndOfStream)
                {
                    var text = errorReader.ReadLine();
                    streamWriter.WriteLine(text);
                }

                streamWriter.Close();
                process.WaitForExit();
            }
        }, cancellationToken);
    }
}
