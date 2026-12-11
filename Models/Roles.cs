namespace Assignment_1.Models
{
    // Identity role names, used by [Authorize(Roles = ...)], User.IsInRole(...) and the seed data.
    public static class Roles
    {
        // Can create, edit and delete events and manage (add/edit/remove) attendees.
        public const string Organizer = "Organizer";

        // A regular user who registers for events.
        public const string Attendee = "Attendee";

        public static readonly string[] All = { Organizer, Attendee };
    }
}
