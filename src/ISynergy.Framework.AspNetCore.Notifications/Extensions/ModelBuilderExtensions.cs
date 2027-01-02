using ISynergy.Framework.AspNetCore.Notifications.Configurations;
using ISynergy.Framework.AspNetCore.Notifications.Entities;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.AspNetCore.Notifications.Extensions;

/// <summary>
/// Adds the tables of the notifications to the database context of the application.
/// </summary>
public static class ModelBuilderExtensions
{
    /// <summary>What EF Core needs to keep of an entity when the application is trimmed.</summary>
    private const DynamicallyAccessedMemberTypes EntityMembers =
        DynamicallyAccessedMemberTypes.PublicConstructors
        | DynamicallyAccessedMemberTypes.NonPublicConstructors
        | DynamicallyAccessedMemberTypes.PublicFields
        | DynamicallyAccessedMemberTypes.NonPublicFields
        | DynamicallyAccessedMemberTypes.PublicProperties
        | DynamicallyAccessedMemberTypes.NonPublicProperties
        | DynamicallyAccessedMemberTypes.Interfaces;

    /// <summary>
    /// Adds the tables <c>notifications</c>, <c>notification_translations</c>, <c>notification_recipients</c>,
    /// <c>notification_devices</c> and <c>notification_keys</c>. Call it from <c>OnModelCreating</c> and add a
    /// migration. Without a table of users, remove the rows of a deleted user yourself.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="schema">The schema of the tables, or <see langword="null"/> for the default schema.</param>
    /// <returns>The model builder.</returns>
    public static ModelBuilder ApplyNotifications(this ModelBuilder modelBuilder, string? schema = null)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        return modelBuilder
            .ApplyConfiguration(new NotificationConfiguration(schema))
            .ApplyConfiguration(new NotificationTranslationConfiguration(schema))
            .ApplyConfiguration(new NotificationRecipientConfiguration(schema))
            .ApplyConfiguration(new NotificationDeviceConfiguration(schema))
            .ApplyConfiguration(new NotificationKeyConfiguration(schema));
    }

    /// <summary>
    /// Adds the tables and ties them to the users: deleting a user also deletes what the user received and confirmed, and
    /// the devices on which the user is signed in.
    /// </summary>
    /// <typeparam name="TUser">The entity of the users, with a <see cref="Guid"/> as its key.</typeparam>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="schema">The schema of the tables, or <see langword="null"/> for the default schema.</param>
    /// <returns>The model builder.</returns>
    public static ModelBuilder ApplyNotifications<[DynamicallyAccessedMembers(EntityMembers)] TUser>(this ModelBuilder modelBuilder, string? schema = null)
        where TUser : class
    {
        modelBuilder.ApplyNotifications(schema);

        modelBuilder.Entity<NotificationRecipient>()
            .HasOne<TUser>()
            .WithMany()
            .HasForeignKey(recipient => recipient.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<NotificationDevice>()
            .HasOne<TUser>()
            .WithMany()
            .HasForeignKey(device => device.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        return modelBuilder;
    }
}
