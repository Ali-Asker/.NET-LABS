using Assignment_1.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Assignment_1.Data
{
    public static class DbInitializer
    {
        // Test accounts (one per role). Log in with these to try the app.
        public const string OrganizerEmail = "organizer@example.com";
        public const string OrganizerPassword = "Organizer123!";
        public const string AttendeeEmail = "attendee@example.com";
        public const string AttendeePassword = "Attendee123!";

        public static async Task InitializeAsync(IServiceProvider services)
        {
            var context = services.GetRequiredService<ApplicationDbContext>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();

            // Creates the database if it doesn't exist and applies any pending migrations
            // (Events/Attendees tables, the Identity tables, Attendee.UserId and Event.OrganizerUserId).
            await context.Database.MigrateAsync();

            // 1. Roles: Organizer and Attendee.
            foreach (var role in Roles.All)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 2. One test user per role.
            var organizer = await EnsureUserAsync(userManager, OrganizerEmail, OrganizerPassword, Roles.Organizer);
            var attendee = await EnsureUserAsync(userManager, AttendeeEmail, AttendeePassword, Roles.Attendee);

            // 3. Events created before Identity existed (Assignment 2 data) have no organizer.
            //    Give them to the seeded Organizer so registrations for them still notify someone.
            var eventsWithoutOrganizer = await context.Events.Where(e => e.OrganizerUserId == null).ToListAsync();
            if (eventsWithoutOrganizer.Count > 0)
            {
                foreach (var ev in eventsWithoutOrganizer)
                {
                    ev.OrganizerUserId = organizer.Id;
                }

                await context.SaveChangesAsync();
            }

            // 4. Sample events, only for an empty database so app restarts don't create duplicates.
            if (await context.Events.AnyAsync())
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
                    OrganizerUserId = organizer.Id,
                    Attendees = new List<Attendee>
                    {
                        new Attendee { Name = "Alice Smith", Email = "alice@example.com" },
                        new Attendee { Name = "Bob Jones", Email = "bob@example.com" }
                    }
                },
                new Event
                {
                    Title = "Tech Talk",
                    Description = "An afternoon talk on real-time web apps with ASP.NET Core SignalR, Identity and Azure SQL Database.",
                    Date = new DateTime(2027, 1, 27, 14, 0, 0),
                    Location = "Auditorium",
                    OrganizerUserId = organizer.Id,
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
                    OrganizerUserId = organizer.Id,
                    Attendees = new List<Attendee>
                    {
                        new Attendee { Name = "Aisha Khan", Email = "aisha@example.com" },
                        new Attendee { Name = "Liam Brown", Email = "liam@example.com" },
                        // A self-registration by the seeded Attendee user (linked through UserId).
                        new Attendee { Name = "Test Attendee", Email = attendee.Email!, UserId = attendee.Id }
                    }
                }
            };

            context.Events.AddRange(events);
            await context.SaveChangesAsync();
        }

        // Creates the user if it doesn't exist yet and makes sure it is in the given role.
        private static async Task<IdentityUser> EnsureUserAsync(
            UserManager<IdentityUser> userManager, string email, string password, string role)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new IdentityUser
                {
                    UserName = email,
                    Email = email
                };

                var result = await userManager.CreateAsync(user, password);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not create seed user {email}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
                }
            }

            if (!await userManager.IsInRoleAsync(user, role))
            {
                await userManager.AddToRoleAsync(user, role);
            }

            return user;
        }
    }
}
