using ISynergy.Framework.Core.Models.Results;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics;
using System.IO;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Class DownloadFileService.
/// </summary>
public class DownloadFileService : IDownloadFileService
{
    private readonly IFileService<FileResult> _fileService;
    private readonly ILogger<DownloadFileService> _logger;
    private readonly ShellOpenPolicy _shellOpenPolicy;

    /// <summary>
    /// Initializes a new instance of the <see cref="DownloadFileService"/> class.
    /// </summary>
    /// <param name="fileservice">The fileservice.</param>
    /// <param name="logger">The logger. Optional.</param>
    /// <param name="shellOpenPolicy">The policy that decides which saved files are opened. Defaults to <see cref="ShellOpenPolicy.Default"/>.</param>
    public DownloadFileService(
        IFileService<FileResult> fileservice,
        ILogger<DownloadFileService>? logger = null,
        ShellOpenPolicy? shellOpenPolicy = null)
    {
        _fileService = fileservice;
        _logger = logger ?? NullLogger<DownloadFileService>.Instance;
        _shellOpenPolicy = shellOpenPolicy ?? ShellOpenPolicy.Default;
    }

    /// <summary>
    /// download file as an asynchronous operation.
    /// </summary>
    /// <remarks>
    /// The file name is reduced to its last segment before saving. The saved file is opened with the
    /// operating system only when its extension is allowed by the <see cref="ShellOpenPolicy"/>; a blocked
    /// file is saved but not opened, and a warning is logged.
    /// </remarks>
    /// <param name="folder"></param>
    /// <param name="file">The file.</param>
    /// <param name="filename">The filename.</param>
    /// <exception cref="ArgumentException">The file name is empty after sanitising.</exception>
    public async Task DownloadFileAsync(string folder, string filename, byte[] file)
    {
        ArgumentNullException.ThrowIfNull(filename);

        var safeFileName = ShellOpenPolicy.GetSafeFileName(filename);

        if (string.IsNullOrWhiteSpace(safeFileName))
            throw new ArgumentException("The file name is empty after removing invalid characters.", nameof(filename));

        if (await _fileService.SaveFileAsync(folder, safeFileName, file) is { } savedFile)
        {
            var normalizedPath = Path.GetFullPath(savedFile.FilePath);

            if (File.Exists(normalizedPath))
            {
                if (!_shellOpenPolicy.IsShellOpenAllowed(normalizedPath))
                {
                    _logger.LogWarning("Downloaded file {FileName} was saved but not opened because its extension is blocked for shell open.", Path.GetFileName(normalizedPath));
                    return;
                }

                Process.Start(new ProcessStartInfo(normalizedPath) { UseShellExecute = true });
            }
        }
    }
}
