namespace ISynergy.Framework.Core.Serializers;

/// <summary>
/// Payload with one enum property, used by the serializer tests.
/// </summary>
public sealed class SerializerPayload
{
    public SerializerStatus Status { get; set; }

    public string Name { get; set; } = string.Empty;
}
