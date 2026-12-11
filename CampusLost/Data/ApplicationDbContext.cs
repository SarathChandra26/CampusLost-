using CampusLost.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CampusLost.Data;

/// <summary>
/// Entity Framework Core database context combining ASP.NET Core Identity tables
/// with CampusLost domain tables (Items, Categories, Locations, Claims, Notifications).
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Item> Items => Set<Item>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Configure Item relationships
        builder.Entity<Item>(entity =>
        {
            entity.HasOne(i => i.User)
                .WithMany(u => u.ReportedItems)
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Category)
                .WithMany(c => c.Items)
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Location)
                .WithMany(l => l.Items)
                .HasForeignKey(i => i.LocationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(i => new { i.ItemType, i.Status });
            entity.HasIndex(i => i.CreatedAt);
        });

        // Configure Claim relationships (Restrict on ClaimantUser avoids SQL Server multiple cascade paths)
        builder.Entity<Claim>(entity =>
        {
            entity.HasOne(c => c.Item)
                .WithMany(i => i.Claims)
                .HasForeignKey(c => c.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.ClaimantUser)
                .WithMany(u => u.SubmittedClaims)
                .HasForeignKey(c => c.ClaimantUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => c.Status);
        });

        // Configure Notification relationships
        builder.Entity<Notification>(entity =>
        {
            entity.HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(n => new { n.UserId, n.IsRead });
        });
    }
}
