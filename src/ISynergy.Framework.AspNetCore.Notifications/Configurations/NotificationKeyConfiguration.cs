using ISynergy.Framework.AspNetCore.Notifications.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ISynergy.Framework.AspNetCore.Notifications.Configurations;

/// <summary>
/// The table of <see cref="NotificationKey"/>.
/// </summary>
internal sealed class NotificationKeyConfiguration(string? schema) : IEntityTypeConfiguration<NotificationKey>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<NotificationKey> builder)
    {
        builder.ToTable("notification_keys", schema);
        builder.HasKey(key => key.Name);

        builder.Property(key => key.Name).HasMaxLength(64);
        builder.Property(key => key.Value).HasMaxLength(4000);
    }
}
