using ISynergy.Framework.Core.Validation;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Windows.Storage;
using Windows.Storage.Streams;

namespace ISynergy.Framework.UI.Extensions;

/// <summary>
/// Class SettingsStorageExtensions.
/// </summary>
public static class SettingsStorageExtensions
{
    /// <summary>
    /// The file extension
    /// </summary>
    private const string _jsonExtension = ".json";

    private static readonly JsonSerializerOptions CachedJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Gets the name of the file.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>System.String.</returns>
    private static string GetJsonFileName(string name) => $"{name}.{_jsonExtension}";

    /// <summary>
    /// save as an asynchronous operation.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="folder">The folder.</param>
    /// <param name="name">The name.</param>
    /// <param name="content">The content.</param>
    [RequiresUnreferencedCode("JSON serialization and deserialization might require types that cannot be statically analyzed. Make sure all of the required types are preserved, or use a serializer configured with a JsonSerializerContext.")]
    [RequiresDynamicCode("JSON serialization and deserialization might require types that cannot be statically analyzed and might need runtime code generation. Use System.Text.Json source generation for native AOT applications.")]
    public static async Task SaveAsync<T>(this StorageFolder folder, string name, T content)
    {
        var file = await folder.CreateFileAsync(GetJsonFileName(name), CreationCollisionOption.ReplaceExisting);
        var fileContent = JsonSerializer.Serialize(content);

        await FileIO.WriteTextAsync(file, fileContent);
    }

    /// <summary>
    /// save as an asynchronous operation.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="settings">The settings.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    [RequiresUnreferencedCode("JSON serialization and deserialization might require types that cannot be statically analyzed. Make sure all of the required types are preserved, or use a serializer configured with a JsonSerializerContext.")]
    [RequiresDynamicCode("JSON serialization and deserialization might require types that cannot be statically analyzed and might need runtime code generation. Use System.Text.Json source generation for native AOT applications.")]
    public static Task SaveAsync<T>(this ApplicationDataContainer settings, string key, T value) // NOSONAR
    {
        settings.SaveString(key, JsonSerializer.Serialize(value));
        return Task.CompletedTask;
    }

    /// <summary>
    /// Saves <paramref name="content"/> as a JSON file in the folder. Trim- and AOT-safe: the serializer comes from
    /// <paramref name="typeInfo"/>, a source-generated <c>JsonSerializerContext</c>, so no types are found by reflection.
    /// </summary>
    /// <typeparam name="T">The type of the content.</typeparam>
    /// <param name="folder">The folder.</param>
    /// <param name="name">The name of the file, without the extension.</param>
    /// <param name="content">The content.</param>
    /// <param name="typeInfo">The source-generated type information for <typeparamref name="T"/>.</param>
    public static async Task SaveAsync<T>(this StorageFolder folder, string name, T content, JsonTypeInfo<T> typeInfo)
    {
        var file = await folder.CreateFileAsync(GetJsonFileName(name), CreationCollisionOption.ReplaceExisting);
        var fileContent = JsonSerializer.Serialize(content, typeInfo);

        await FileIO.WriteTextAsync(file, fileContent);
    }

    /// <summary>
    /// read as an asynchronous operation.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="folder">The folder.</param>
    /// <param name="name">The name.</param>
    /// <returns>T.</returns>
    [RequiresUnreferencedCode("JSON serialization and deserialization might require types that cannot be statically analyzed. Make sure all of the required types are preserved, or use a serializer configured with a JsonSerializerContext.")]
    [RequiresDynamicCode("JSON serialization and deserialization might require types that cannot be statically analyzed and might need runtime code generation. Use System.Text.Json source generation for native AOT applications.")]
    public static async Task<T?> ReadAsync<T>(this StorageFolder folder, string name)
    {
        if (!File.Exists(Path.Combine(folder.Path, GetJsonFileName(name))))
        {
            return default;
        }

        var file = await folder.GetFileAsync(GetJsonFileName(name));
        var fileContent = await FileIO.ReadTextAsync(file);

        return JsonSerializer.Deserialize<T>(fileContent, CachedJsonOptions);
    }

    /// <summary>
    /// read as an asynchronous operation.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="settings">The settings.</param>
    /// <param name="key">The key.</param>
    /// <returns>T.</returns>
    [RequiresUnreferencedCode("JSON serialization and deserialization might require types that cannot be statically analyzed. Make sure all of the required types are preserved, or use a serializer configured with a JsonSerializerContext.")]
    [RequiresDynamicCode("JSON serialization and deserialization might require types that cannot be statically analyzed and might need runtime code generation. Use System.Text.Json source generation for native AOT applications.")]
    public static Task<T?> ReadAsync<T>(this ApplicationDataContainer settings, string key) // NOSONAR
    {
        if (settings.Values.TryGetValue(key, out var obj))
        {
            return Task.FromResult(JsonSerializer.Deserialize<T>((string)obj, CachedJsonOptions));
        }

        return Task.FromResult<T?>(default);
    }

    /// <summary>
    /// Reads a JSON file from the folder. Trim- and AOT-safe: the deserializer comes from <paramref name="typeInfo"/>.
    /// </summary>
    /// <typeparam name="T">The type of the content.</typeparam>
    /// <param name="folder">The folder.</param>
    /// <param name="name">The name of the file, without the extension.</param>
    /// <param name="typeInfo">The source-generated type information for <typeparamref name="T"/>.</param>
    /// <returns>The content, or the default value when the file does not exist.</returns>
    public static async Task<T?> ReadAsync<T>(this StorageFolder folder, string name, JsonTypeInfo<T> typeInfo)
    {
        if (!File.Exists(Path.Combine(folder.Path, GetJsonFileName(name))))
        {
            return default;
        }

        var file = await folder.GetFileAsync(GetJsonFileName(name));
        var fileContent = await FileIO.ReadTextAsync(file);

        return JsonSerializer.Deserialize(fileContent, typeInfo);
    }

    /// <summary>
    /// Saves the string.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public static void SaveString(this ApplicationDataContainer settings, string key, string value)
    {
        settings.Values[key] = value;
    }

    /// <summary>
    /// save file as an asynchronous operation.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="content">The content.</param>
    /// <param name="fileName">Name of the file.</param>
    /// <param name="options">The options.</param>
    /// <returns>StorageFile.</returns>
    /// <exception cref="ArgumentNullException">content</exception>
    /// <exception cref="ArgumentException">ExceptionSettingsStorageExtensionsFileNameIsNullOrEmpty".GetLocalized() - fileName</exception>
    public static async Task<StorageFile> SaveFileAsync(this StorageFolder folder, byte[] content, string fileName, CreationCollisionOption options = CreationCollisionOption.ReplaceExisting)
    {
        Argument.IsNotNull(content);
        Argument.IsNotNullOrEmpty(fileName);

        var storageFile = await folder.CreateFileAsync(fileName, options);
        await FileIO.WriteBytesAsync(storageFile, content);
        return storageFile;
    }

    /// <summary>
    /// read file as an asynchronous operation.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="fileName">Name of the file.</param>
    /// <returns>System.Byte[].</returns>
    public static async Task<byte[]?> ReadFileAsync(this StorageFolder folder, string fileName)
    {
        var item = await folder.TryGetItemAsync(fileName).AsTask();

        if ((item is not null) && item.IsOfType(StorageItemTypes.File))
        {
            var storageFile = await folder.GetFileAsync(fileName);
            var content = await storageFile.ReadBytesAsync();
            return content;
        }

        return null;
    }

    /// <summary>
    /// read bytes as an asynchronous operation.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns>System.Byte[].</returns>
    public static async Task<byte[]?> ReadBytesAsync(this StorageFile file)
    {
        if (file is not null)
        {
            using IRandomAccessStream stream = await file.OpenReadAsync();
            using var reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync((uint)stream.Size);
            var bytes = new byte[stream.Size];
            reader.ReadBytes(bytes);
            return bytes;
        }

        return null;
    }
}
