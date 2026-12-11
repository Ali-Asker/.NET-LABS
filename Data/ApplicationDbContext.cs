using Assignment_1.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Assignment_1.Data
{
    // Extends IdentityDbContext so the same Azure SQL database also holds the ASP.NET Core Identity tables
    // (AspNetUsers, AspNetRoles, AspNetUserRoles, ...) next to Events and Attendees.
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Event> Events { get; set; } = null!;

        public DbSet<Attendee> Attendees { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Must run first: it configures the Identity tables.
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Event>(entity =>
            {
                // One event has many attendees. Deleting an event also deletes its attendees.
                entity.HasMany(e => e.Attendees)
                      .WithOne(a => a.Event)
                      .HasForeignKey(a => a.EventId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Attendee>(entity =>
            {
                // The string Id holds a GUID ("xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx" = 36 characters).
                entity.Property(a => a.Id).HasMaxLength(36);

                // The same email address can only be signed up once per event.
                entity.HasIndex(a => new { a.EventId, a.Email }).IsUnique();

                // A user can only register once per event. UserId is nullable (attendees added by an Organizer
                // have none), so SQL Server makes this a filtered index: WHERE [UserId] IS NOT NULL.
                entity.HasIndex(a => new { a.EventId, a.UserId }).IsUnique();
            });
        }
    }
}
