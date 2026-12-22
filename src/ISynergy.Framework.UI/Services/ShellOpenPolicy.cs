using System.IO;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Decides which files may be opened with the operating system shell (<c>UseShellExecute = true</c>).
/// </summary>
/// <remarks>
/// Shell-opening a file runs its default handler, so executable and script types must never be opened
/// from downloaded or user-supplied paths. The default blocklist covers executables, scripts, installers,
/// disk images, shortcuts, control panel items, macro-enabled Office documents and web content such as HTML and SVG. Apps that need to open one of these types explicitly pass it to the
/// allowed list in the constructor, which overrides the blocklist for that extension only. Apps can add
/// further blocked types through the additional blocked list in the constructor.
/// </remarks>
public sealed class ShellOpenPolicy
{
    private static readonly char[] PathSeparators = ['/', '\\'];

    private static readonly string[] DefaultBlockedExtensions =
    [
        ".exe", ".com", ".scr", ".pif", ".cpl", ".dll", ".ocx", ".sys", ".drv",
        ".bat", ".cmd", ".ps1", ".psm1", ".psd1", ".ps1xml", ".psc1", ".cdxml", ".msh", ".msh1", ".msh2", ".mshxml",
        ".vbs", ".vbe", ".vb", ".js", ".jse", ".ws", ".wsf", ".wsc", ".wsh", ".hta", ".sct", ".sh", ".bash",
        ".msi", ".msp", ".mst", ".msix", ".msixbundle", ".appx", ".appxbundle", ".msc",
        ".lnk", ".url", ".website", ".appref-ms", ".application", ".gadget", ".diagcab", ".diagpkg",
        ".jar", ".jnlp", ".reg", ".inf", ".scf", ".isp", ".ins", ".xbap", ".xll",
        // Scripts for other interpreters and shells.
        ".py", ".pyw", ".pyc", ".pyz", ".pyzw", ".pl", ".rb", ".php", ".ps2", ".ps2xml", ".psc2", ".pssc",
        ".zsh", ".ksh", ".csh", ".fish", ".command", ".tool", ".scpt", ".applescript",
        // Installers, packages and application shortcuts.
        ".appinstaller", ".msu", ".ppkg", ".app", ".pkg", ".mpkg", ".deb", ".rpm", ".apk", ".appimage", ".run",
        ".workflow", ".desktop", ".webloc", ".inetloc", ".fileloc", ".terminal", ".mobileconfig", ".flatpakref",
        // Disk images and sandbox configurations.
        ".iso", ".img", ".dmg", ".vhd", ".vhdx", ".wsb",
        // Settings, search, theme and help files that can start programs or remote requests.
        ".settingcontent-ms", ".library-ms", ".search-ms", ".searchconnector-ms", ".theme", ".themepack",
        ".deskthemepack", ".chm", ".hlp", ".iqy", ".rqy", ".dqy", ".oqy", ".slk",
        // Macro-enabled Office documents, add-ins and databases.
        ".docm", ".dotm", ".xlsm", ".xltm", ".xlsb", ".xlam", ".xla", ".pptm", ".potm", ".ppsm", ".ppam", ".ppa",
        ".sldm", ".wll", ".ade", ".adp", ".accda", ".accdb", ".accde", ".accdr", ".mda", ".mdb", ".mde",
        // Web content, which runs script when opened in a browser.
        ".html", ".htm", ".xhtml", ".xht", ".shtml", ".mht", ".mhtml", ".svg", ".svgz",
    ];

    private readonly HashSet<string> _blockedExtensions;
    private readonly HashSet<string> _allowedExtensions;

    /// <summary>
    /// Gets or sets the policy used when no policy is passed explicitly. Replace it at startup to change the default for the app.
    /// </summary>
    public static ShellOpenPolicy Default { get; set; } = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ShellOpenPolicy"/> class with the default blocklist.
    /// </summary>
    public ShellOpenPolicy()
        : this(null, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ShellOpenPolicy"/> class.
    /// </summary>
    /// <param name="additionalBlockedExtensions">Extra extensions that are never shell-opened (added to the default blocklist).</param>
    /// <param name="allowedExtensions">Extensions that may be shell-opened even when they are in the default blocklist. Explicit opt-in only.</param>
    public ShellOpenPolicy(IEnumerable<string>? additionalBlockedExtensions, IEnumerable<string>? allowedExtensions)
    {
        _allowedExtensions = new HashSet<string>(
            (allowedExtensions ?? []).Select(NormalizeExtension),
            StringComparer.OrdinalIgnoreCase);

        _blockedExtensions = new HashSet<string>(DefaultBlockedExtensions, StringComparer.OrdinalIgnoreCase);

        if (additionalBlockedExtensions is not null)
        {
            foreach (var extension in additionalBlockedExtensions)
            {
                _blockedExtensions.Add(NormalizeExtension(extension));
            }
        }

        _blockedExtensions.ExceptWith(_allowedExtensions);
    }

    /// <summary>
    /// Gets the extensions that are never shell-opened under this policy.
    /// </summary>
    public IReadOnlyCollection<string> BlockedExtensions => _blockedExtensions;

    /// <summary>
    /// Gets the extensions that were explicitly allowed under this policy.
    /// </summary>
    public IReadOnlyCollection<string> AllowedExtensions => _allowedExtensions;

    /// <summary>
    /// Determines whether the file at <paramref name="path"/> may be opened with the shell.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns><c>true</c> when the extension is not blocked; otherwise <c>false</c>.</returns>
    public bool IsShellOpenAllowed(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Windows ignores trailing dots and spaces, so "setup.exe." runs as "setup.exe".
        var trimmed = path.TrimEnd(' ', '.');
        var fileName = Path.GetFileName(trimmed);

        // An NTFS alternate data stream ("name.exe:stream.txt") hides the real type behind a visible extension.
        if (fileName.Contains(':', StringComparison.Ordinal))
            return false;

        var extension = Path.GetExtension(trimmed);

        return string.IsNullOrEmpty(extension) || !_blockedExtensions.Contains(extension);
    }

    /// <summary>
    /// Reduces a file name to its last path segment and replaces invalid file name characters, so that a
    /// download name cannot carry directory components such as <c>..\..\evil.exe</c>.
    /// </summary>
    /// <param name="fileName">The requested file name.</param>
    /// <returns>The safe file name, or an empty string when nothing usable remains.</returns>
    public static string GetSafeFileName(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);

        // Colons are replaced first so that a volume prefix ("C:") cannot be mistaken for part of the path.
        // Both separators are split explicitly, so the result does not depend on the host platform.
        var name = fileName.Replace(':', '_').Split(PathSeparators)[^1];

        if (name is "." or "..")
            return string.Empty;

        var invalid = Path.GetInvalidFileNameChars();

        return string.Concat(name.Select(c => Array.IndexOf(invalid, c) >= 0 ? '_' : c));
    }

    private static string NormalizeExtension(string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);

        var value = extension.Trim().ToLowerInvariant();

        return value.StartsWith('.') ? value : "." + value;
    }
}
