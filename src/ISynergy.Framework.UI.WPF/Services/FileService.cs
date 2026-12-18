using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Models.Results;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Base class for file services.
/// </summary>
public class FileService : IFileService<FileResult>
{
    /// <summary>
    /// The dialog service.
    /// </summary>

    public string Filter { get; set; } = string.Empty;
    public bool AddExtension { get; set; }
    public bool CheckFileExists { get; set; }
    public bool CheckPathExists { get; set; }
    public int FilterIndex { get; set; }
    public string InitialDirectory { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public bool ValidateNames { get; set; }

    /// <summary>
    /// Gets or sets the policy that decides which files may be opened with the shell.
    /// </summary>
    public ShellOpenPolicy ShellOpenPolicy { get; set; } = ShellOpenPolicy.Default;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileService" /> class.
    /// </summary>
    public FileService()
    {
        AddExtension = true;
        CheckFileExists = false;
        CheckPathExists = true;
        FilterIndex = 1;
        ValidateNames = true;
    }

    public Task<List<FileResult>> BrowseFileAsync(string filefilter, bool multiple = false, long maxFileSize = 1048576)
    {
        var result = new List<FileResult>();

        Filter = filefilter;

        var fileDialog = new OpenFileDialog();

        ConfigureFileDialog(fileDialog);

        fileDialog.Multiselect = multiple;

        bool dialogResult = fileDialog.ShowDialog() ?? false;

        if (dialogResult)
        {
            result.AddRange(fileDialog.FileNames.Select(file => new FileResult(file, () => File.OpenRead(file))));
        }

        return Task.FromResult(result);
    }

    public async Task<byte[]?> BrowseImageAsync(string[] filter, long maxFileSize = 1048576)
    {
        if (await BrowseFileAsync(string.Join(";", filter), false, maxFileSize) is { } result && result.Count > 0)
            return await result[0].GetFileAsync();

        return null;
    }

    public async Task OpenFileAsync(string fileToOpen)
    {
        // Normalize to an absolute path to prevent directory-traversal payloads such as "../../../evil".
        var normalizedPath = Path.GetFullPath(fileToOpen);

        if (!File.Exists(normalizedPath))
            throw new FileNotFoundException("The file to open was not found.", normalizedPath);

        if (!ShellOpenPolicy.IsShellOpenAllowed(normalizedPath))
            throw new InvalidOperationException($"Files with the extension '{Path.GetExtension(normalizedPath)}' are blocked from opening with the shell.");

        await Task.Run(() =>
        {
            // UseShellExecute = true is required on Windows to open a document with its default
            // associated application (e.g. PDF with Acrobat, DOCX with Word). The path has been
            // normalized, existence-checked and checked against the shell-open policy above.
            var docProcess = new Process
            {
                StartInfo = new ProcessStartInfo(normalizedPath)
                {
                    UseShellExecute = true
                }
            };

            docProcess.Start();
        });
    }

    /// <summary>
    /// Saves file to folder async
    /// </summary>
    /// <param name="folder"></param>
    /// <param name="filename"></param>
    /// <param name="file"></param>
    /// <returns></returns>
    public Task<FileResult?> SaveFileAsync(string folder, string filename, byte[] file)
    {
        // Drop any directory segments from the requested name; the user chooses the target folder in the dialog.
        var safeFileName = ShellOpenPolicy.GetSafeFileName(filename);
        var extension = Path.GetExtension(safeFileName);
        var fileDialog = new SaveFileDialog();

        ConfigureFileDialog(fileDialog);

        fileDialog.OverwritePrompt = true;
        fileDialog.AddExtension = false;
        fileDialog.Filter = $"{extension}|{extension}";
        fileDialog.DefaultExt = extension;
        fileDialog.InitialDirectory = folder;
        fileDialog.FileName = safeFileName;

        if (fileDialog.ShowDialog() ?? false)
        {
            return Task.FromResult<FileResult?>(
                new FileResult(
                    fileDialog.FileName,
                    () => File.OpenRead(fileDialog.FileName)));
        }

        return Task.FromResult<FileResult?>(null);
    }

    /// <summary>
    /// Configures the file dialog.
    /// </summary>
    /// <param name="fileDialog">The file dialog.</param>
    /// <exception cref="ArgumentNullException">The <paramref name="fileDialog"/> is <c>null</c>.</exception>
    private void ConfigureFileDialog(FileDialog fileDialog)
    {
        Argument.IsNotNull(fileDialog);

        fileDialog.Filter = Filter;
        fileDialog.AddExtension = AddExtension;
        fileDialog.CheckFileExists = CheckFileExists;
        fileDialog.CheckPathExists = CheckPathExists;
        fileDialog.FilterIndex = FilterIndex;
        fileDialog.InitialDirectory = InitialDirectory.ToEndingWithDirectorySeparator();
        fileDialog.Title = Title;
        fileDialog.ValidateNames = ValidateNames;
    }
}
