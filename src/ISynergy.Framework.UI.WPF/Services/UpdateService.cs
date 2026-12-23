using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Class UpdateService.
/// </summary>
internal class UpdateService : IUpdateService
{
    private readonly IInfoService _infoService;
    private readonly ILanguageService _languageService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly UpdateOptions _updateOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateService" /> class.
    /// </summary>
    /// <param name="httpClientFactory"></param>
    /// <param name="infoService"></param>
    /// <param name="dialogService">The dialog service.</param>
    /// <param name="languageService">The language service.</param>
    /// <param name="options"></param>
    public UpdateService(
        IHttpClientFactory httpClientFactory,
        IInfoService infoService,
        IDialogService dialogService,
        ILanguageService languageService,
        IOptions<UpdateOptions> options)
    {
        Argument.IsNotNull(options);

        _httpClientFactory = httpClientFactory;
        _infoService = infoService;
        // The dialog service stays in the signature for DI compatibility; nothing in this service uses it.
        _ = dialogService;
        _languageService = languageService;
        _updateOptions = options.Value;
    }

    /// <summary>
    /// check for update as an asynchronous operation.
    /// </summary>
    /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
    public async Task<bool> CheckForUpdateAsync()
    {
        if (await NetworkUtility.IsInternetConnectionAvailable())
            return await CheckVersionAsync();

        return false;
    }

    /// <summary>
    /// download and install update as an asynchronous operation.
    /// </summary>
    /// <remarks>
    /// Only the file downloaded by this call is launched. If the download fails, an exception is thrown and
    /// nothing is executed. The file must pass the configured <see cref="UpdateOptions.ExpectedSha256"/> and
    /// <see cref="UpdateOptions.ExpectedPublisher"/> checks; when neither is configured the update is refused
    /// unless <see cref="UpdateOptions.AllowUnverifiedUpdates"/> is set.
    /// </remarks>
    public async Task DownloadAndInstallUpdateAsync()
    {
        if (string.IsNullOrEmpty(_updateOptions.Filename))
            return;

        var updatePath = await GetUpdateAsync(_updateOptions.ApplicationId);

        try
        {
            // Held until the file is launched, so it cannot be changed or replaced after it was verified.
            using var verifiedFile = new FileStream(updatePath, FileMode.Open, FileAccess.Read, FileShare.Read);

            UpdatePackageVerification.Verify(
                updatePath,
                ParseExpectedSha256(_updateOptions.ExpectedSha256),
                _updateOptions.ExpectedPublisher,
                _updateOptions.AllowUnverifiedUpdates,
                AuthenticodeSignature.GetTrustedSignerNames);

            // The update file was downloaded from a configured HTTPS endpoint and verified, so using the shell
            // to execute it is expected behavior.
            Process.Start(new ProcessStartInfo(updatePath) { UseShellExecute = true });
        }
        catch (InvalidOperationException)
        {
            TryDeleteFile(updatePath);
            throw;
        }
    }

    private async Task<bool> CheckVersionAsync(CancellationToken cancellationToken = default)
    {
        var versionEndpoint = ValidateHttpsEndpoint(_updateOptions.VersionEndpoint, nameof(UpdateOptions.VersionEndpoint));
        var version = string.Empty;

        using (var client = _httpClientFactory.CreateClient())
        using (var request = new HttpRequestMessage(HttpMethod.Get, versionEndpoint))
        using (var response = await client.SendAsync(request, cancellationToken))
        {
            if (response.IsSuccessStatusCode)
                version = await response.Content.ReadAsStringAsync(cancellationToken);
        }

        if (!string.IsNullOrEmpty(version))
        {
            if (!Version.TryParse(version.Trim(), out var remoteVersion) || remoteVersion.Revision < 0)
                throw new InvalidOperationException(_languageService.GetString("CouldNotRetrieveVersionInformation"));

            int intCurrentMajor = _infoService.ProductVersion.Major;
            int intCurrentMinor = _infoService.ProductVersion.Minor;
            int intCurrentBuild = _infoService.ProductVersion.Build;
            int intCurrentRevision = _infoService.ProductVersion.Revision;

            int intUpdateMajor = remoteVersion.Major;
            int intUpdateMinor = remoteVersion.Minor;
            int intUpdateBuild = remoteVersion.Build;
            int intUpdateRevision = remoteVersion.Revision;

            if ((intUpdateMajor > intCurrentMajor) ||
                ((intUpdateMajor == intCurrentMajor) && (intUpdateMinor > intCurrentMinor)) ||
                ((intUpdateMajor == intCurrentMajor) && (intUpdateMinor == intCurrentMinor) && (intUpdateBuild > intCurrentBuild)) ||
                ((intUpdateMajor == intCurrentMajor) && (intUpdateMinor == intCurrentMinor) && (intUpdateBuild == intCurrentBuild) && (intUpdateRevision != intCurrentRevision)))
            {
                return true;
            }

            return false;
        }

        throw new InvalidOperationException(_languageService.GetString("CouldNotRetrieveVersionInformation"));
    }

    /// <summary>
    /// Downloads the update file and returns its full path in the system temp directory.
    /// The file is only present at the returned path when this call downloaded it successfully.
    /// </summary>
    /// <param name="applicationId">The application identifier.</param>
    /// <returns>The full path of the downloaded update file.</returns>
    protected async Task<string> GetUpdateAsync(int applicationId)
    {
        if (string.IsNullOrEmpty(_updateOptions.Filename))
            throw CreateCannotInstallUpdateException();

        // All configuration is validated before any network request is made.
        var targetPath = ResolveUpdatePath(_updateOptions.Filename);
        var downloadUri = ValidateHttpsEndpoint(_updateOptions.DownloadEndpoint, nameof(UpdateOptions.DownloadEndpoint));
        var expectedHash = ParseExpectedSha256(_updateOptions.ExpectedSha256);
        UpdatePackageVerification.EnsureConfigured(expectedHash, _updateOptions.ExpectedPublisher, _updateOptions.AllowUnverifiedUpdates);

        if (!await NetworkUtility.IsInternetConnectionAvailable())
            throw CreateCannotInstallUpdateException();

        return await DownloadFileAsync(downloadUri, targetPath, expectedHash);
    }

    private async Task<string> DownloadFileAsync(Uri downloadUri, string targetPath, byte[]? expectedHash, CancellationToken cancellationToken = default)
    {
        // Download into a uniquely named file in the same directory. The target is only replaced once the
        // download (and optional hash check) has completed, so a partial or failed download never leaves
        // a hybrid file behind and a pre-existing file is never executed by mistake.
        var temporaryPath = Path.Combine(
            Path.GetDirectoryName(targetPath)!,
            $"{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.download");

        try
        {
            using (var client = _httpClientFactory.CreateClient())
            using (var request = new HttpRequestMessage(HttpMethod.Get, downloadUri))
            using (var response = await client.SendAsync(request, cancellationToken))
            {
                // Throws HttpRequestException for any non-success status, so nothing is launched.
                response.EnsureSuccessStatusCode();

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var fileStream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await stream.CopyToAsync(fileStream, cancellationToken);
            }

            if (expectedHash is not null)
                UpdatePackageVerification.VerifySha256(temporaryPath, expectedHash);

            File.Move(temporaryPath, targetPath, overwrite: true);
            return targetPath;
        }
        catch
        {
            TryDeleteFile(temporaryPath);
            throw;
        }
    }

    /// <summary>
    /// Builds the single sanitised path used for both download and execution: a bare file name inside the system temp directory.
    /// </summary>
    private static string ResolveUpdatePath(string filename)
    {
        // Strip any directory components so that a rooted or relative path cannot escape the temp directory.
        var safeFilename = Path.GetFileName(filename);

        if (string.IsNullOrWhiteSpace(safeFilename) ||
            safeFilename is "." or ".." ||
            safeFilename.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("The configured update file name is invalid.");

        var tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var normalizedPath = Path.GetFullPath(Path.Combine(tempRoot, safeFilename));

        // Verify the resolved path still starts with the temp directory to guard against edge cases such as UNC paths or symbolic links.
        if (!normalizedPath.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Resolved update path is outside the system temp directory.");

        return normalizedPath;
    }

    private static Uri ValidateHttpsEndpoint(string? endpoint, string name)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            throw new InvalidOperationException($"{name} is not configured.");

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException($"{name} must be an absolute https URI.");

        return uri;
    }

    private static byte[]? ParseExpectedSha256(string? expectedSha256)
    {
        if (string.IsNullOrWhiteSpace(expectedSha256))
            return null;

        byte[] hash;
        try
        {
            hash = Convert.FromHexString(expectedSha256.Trim());
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("ExpectedSha256 must be a hexadecimal SHA-256 digest.");
        }

        if (hash.Length != SHA256.HashSizeInBytes)
            throw new InvalidOperationException("ExpectedSha256 must be a hexadecimal SHA-256 digest.");

        return hash;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
            // Best effort cleanup of a partial download.
        }
        catch (UnauthorizedAccessException)
        {
            // Best effort cleanup of a partial download.
        }
    }

    private NotSupportedException CreateCannotInstallUpdateException()
    {
        return new NotSupportedException(string.Format("{0}" + System.Environment.NewLine + "{1}",
            _languageService.GetString("NoInternetConnectionAvailable"),
            _languageService.GetString("CannotInstallUpdate")));
    }
}
