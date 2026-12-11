using System.ComponentModel.DataAnnotations;

namespace Assignment_1.Models
{
    public class Attendee
    {
        // String key (as required by the assignment), generated as a GUID when the attendee is created.
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required(ErrorMessage = "Name is required.")]
        [StringLength(100, ErrorMessage = "Name cannot be longer than 100 characters.")]
        [Display(Name = "Name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(254, ErrorMessage = "Email cannot be longer than 254 characters.")]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        // Id of the user who self-registered (from ClaimTypes.NameIdentifier).
        // Null when an Organizer added the attendee by hand.
        [StringLength(450)]
        public string? UserId { get; set; }

        // Foreign key: every attendee belongs to exactly one event.
        public int EventId { get; set; }

        public Event? Event { get; set; }
    }
}
