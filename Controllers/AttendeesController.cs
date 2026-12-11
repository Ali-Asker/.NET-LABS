using Assignment_1.Data;
using Assignment_1.Hubs;
using Assignment_1.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Assignment_1.Controllers
{
    // Every action needs a logged-in user; Register/Unregister are open to anyone logged in,
    // Index/Create/Edit/Delete also require the Organizer role.
    [Authorize]
    [Route("events/{eventId:int}/attendees")]
    public class AttendeesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IHubContext<EventHub> _hubContext;
        private readonly ILogger<AttendeesController> _logger;

        public AttendeesController(
            ApplicationDbContext context,
            IHubContext<EventHub> hubContext,
            ILogger<AttendeesController> logger)
        {
            _context = context;
            _hubContext = hubContext;
            _logger = logger;
        }

        // ---- Attendee self-registration (any logged-in user) ----

        // GET: /events/5/register
        // A leading "~/" means this route is NOT prefixed with the controller's route.
        [HttpGet("~/events/{eventId:int}/register")]
        public async Task<IActionResult> Register(int eventId)
        {
            var ev = await FindEventAsync(eventId);
            if (ev == null)
            {
                return NotFound();
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            if (await _context.Attendees.AnyAsync(a => a.EventId == eventId && a.UserId == userId))
            {
                TempData["Warning"] = $"You're already registered for {ev.Title}.";
                return RedirectToAction("Details", "Events", new { id = eventId });
            }

            // Pre-fill the name the user gave the last time they registered for an event.
            var previousName = await _context.Attendees
                .Where(a => a.UserId == userId)
                .Select(a => a.Name)
                .FirstOrDefaultAsync();

            return View(new Attendee
            {
                EventId = ev.Id,
                Event = ev,
                Name = previousName ?? string.Empty,
                Email = CurrentUserEmail()
            });
        }

        // POST: /events/5/register
        [HttpPost("~/events/{eventId:int}/register")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(int eventId, [Bind("Name")] Attendee attendee)
        {
            var ev = await FindEventAsync(eventId);
            if (ev == null)
            {
                return NotFound();
            }

            // Link the registration to the logged-in user. The Id and email come from the user's login
            // (their claims), never from the form, so nobody can register someone else.
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            attendee.UserId = userId;
            attendee.EventId = ev.Id;
            attendee.Email = CurrentUserEmail();
            attendee.Name = attendee.Name?.Trim() ?? string.Empty;

            // Validate again now that Email is filled in (it wasn't posted with the form).
            ModelState.Clear();
            TryValidateModel(attendee);

            // A user may not register for the same event twice (also enforced by a unique index on EventId + UserId).
            if (ModelState.IsValid)
            {
                var alreadyRegistered = await _context.Attendees.AnyAsync(a =>
                    a.EventId == ev.Id && (a.UserId == userId || a.Email == attendee.Email));

                if (alreadyRegistered)
                {
                    ModelState.AddModelError(string.Empty, $"{attendee.Email} is already registered for this event.");
                }
            }

            if (!ModelState.IsValid)
            {
                attendee.Event = ev; // Only used to redisplay the event title; never saved.
                return View(attendee);
            }

            attendee.Id = Guid.NewGuid().ToString();
            _context.Attendees.Add(attendee);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                // Two registrations at the same moment: the unique index rejected the second one.
                _logger.LogWarning(ex, "Duplicate registration for event {EventId} by user {UserId}.", ev.Id, userId);
                TempData["Warning"] = $"You're already registered for {ev.Title}.";
                return RedirectToAction("Details", "Events", new { id = eventId });
            }

            // Real-time notifications (SignalR):
            // 1. Everyone viewing this event's page gets the new count and the new attendee's name.
            await BroadcastAttendeeRegisteredAsync(attendee);

            // 2. The Organizer who owns the event gets a private notification.
            await NotifyOrganizerAsync(ev, attendee);

            TempData["Message"] = $"Thanks {attendee.Name}, you're registered for {ev.Title}!";
            return RedirectToAction("Details", "Events", new { id = eventId });
        }

        // POST: /events/5/unregister
        // Deletes the logged-in user's own Attendee record for this event.
        [HttpPost("~/events/{eventId:int}/unregister")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unregister(int eventId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var attendee = await _context.Attendees
                .Include(a => a.Event)
                .FirstOrDefaultAsync(a => a.EventId == eventId && a.UserId == userId);

            if (attendee == null)
            {
                TempData["Warning"] = "You aren't registered for this event.";
                return RedirectToAction("Details", "Events", new { id = eventId });
            }

            _context.Attendees.Remove(attendee);
            await _context.SaveChangesAsync();

            await BroadcastAttendeeRemovedAsync(eventId, attendee.Id);

            TempData["Message"] = $"You're no longer registered for {attendee.Event?.Title}.";
            return RedirectToAction("Details", "Events", new { id = eventId });
        }

        // ---- Attendee management (Organizer only) ----

        // GET: /events/5/attendees
        [HttpGet("")]
        [Authorize(Roles = Roles.Organizer)]
        public async Task<IActionResult> Index(int eventId)
        {
            var ev = await _context.Events
                .AsNoTracking()
                .Include(e => e.Attendees.OrderBy(a => a.Name))
                .FirstOrDefaultAsync(e => e.Id == eventId);

            if (ev == null)
            {
                return NotFound();
            }

            return View(ev);
        }

        // GET: /events/5/attendees/create
        [HttpGet("create")]
        [Authorize(Roles = Roles.Organizer)]
        public async Task<IActionResult> Create(int eventId)
        {
            var ev = await FindEventAsync(eventId);
            if (ev == null)
            {
                return NotFound();
            }

            return View(new Attendee { EventId = ev.Id, Event = ev });
        }

        // POST: /events/5/attendees/create
        [HttpPost("create")]
        [Authorize(Roles = Roles.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int eventId, [Bind("Name,Email")] Attendee attendee)
        {
            var ev = await FindEventAsync(eventId);
            if (ev == null)
            {
                return NotFound();
            }

            attendee.EventId = ev.Id;

            if (ModelState.IsValid)
            {
                Normalize(attendee);
                await CheckEmailNotTakenAsync(attendee);
            }

            if (!ModelState.IsValid)
            {
                attendee.Event = ev; // Only used to redisplay the event title; never saved.
                return View(attendee);
            }

            attendee.Id = Guid.NewGuid().ToString();
            _context.Attendees.Add(attendee);
            await _context.SaveChangesAsync();

            // Keep the live attendee list on the event page in sync (no Organizer notification:
            // the Organizer added this attendee themselves).
            await BroadcastAttendeeRegisteredAsync(attendee);

            TempData["Message"] = $"{attendee.Name} was added to {ev.Title}.";
            return RedirectToAction(nameof(Index), new { eventId });
        }

        // GET: /events/5/attendees/{id}/edit
        [HttpGet("{id}/edit")]
        [Authorize(Roles = Roles.Organizer)]
        public async Task<IActionResult> Edit(int eventId, string id)
        {
            var attendee = await _context.Attendees
                .AsNoTracking()
                .Include(a => a.Event)
                .FirstOrDefaultAsync(a => a.Id == id && a.EventId == eventId);

            if (attendee == null)
            {
                return NotFound();
            }

            return View(attendee);
        }

        // POST: /events/5/attendees/{id}/edit
        [HttpPost("{id}/edit")]
        [Authorize(Roles = Roles.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int eventId, string id, [Bind("Name,Email")] Attendee formAttendee)
        {
            var attendee = await _context.Attendees
                .Include(a => a.Event)
                .FirstOrDefaultAsync(a => a.Id == id && a.EventId == eventId);

            if (attendee == null)
            {
                return NotFound();
            }

            // Keep the ids and event on the form model so the view can redisplay them.
            formAttendee.Id = attendee.Id;
            formAttendee.EventId = attendee.EventId;
            formAttendee.Event = attendee.Event;

            if (ModelState.IsValid)
            {
                Normalize(formAttendee);
                await CheckEmailNotTakenAsync(formAttendee);
            }

            if (!ModelState.IsValid)
            {
                return View(formAttendee);
            }

            attendee.Name = formAttendee.Name;
            attendee.Email = formAttendee.Email;
            await _context.SaveChangesAsync();

            TempData["Message"] = $"{attendee.Name} was updated.";
            return RedirectToAction(nameof(Index), new { eventId });
        }

        // GET: /events/5/attendees/{id}/delete
        [HttpGet("{id}/delete")]
        [Authorize(Roles = Roles.Organizer)]
        public async Task<IActionResult> Delete(int eventId, string id)
        {
            var attendee = await _context.Attendees
                .AsNoTracking()
                .Include(a => a.Event)
                .FirstOrDefaultAsync(a => a.Id == id && a.EventId == eventId);

            if (attendee == null)
            {
                return NotFound();
            }

            return View(attendee);
        }

        // POST: /events/5/attendees/{id}/delete
        [HttpPost("{id}/delete"), ActionName("Delete")]
        [Authorize(Roles = Roles.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int eventId, string id)
        {
            var attendee = await _context.Attendees
                .FirstOrDefaultAsync(a => a.Id == id && a.EventId == eventId);

            if (attendee != null)
            {
                _context.Attendees.Remove(attendee);
                await _context.SaveChangesAsync();
                await BroadcastAttendeeRemovedAsync(eventId, attendee.Id);
                TempData["Message"] = $"{attendee.Name} was removed from the event.";
            }

            return RedirectToAction(nameof(Index), new { eventId });
        }

        // ---- SignalR: IHubContext sends hub messages from outside the hub ----

        // Group broadcast to every client viewing this event (group "event-{eventId}"):
        // the updated attendee count and the new attendee's name.
        private async Task BroadcastAttendeeRegisteredAsync(Attendee attendee)
        {
            try
            {
                var count = await _context.Attendees.CountAsync(a => a.EventId == attendee.EventId);

                await _hubContext.Clients
                    .Group(EventHub.GroupName(attendee.EventId))
                    .SendAsync(EventHub.AttendeeRegisteredMethod, new
                    {
                        eventId = attendee.EventId,
                        attendeeId = attendee.Id,
                        name = attendee.Name,
                        count
                    });
            }
            catch (Exception ex)
            {
                // The registration is already saved; a failed live update must not turn into an error page.
                _logger.LogError(ex, "Could not broadcast the new attendee for event {EventId}.", attendee.EventId);
            }
        }

        private async Task BroadcastAttendeeRemovedAsync(int eventId, string attendeeId)
        {
            try
            {
                var count = await _context.Attendees.CountAsync(a => a.EventId == eventId);

                await _hubContext.Clients
                    .Group(EventHub.GroupName(eventId))
                    .SendAsync(EventHub.AttendeeRemovedMethod, new { eventId, attendeeId, count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not broadcast the removed attendee for event {EventId}.", eventId);
            }
        }

        // Private notification to the Organizer who owns the event. Clients.User(userId) reaches every
        // browser tab where that Organizer is logged in, on any page (the listener is in _Layout).
        private async Task NotifyOrganizerAsync(Event ev, Attendee attendee)
        {
            if (string.IsNullOrEmpty(ev.OrganizerUserId))
            {
                return;
            }

            try
            {
                await _hubContext.Clients
                    .User(ev.OrganizerUserId)
                    .SendAsync(EventHub.OrganizerNotificationMethod, new
                    {
                        eventId = ev.Id,
                        message = $"{attendee.Email} just registered for your {ev.Title}.",
                        url = Url.Action("Details", "Events", new { id = ev.Id })
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not notify the organizer of event {EventId}.", ev.Id);
            }
        }

        // ---- Helpers ----

        private Task<Event?> FindEventAsync(int eventId)
        {
            return _context.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId);
        }

        // Identity puts the account's email in the Email claim (and uses it as the user name).
        private string CurrentUserEmail()
        {
            return User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name ?? string.Empty;
        }

        private static void Normalize(Attendee attendee)
        {
            attendee.Name = attendee.Name.Trim();
            attendee.Email = attendee.Email.Trim();
        }

        // The same email can only be signed up once per event (also enforced by a unique index in the database).
        private async Task CheckEmailNotTakenAsync(Attendee attendee)
        {
            var emailTaken = await _context.Attendees.AnyAsync(a =>
                a.EventId == attendee.EventId &&
                a.Email == attendee.Email &&
                a.Id != attendee.Id);

            if (emailTaken)
            {
                ModelState.AddModelError(nameof(Attendee.Email), "This email is already signed up for this event.");
            }
        }
    }
}
