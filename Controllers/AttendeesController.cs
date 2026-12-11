using Assignment_1.Data;
using Assignment_1.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Assignment_1.Controllers
{
    // Attendees are always managed within the context of an event, so every route starts with the event id.
    [Route("events/{eventId:int}/attendees")]
    public class AttendeesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AttendeesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /events/5/attendees
        [HttpGet("")]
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
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int eventId, [Bind("Name,Email")] Attendee attendee)
        {
            var ev = await FindEventAsync(eventId);
            if (ev == null)
            {
                return NotFound();
            }

            if (!await TryAddAttendeeAsync(ev, attendee))
            {
                return View(attendee);
            }

            TempData["Message"] = $"{attendee.Name} was added to {ev.Title}.";
            return RedirectToAction(nameof(Index), new { eventId });
        }

        // Public sign-up page (the Assignment 1 feature), linked from the Event Details page.
        // A leading "~/" means this route is NOT prefixed with the controller's route.
        // GET: /events/5/signup
        [HttpGet("~/events/{eventId:int}/signup")]
        public async Task<IActionResult> SignUp(int eventId)
        {
            var ev = await FindEventAsync(eventId);
            if (ev == null)
            {
                return NotFound();
            }

            return View(new Attendee { EventId = ev.Id, Event = ev });
        }

        // POST: /events/5/signup
        [HttpPost("~/events/{eventId:int}/signup")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SignUp(int eventId, [Bind("Name,Email")] Attendee attendee)
        {
            var ev = await FindEventAsync(eventId);
            if (ev == null)
            {
                return NotFound();
            }

            if (!await TryAddAttendeeAsync(ev, attendee))
            {
                return View(attendee);
            }

            TempData["Message"] = $"Thanks {attendee.Name}, you're signed up for {ev.Title}!";
            return RedirectToAction("Details", "Events", new { id = eventId });
        }

        // GET: /events/5/attendees/{id}/edit
        [HttpGet("{id}/edit")]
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
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int eventId, string id)
        {
            var attendee = await _context.Attendees
                .FirstOrDefaultAsync(a => a.Id == id && a.EventId == eventId);

            if (attendee != null)
            {
                _context.Attendees.Remove(attendee);
                await _context.SaveChangesAsync();
                TempData["Message"] = $"{attendee.Name} was removed from the event.";
            }

            return RedirectToAction(nameof(Index), new { eventId });
        }

        private Task<Event?> FindEventAsync(int eventId)
        {
            return _context.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId);
        }

        // Shared by Create (admin) and SignUp (public). Returns false (with form errors) if the attendee wasn't saved.
        private async Task<bool> TryAddAttendeeAsync(Event ev, Attendee attendee)
        {
            attendee.EventId = ev.Id;

            if (ModelState.IsValid)
            {
                Normalize(attendee);
                await CheckEmailNotTakenAsync(attendee);
            }

            if (!ModelState.IsValid)
            {
                // Only used to show the event title when the form is redisplayed; never saved.
                attendee.Event = ev;
                return false;
            }

            attendee.Id = Guid.NewGuid().ToString();
            _context.Attendees.Add(attendee);
            await _context.SaveChangesAsync();
            return true;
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
