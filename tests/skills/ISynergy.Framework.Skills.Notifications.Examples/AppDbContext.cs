using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ISynergy.Framework.Skills.Notifications.Examples;

#region notifications.server.context
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyNotifications<AppUser>();
}
#endregion
