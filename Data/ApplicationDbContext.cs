using Assignment_1.Models;
using Microsoft.EntityFrameworkCore;

namespace Assignment_1.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Event> Events { get; set; } = null!;

        public DbSet<Attendee> Attendees { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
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
            });
        }
    }
}
