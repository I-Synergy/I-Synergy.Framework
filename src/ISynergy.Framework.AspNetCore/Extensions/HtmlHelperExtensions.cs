using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;
using System.Text.Encodings.Web;

namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// Class HtmlHelperExtensions.
/// </summary>
public static class HtmlHelperExtensions
{
    /// <summary>
    /// Gets the type of the file content.
    /// </summary>
    /// <param name="pathOrExtension">A file name, or an extension with or without the leading dot.</param>
    /// <returns>System.String.</returns>
    /// <exception cref="ArgumentException">Unknown file type</exception>
    private static string GetFileContentType(string pathOrExtension)
    {
        var extension = pathOrExtension.Contains('.') ? Path.GetExtension(pathOrExtension) : "." + pathOrExtension;

        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => throw new ArgumentException("Unknown file type", nameof(pathOrExtension)),
        };
    }

    /// <summary>
    /// Inlines the image asynchronous.
    /// </summary>
    /// <param name="html">The HTML.</param>
    /// <param name="path">The path.</param>
    /// <param name="image">The image.</param>
    /// <param name="extension">The extension.</param>
    /// <param name="attributes">
    /// Optional HTML attributes as a dictionary. Prefer this overload over the <c>object?</c> overload for AOT-safe publishing.
    /// Attribute names must be valid HTML names; values are HTML-encoded.
    /// </param>
    /// <returns>HtmlString.</returns>
    /// <exception cref="ArgumentException">An attribute name is not a valid HTML name, or the file type is unknown.</exception>
    public static HtmlString InlineImageAsync(this IHtmlHelper html, string path, byte[] image, string extension, IDictionary<string, object?>? attributes)
    {
        if (image is not null && !string.IsNullOrWhiteSpace(extension))
        {
            return ConvertArrayToHtmlString(image, GetFileContentType(extension), attributes);
        }

        var contentType = GetFileContentType(path);

        if (html.ViewContext.HttpContext.RequestServices.GetService<IWebHostEnvironment>() is IWebHostEnvironment env)
        {
            using var stream = env.WebRootFileProvider.GetFileInfo(path).CreateReadStream();
            var buffer = new byte[stream.Length];

            stream.ReadExactly(buffer);
            return ConvertArrayToHtmlString(buffer, contentType, attributes);
        }

        return new HtmlString(string.Empty);
    }

    /// <summary>
    /// Inlines the image asynchronous.
    /// </summary>
    /// <param name="html">The HTML.</param>
    /// <param name="path">The path.</param>
    /// <param name="image">The image.</param>
    /// <param name="extension">The extension.</param>
    /// <param name="attributes">
    /// Optional HTML attributes as an anonymous object. This overload uses runtime reflection and is not AOT-safe.
    /// Prefer the <see cref="InlineImageAsync(IHtmlHelper, string, byte[], string, IDictionary{string, object?}?)"/> overload instead.
    /// </param>
    /// <returns>HtmlString.</returns>
    [RequiresUnreferencedCode("Uses runtime reflection over an arbitrary attributes object; use the IDictionary<string, object?> overload when trimming.")]
    public static HtmlString InlineImageAsync(this IHtmlHelper html, string path, byte[] image, string extension, object? attributes = null)
    {
        if (attributes is IDictionary<string, object?> dict)
        {
            return InlineImageAsync(html, path, image, extension, dict);
        }

        if (image is not null && !string.IsNullOrWhiteSpace(extension))
        {
            return ConvertArrayToHtmlStringWithReflection(image, GetFileContentType(extension), attributes);
        }

        var contentType = GetFileContentType(path);

        if (html.ViewContext.HttpContext.RequestServices.GetService<IWebHostEnvironment>() is IWebHostEnvironment env)
        {
            using var stream = env.WebRootFileProvider.GetFileInfo(path).CreateReadStream();
            var buffer = new byte[stream.Length];

            stream.ReadExactly(buffer);
            return ConvertArrayToHtmlStringWithReflection(buffer, contentType, attributes);
        }

        return new HtmlString(string.Empty);
    }

    /// <summary>
    /// Converts the array to HTML string using a dictionary of attributes (AOT-safe).
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="contentType">Type of the content.</param>
    /// <param name="attributes">The attributes dictionary.</param>
    /// <returns>HtmlString.</returns>
    private static HtmlString ConvertArrayToHtmlString(byte[] array, string contentType, IDictionary<string, object?>? attributes)
    {
        var base64 = Convert.ToBase64String(array);

        var attrs = (attributes is null) ? string.Empty : FormatAttributes(attributes);

        var img = $"<img src=\"data:{contentType};base64,{base64}\" {attrs}/>";

        return new HtmlString(img);
    }

    /// <summary>
    /// Converts the array to HTML string using runtime reflection over an arbitrary object (not AOT-safe).
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="contentType">Type of the content.</param>
    /// <param name="attributes">The attributes object.</param>
    /// <returns>HtmlString.</returns>
    [RequiresUnreferencedCode("Uses runtime reflection over an arbitrary attributes object; use the IDictionary<string, object?> overload when trimming.")]
    private static HtmlString ConvertArrayToHtmlStringWithReflection(byte[] array, string contentType, object? attributes)
    {
        var base64 = Convert.ToBase64String(array);

        var props = attributes?.GetType().GetProperties().ToDictionary(x => x.Name, x => x.GetValue(attributes));

        var attrs = (props is null) ? string.Empty : FormatAttributes(props);

        var img = $"<img src=\"data:{contentType};base64,{base64}\" {attrs}/>";

        return new HtmlString(img);
    }

    /// <summary>
    /// Formats attributes as name="value" pairs. Names are checked, because a name is written unencoded; values are HTML-encoded.
    /// </summary>
    /// <param name="attributes">The attributes.</param>
    /// <returns>The attribute text.</returns>
    /// <exception cref="ArgumentException">An attribute name is not a valid HTML name.</exception>
    private static string FormatAttributes(IEnumerable<KeyValuePair<string, object?>> attributes)
    {
        var formatted = new List<string>();

        foreach (var attribute in attributes)
        {
            if (!IsValidAttributeName(attribute.Key))
                throw new ArgumentException($"'{attribute.Key}' is not a valid HTML attribute name.", nameof(attributes));

            formatted.Add($"{attribute.Key}=\"{HtmlEncoder.Default.Encode(attribute.Value?.ToString() ?? string.Empty)}\"");
        }

        return string.Join(" ", formatted);
    }

    internal static bool IsValidAttributeName(string name)
    {
        if (string.IsNullOrEmpty(name) || !(char.IsAsciiLetter(name[0]) || name[0] is '_' or ':'))
            return false;

        return name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or ':' or '.');
    }
}
