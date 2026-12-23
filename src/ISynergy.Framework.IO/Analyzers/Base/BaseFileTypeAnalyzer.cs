using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.IO.Abtractions.Analyzers;
using ISynergy.Framework.IO.Models;
using ISynergy.Framework.IO.Serialization;
using System.Text;
using System.Text.Json;

namespace ISynergy.Framework.IO.Analyzers.Base;

/// <summary>
/// Class BaseFileTypeAnalyzer.
/// Implements the <see cref="IFileTypeAnalyzer" />
/// </summary>
/// <seealso cref="IFileTypeAnalyzer" />
public class BaseFileTypeAnalyzer : IFileTypeAnalyzer
{
    /// <summary>
    /// Maximum allowed stream length in bytes to guard against out-of-memory conditions (50 MB).
    /// </summary>
    public const long MaxStreamSize = 50 * 1024 * 1024;

    /// <summary>
    /// The lazy file types
    /// </summary>
    private readonly Lazy<IEnumerable<FileTypeInfo>> lazyFileTypes;
    private const string TextPlainMimeType = "text/plain";
    private const string TxtExtension = "txt";

    /// <summary>
    /// The ASCII file type
    /// </summary>
    private readonly FileTypeInfo asciiFileType = new() { Name = "ASCII Text", Extension = TxtExtension, MimeType = TextPlainMimeType, Signature = null };
    /// <summary>
    /// The UTF8 file type
    /// </summary>
    private readonly FileTypeInfo utf8FileType = new() { Name = "UTF-8 Text", Extension = TxtExtension, MimeType = TextPlainMimeType, Signature = null };
    /// <summary>
    /// The UTF8 file type with bom
    /// </summary>
    private readonly FileTypeInfo utf8FileTypeWithBOM = new() { Name = "UTF-8 Text with BOM", Extension = TxtExtension, MimeType = TextPlainMimeType, Signature = null };

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        TxtExtension, "text", "asc", "ascii", "utf8", "utf8bom", "csv", "tsv", "log", "md", "json", "xml", "html", "htm", "css", "svg", "yaml", "yml", "ini"
    };

    /// <summary>
    /// Gets or sets a value indicating whether <c>DetectType</c> reports readable content as plain text for any
    /// requested extension. Defaults to <c>false</c>: the plain-text result is only returned when the requested
    /// extension is a text type, so text content is not accepted as, for example, an image.
    /// </summary>
    public bool AllowTextFallbackForAnyExtension { get; set; }

    /// <summary>
    /// Initializes a <see cref="BaseFileTypeAnalyzer" /> with the provided json definition.
    /// </summary>
    /// <param name="jsonDefinition">The json definition file.</param>
    internal BaseFileTypeAnalyzer(string jsonDefinition)
    {
        lazyFileTypes = new Lazy<IEnumerable<FileTypeInfo>>(() => LoadFileTypes(jsonDefinition).ToList());
    }

    /// <summary>
    /// Retrieve available types that are supported based on the current definitions.
    /// </summary>
    /// <value>The available types.</value>
    public IEnumerable<FileTypeInfo> AvailableTypes => lazyFileTypes.Value;

    /// <summary>
    /// Detect the file type.
    /// </summary>
    /// <param name="inputStream">Input stream to detect file type, if the stream is seekable the stream will be reset upon detecting.</param>
    /// <param name="extension">The extension.</param>
    /// <returns>FileTypeInfo.</returns>
    /// <exception cref="ArgumentNullException">inputStream</exception>
    /// <exception cref="ArgumentException">Thrown when the stream length exceeds <see cref="MaxStreamSize"/>.</exception>
    public FileTypeInfo? DetectType(Stream? inputStream, string extension)
    {
        ArgumentNullException.ThrowIfNull(inputStream);

        if (inputStream.CanSeek && inputStream.Length > MaxStreamSize)
            throw new ArgumentException(
                $"Stream length {inputStream.Length:N0} bytes exceeds the maximum allowed size of {MaxStreamSize:N0} bytes.",
                nameof(inputStream));

        if (inputStream.CanSeek)
            inputStream.Position = 0;

        // Read until the end of the stream: a non-seekable stream has no Length, and one Read call may return fewer
        // bytes than requested. The size limit is enforced while reading.
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = inputStream.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + read > MaxStreamSize)
                throw new ArgumentException(
                    $"Stream exceeds the maximum allowed size of {MaxStreamSize:N0} bytes.",
                    nameof(inputStream));

            buffer.Write(chunk, 0, read);
        }

        if (inputStream.CanSeek)
            inputStream.Position = 0;

        return DetectType(buffer.ToArray(), extension);
    }

    /// <summary>
    /// Detect the file type.
    /// </summary>
    /// <param name="fileContent">The file contents to check.</param>
    /// <param name="extension">The extension.</param>
    /// <returns>FileTypeInfo.</returns>
    /// <exception cref="ArgumentNullException">fileContent</exception>
    /// <exception cref="ArgumentException">input must not be empty</exception>
    public FileTypeInfo? DetectType(byte[]? fileContent, string extension)
    {
        ArgumentNullException.ThrowIfNull(fileContent);

        if (fileContent.Length == 0)
            throw new ArgumentException("input must not be empty", nameof(fileContent));

        // iterate over each type and determine if we have a match based on file signature.
        var matchedType = AvailableTypes
            .Where(q => MatchesExtension(q, extension))
            .ToList()
            .EnsureNotNull()
            .FirstOrDefault(fileTypeInfo => IsMatchingType(fileContent, fileTypeInfo));

        if (matchedType is not null)
            return matchedType;

        if (!AllowTextFallbackForAnyExtension && !IsTextExtension(extension))
            return null;

        if (IsAscii(fileContent))
            return asciiFileType;

        if (IsUTF8(fileContent, out bool hasBOM))
            return hasBOM ? utf8FileTypeWithBOM : utf8FileType;

        return null;
    }

    /// <summary>
    /// Retrieve extensions that are supported based on the current definitions.
    /// </summary>
    /// <returns>IEnumerable&lt;System.String&gt;.</returns>
    public IEnumerable<string> GetAvailableExtensions() =>
        AvailableTypes.Select(t => t.Extension).Distinct();

    /// <summary>
    /// Retrieve mime types that are supported based on the current definitions.
    /// </summary>
    /// <returns>IEnumerable&lt;System.String&gt;.</returns>
    public IEnumerable<string> GetAvailableMimeTypes() =>
        AvailableTypes.Select(t => t.MimeType).Distinct();

    /// <summary>
    /// Gets the MIME type by extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>System.String.</returns>
    public string? GetMimeTypeByExtension(string extension) =>
        AvailableTypes
            .Where(q => MatchesExtension(q, extension))
            .Select(s => s.MimeType)
            .FirstOrDefault();

    /// <summary>
    /// Determines if the file contents are of a specified type.
    /// </summary>
    /// <param name="fileContent">The file contents to examine.</param>
    /// <param name="extensionAliasOrMimeType">The mime- or file type to validate.</param>
    /// <returns><c>true</c> if the specified file content is type; otherwise, <c>false</c>.</returns>
    public bool IsType(byte[] fileContent, string extensionAliasOrMimeType)
    {
        if (AvailableTypes.Where(t =>
                t.Extension.Equals(extensionAliasOrMimeType, StringComparison.OrdinalIgnoreCase) ||
                t.MimeType.Equals(extensionAliasOrMimeType, StringComparison.OrdinalIgnoreCase) ||
                t.Aliases is not null && t.Aliases.Contains(extensionAliasOrMimeType, StringComparer.OrdinalIgnoreCase)).Any(fileTypeInfo => IsMatchingType(fileContent, fileTypeInfo)))
        {
            return true;
        }

        if (extensionAliasOrMimeType.Equals("txt", StringComparison.OrdinalIgnoreCase) ||
            extensionAliasOrMimeType.Equals("text/plain", StringComparison.OrdinalIgnoreCase))
            return IsText(fileContent, out _);

        return false;
    }

    /// <summary>
    /// Determines whether the extension or one of the aliases of a file type equals <paramref name="extension"/>.
    /// Comparison is exact and case-insensitive; a partial extension does not match.
    /// </summary>
    /// <param name="type">The file type.</param>
    /// <param name="extension">The extension.</param>
    /// <returns><c>true</c> if the file type is known by that extension; otherwise, <c>false</c>.</returns>
    private static bool MatchesExtension(FileTypeInfo type, string extension) =>
        !string.IsNullOrEmpty(extension) &&
        (type.Extension.Equals(extension, StringComparison.OrdinalIgnoreCase) ||
         type.Aliases is { } aliases && aliases.Contains(extension, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Determines whether the extension names a text format: a well-known text extension, or a defined type with a
    /// <c>text/*</c> MIME type.
    /// </summary>
    private bool IsTextExtension(string extension) =>
        !string.IsNullOrEmpty(extension) &&
        (TextExtensions.Contains(extension) ||
         AvailableTypes.Any(t => MatchesExtension(t, extension) && t.MimeType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Determines whether [is matching type] [the specified input].
    /// </summary>
    /// <param name="input">The input.</param>
    /// <param name="type">The type.</param>
    /// <returns><c>true</c> if [is matching type] [the specified input]; otherwise, <c>false</c>.</returns>
    private static bool IsMatchingType(byte[] input, FileTypeInfo type)
    {
        // A definition without a signature cannot identify a file; it must not match every file.
        if (type.Header.Length == 0)
            return false;

        // find an initial match based on the header and offset
        var isMatch = FindMatch(input, type.Header, type.Offset);

        // some file types have the same header
        // but different signature in another location, if its one of these determine what the true file type is
        if (isMatch && type.SubHeader is not null)
        {
            // find all indices of matching the 1st byte of the additional sequence
            var matchingIndices = new List<int>();
            for (int i = 0; i < input.Length; i++)
            {
                if (input[i] == type.SubHeader[0])
                    matchingIndices.Add(i);
            }

            // investigate all of them for a match
            foreach (int potentialMatchingIndex in matchingIndices.EnsureNotNull())
            {
                isMatch = FindMatch(input, type.SubHeader, potentialMatchingIndex);

                if (isMatch)
                    break;
            }
        }

        return isMatch;
    }

    /// <summary>
    /// Finds the match.
    /// </summary>
    /// <param name="input">The input.</param>
    /// <param name="searchArray">The search array.</param>
    /// <param name="offset">The offset.</param>
    /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
    private static bool FindMatch(byte[] input, byte[] searchArray, int offset = 0)
    {
        // file isn't long enough to even search the proper index, not a match
        if (input.Length <= offset)
            return false;

        int matchingCount = 0;
        for (var i = 0; i < searchArray.Length; i++)
        {
            // set the offset location
            var calculatedOffset = i + offset;

            if (input.Length <= calculatedOffset)
                break;

            // if file offset is not set to zero, we need to take this into account when comparing.
            // if byte in searchArray is set to null, means this byte is variable, ignore it
            if (searchArray[i] != input[calculatedOffset])
            {
                // if one of the bytes do not match, move on
                matchingCount = 0;
                break;
            }
            matchingCount++;
        }
        return matchingCount == searchArray.Length;
    }

    /// <summary>
    /// Loads the file types from a JSON string definition.
    /// </summary>
    /// <param name="flatFileData">The flat file data containing the JSON array of file type definitions.</param>
    /// <returns>
    /// An <see cref="IEnumerable{T}"/> of <see cref="FileTypeInfo"/> instances parsed from
    /// <paramref name="flatFileData"/>, or an empty list if the JSON cannot be deserialized.
    /// </returns>
    /// <remarks>
    /// Uses <see cref="IoJsonContext"/> (a source-generated <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>)
    /// to avoid reflection-based deserialization, making this method fully AOT-safe.
    /// </remarks>
    private static IEnumerable<FileTypeInfo> LoadFileTypes(string flatFileData)
    {
        if (JsonSerializer.Deserialize(flatFileData, IoJsonContext.Default.IEnumerableFileTypeInfo)
            is IEnumerable<FileTypeInfo> fileTypes)
        {
            return fileTypes;
        }

        return new List<FileTypeInfo>();
    }

    /// <summary>
    /// Determines whether the specified input is text.
    /// </summary>
    /// <param name="input">The input.</param>
    /// <param name="hasBOM">if set to <c>true</c> [has bom].</param>
    /// <returns><c>true</c> if the specified input is text; otherwise, <c>false</c>.</returns>
    private static bool IsText(byte[] input, out bool hasBOM)
    {
        hasBOM = false;

        bool isAscii = IsAscii(input);

        return isAscii || IsUTF8(input, out hasBOM);
    }

    /// <summary>
    /// Determines whether the specified input is ASCII.
    /// </summary>
    /// <param name="input">The input.</param>
    /// <returns><c>true</c> if the specified input is ASCII; otherwise, <c>false</c>.</returns>
    private static bool IsAscii(byte[] input)
    {
        const byte maxAscii = 0x7F;
        return Array.TrueForAll(input, b => b <= maxAscii);
    }

    /// <summary>
    /// Determines whether [is ut f8] [the specified input].
    /// </summary>
    /// <param name="input">The input.</param>
    /// <param name="hasBOM">if set to <c>true</c> [has bom].</param>
    /// <returns><c>true</c> if [is ut f8] [the specified input]; otherwise, <c>false</c>.</returns>
    private static bool IsUTF8(byte[] input, out bool hasBOM)
    {
        var utf8WithBOM = new UTF8Encoding(true, true);
        bool isUTF8 = true;
        byte[] bom = utf8WithBOM.GetPreamble();
        int bomLength = bom.Length;

        hasBOM = false;

        if (input.Length >= bomLength && bom.SequenceEqual(input.Take(bomLength)))
        {
            try
            {
                utf8WithBOM.GetString(input, bomLength, input.Length - bomLength);
                hasBOM = true;
            }
            catch (ArgumentException)
            {
                // not utf8 due to exception
                isUTF8 = false;
            }
        }

        if (isUTF8 && !hasBOM)
        {
            var utf8WithoutBOM = new UTF8Encoding(false, true);
            try
            {
                utf8WithoutBOM.GetString(input, 0, input.Length);
                isUTF8 = true;
            }
            catch (ArgumentException)
            {
                isUTF8 = false;
            }
        }

        return isUTF8;
    }
}