using ISynergy.Framework.AspNetCore.Notifications.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ISynergy.Framework.AspNetCore.Notifications.Configurations;

/// <summary>
/// The table of <see cref="NotificationRecipient"/>.
/// </summary>
internal sealed class NotificationRecipientConfiguration(string? schema) : IEntityTypeConfiguration<NotificationRecipient>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<NotificationRecipient> builder)
    {
        builder.ToTable("notification_recipients", schema);
        builder.HasKey(recipient => new { recipient.NotificationId, recipient.UserId });

        // Every application asks for the rows of its own user.
        builder.HasIndex(recipient => recipient.UserId);
    }
}
