using System.ComponentModel.DataAnnotations;

namespace Assignment_1.Models
{
    public class Event
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Title is required.")]
        [StringLength(100, ErrorMessage = "Title cannot be longer than 100 characters.")]
        [Display(Name = "Title")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required.")]
        [StringLength(1000, ErrorMessage = "Description cannot be longer than 1000 characters.")]
        [Display(Name = "Description")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Date is required.")]
        [DataType(DataType.DateTime)]
        [Display(Name = "Date")]
        public DateTime Date { get; set; }

        [Required(ErrorMessage = "Location is required.")]
        [StringLength(200, ErrorMessage = "Location cannot be longer than 200 characters.")]
        [Display(Name = "Location")]
        public string Location { get; set; } = string.Empty;

        // Public URL of the banner image in Azure Blob Storage.
        // Nullable because an event can exist before a banner has been uploaded.
        [StringLength(2048)]
        [Display(Name = "Banner Image")]
        public string? BannerUrl { get; set; }

        // Id of the Organizer (AspNetUsers.Id) who created the event. Set in EventsController.Create and
        // used to send that Organizer a private SignalR notification when someone registers.
        [StringLength(450)]
        public string? OrganizerUserId { get; set; }

        public List<Attendee> Attendees { get; set; } = new List<Attendee>();
    }
}
