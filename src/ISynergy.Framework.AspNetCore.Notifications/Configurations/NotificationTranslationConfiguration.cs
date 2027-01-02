using ISynergy.Framework.AspNetCore.Notifications.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ISynergy.Framework.AspNetCore.Notifications.Configurations;

/// <summary>
/// The table of <see cref="NotificationTranslation"/>.
/// </summary>
internal sealed class NotificationTranslationConfiguration(string? schema) : IEntityTypeConfiguration<NotificationTranslation>
{
    /// <summary>The longest language code.</summary>
    public const int LanguageLength = 8;

    /// <summary>The longest title.</summary>
    public const int TitleLength = 100;

    /// <summary>The longest message.</summary>
    public const int BodyLength = 1000;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<NotificationTranslation> builder)
    {
        builder.ToTable("notification_translations", schema);
        builder.HasKey(translation => new { translation.NotificationId, translation.Language });

        builder.Property(translation => translation.Language).HasMaxLength(LanguageLength);
        builder.Property(translation => translation.Title).HasMaxLength(TitleLength);
        builder.Property(translation => translation.Body).HasMaxLength(BodyLength);
    }
}
