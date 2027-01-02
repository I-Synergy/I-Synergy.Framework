using ISynergy.Framework.AspNetCore.Notifications.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ISynergy.Framework.AspNetCore.Notifications.Configurations;

/// <summary>
/// The table of <see cref="NotificationDevice"/>.
/// </summary>
internal sealed class NotificationDeviceConfiguration(string? schema) : IEntityTypeConfiguration<NotificationDevice>
{
    /// <summary>The longest token or address of a push service.</summary>
    public const int AddressLength = 2048;

    /// <summary>The longest key of a browser.</summary>
    public const int KeyLength = 128;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<NotificationDevice> builder)
    {
        builder.ToTable("notification_devices", schema);
        builder.HasKey(device => device.DeviceId);
        builder.Property(device => device.DeviceId).ValueGeneratedNever();

        builder.Property(device => device.Application).HasMaxLength(NotificationConfiguration.ApplicationLength);
        builder.Property(device => device.Address).HasMaxLength(AddressLength);
        builder.Property(device => device.AddressHash).HasMaxLength(64);
        builder.Property(device => device.PublicKey).HasMaxLength(KeyLength);
        builder.Property(device => device.Secret).HasMaxLength(KeyLength);
        builder.Property(device => device.Version).HasMaxLength(NotificationConfiguration.VersionLength);
        builder.Property(device => device.Language).HasMaxLength(NotificationTranslationConfiguration.LanguageLength);

        builder.HasIndex(device => device.UserId);
        builder.HasIndex(device => device.AddressHash);
        builder.HasIndex(device => device.SeenAt);
    }
}
