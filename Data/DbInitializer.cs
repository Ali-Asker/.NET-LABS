using Assignment_1.Models;
using Microsoft.EntityFrameworkCore;

namespace Assignment_1.Data
{
    public static class DbInitializer
    {
        public static void Initialize(ApplicationDbContext context)
        {
            // Creates the database if it doesn't exist and applies any pending
            // migrations (InitialCreate creates the Events and Attendees tables).
            context.Database.Migrate();

            // Only seed an empty database so app restarts don't create duplicates.
            if (context.Events.Any())
            {
                return;
            }

            var events = new Event[]
            {
                new Event
                {
                    Title = "Career Fair",
                    Description = "Meet employers from across Ottawa, bring your resume and learn about co-op and full-time opportunities.",
                    Date = new DateTime(2027, 1, 20, 10, 0, 0),
                    Location = "Gym",
                    Attendees = new List<Attendee>
                    {
                        new Attendee { Name = "Alice Smith", Email = "alice@example.com" },
                        new Attendee { Name = "Bob Jones", Email = "bob@example.com" }
                    }
                },
                new Event
                {
                    Title = "Tech Talk",
                    Description = "An afternoon talk on cloud-native web apps with ASP.NET Core, Azure SQL Database and Azure Blob Storage.",
                    Date = new DateTime(2027, 1, 27, 14, 0, 0),
                    Location = "Auditorium",
                    Attendees = new List<Attendee>
                    {
                        new Attendee { Name = "Maria Garcia", Email = "maria@example.com" },
                        new Attendee { Name = "Wei Chen", Email = "wei@example.com" }
                    }
                },
                new Event
                {
                    Title = "Hack Night",
                    Description = "Team up and build something in one evening. Pizza, prizes and mentors included.",
                    Date = new DateTime(2027, 2, 5, 18, 0, 0),
                    Location = "Library",
                    Attendees = new List<Attendee>
                    {
                        new Attendee { Name = "Aisha Khan", Email = "aisha@example.com" },
                        new Attendee { Name = "Liam Brown", Email = "liam@example.com" }
                    }
                }
            };

            context.Events.AddRange(events);
            context.SaveChanges();
        }
    }
}
