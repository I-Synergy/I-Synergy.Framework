using ISynergy.Framework.AspNetCore.Notifications.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ISynergy.Framework.AspNetCore.Notifications.Configurations;

/// <summary>
/// The table of <see cref="Notification"/>.
/// </summary>
internal sealed class NotificationConfiguration(string? schema) : IEntityTypeConfiguration<Notification>
{
    /// <summary>The longest code of an application.</summary>
    public const int ApplicationLength = 64;

    /// <summary>The longest version.</summary>
    public const int VersionLength = 43;

    /// <summary>The longest address of a page.</summary>
    public const int UrlLength = 1024;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications", schema);
        builder.HasKey(notification => notification.NotificationId);
        builder.Property(notification => notification.NotificationId).ValueGeneratedNever();

        builder.Property(notification => notification.Application).HasMaxLength(ApplicationLength);
        builder.Property(notification => notification.OlderThanVersion).HasMaxLength(VersionLength);
        builder.Property(notification => notification.ActionUrl).HasMaxLength(UrlLength);

        // The open notifications are read by period, and the list in the console by newest first.
        builder.HasIndex(notification => notification.EndsAt);
        builder.HasIndex(notification => notification.CreatedAt);

        builder.HasMany(notification => notification.Translations)
            .WithOne()
            .HasForeignKey(translation => translation.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(notification => notification.Recipients)
            .WithOne(recipient => recipient.Notification)
            .HasForeignKey(recipient => recipient.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
