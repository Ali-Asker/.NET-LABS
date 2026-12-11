using Assignment_1.Data;
using Assignment_1.Models;
using Assignment_1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Assignment_1.Controllers
{
    // Anyone can browse events (Index, Details). Creating, editing and deleting events is limited to the
    // Organizer role with [Authorize(Roles = Roles.Organizer)] on those actions.
    [Route("events")]
    public class EventsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IBlobStorageService _blobStorage;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<EventsController> _logger;

        public EventsController(
            ApplicationDbContext context,
            IBlobStorageService blobStorage,
            UserManager<IdentityUser> userManager,
            ILogger<EventsController> logger)
        {
            _context = context;
            _blobStorage = blobStorage;
            _userManager = userManager;
            _logger = logger;
        }

        // GET: /events
        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var events = await _context.Events
                .AsNoTracking()
                .Include(e => e.Attendees)
                .OrderBy(e => e.Date)
                .ToListAsync();

            // Used to mark the events the logged-in user has registered for.
            ViewData["CurrentUserId"] = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return View(events);
        }

        // GET: /events/5
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            var ev = await _context.Events
                .AsNoTracking()
                .Include(e => e.Attendees.OrderBy(a => a.Name))
                .FirstOrDefaultAsync(e => e.Id == id);

            if (ev == null)
            {
                return NotFound();
            }

            // Whether the logged-in user already registered for this event (shows Register or Unregister).
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            ViewData["IsRegistered"] = userId != null && ev.Attendees.Any(a => a.UserId == userId);

            if (ev.OrganizerUserId != null)
            {
                var organizer = await _userManager.FindByIdAsync(ev.OrganizerUserId);
                ViewData["OrganizerEmail"] = organizer?.Email;
            }

            return View(ev);
        }

        // GET: /events/create
        [HttpGet("create")]
        [Authorize(Roles = Roles.Organizer)]
        public IActionResult Create()
        {
            // Start the date picker at next week, 9:00 AM instead of 0001-01-01.
            return View(new Event { Date = DateTime.Today.AddDays(7).AddHours(9) });
        }

        // POST: /events/create
        [HttpPost("create")]
        [Authorize(Roles = Roles.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Title,Description,Date,Location")] Event newEvent, IFormFile? bannerImage)
        {
            ValidateBanner(bannerImage);
            if (!ModelState.IsValid)
            {
                return View(newEvent);
            }

            if (bannerImage != null)
            {
                var bannerUrl = await TryUploadBannerAsync(bannerImage);
                if (bannerUrl == null)
                {
                    return View(newEvent);
                }

                newEvent.BannerUrl = bannerUrl;
            }

            // The logged-in Organizer owns the event: they get a private notification when someone registers.
            newEvent.OrganizerUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            _context.Events.Add(newEvent);
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Event \"{newEvent.Title}\" was created.";
            return RedirectToAction(nameof(Details), new { id = newEvent.Id });
        }

        // GET: /events/5/edit
        [HttpGet("{id:int}/edit")]
        [Authorize(Roles = Roles.Organizer)]
        public async Task<IActionResult> Edit(int id)
        {
            var ev = await _context.Events.FindAsync(id);
            if (ev == null)
            {
                return NotFound();
            }

            return View(ev);
        }

        // POST: /events/5/edit
        [HttpPost("{id:int}/edit")]
        [Authorize(Roles = Roles.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Title,Description,Date,Location")] Event formEvent, IFormFile? bannerImage)
        {
            var ev = await _context.Events.FindAsync(id);
            if (ev == null)
            {
                return NotFound();
            }

            // Keep the Id and current banner on the form model so the view can redisplay them.
            formEvent.Id = ev.Id;
            formEvent.BannerUrl = ev.BannerUrl;

            ValidateBanner(bannerImage);
            if (!ModelState.IsValid)
            {
                return View(formEvent);
            }

            string? replacedBannerUrl = null;
            if (bannerImage != null)
            {
                var bannerUrl = await TryUploadBannerAsync(bannerImage);
                if (bannerUrl == null)
                {
                    return View(formEvent);
                }

                replacedBannerUrl = ev.BannerUrl;
                ev.BannerUrl = bannerUrl;
            }

            ev.Title = formEvent.Title;
            ev.Description = formEvent.Description;
            ev.Date = formEvent.Date;
            ev.Location = formEvent.Location;

            await _context.SaveChangesAsync();

            // Remove the old banner only after the new one has been saved to the database.
            await TryDeleteBannerAsync(replacedBannerUrl);

            TempData["Message"] = $"Event \"{ev.Title}\" was updated.";
            return RedirectToAction(nameof(Details), new { id = ev.Id });
        }

        // GET: /events/5/delete
        [HttpGet("{id:int}/delete")]
        [Authorize(Roles = Roles.Organizer)]
        public async Task<IActionResult> Delete(int id)
        {
            var ev = await _context.Events
                .AsNoTracking()
                .Include(e => e.Attendees)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (ev == null)
            {
                return NotFound();
            }

            return View(ev);
        }

        // POST: /events/5/delete
        [HttpPost("{id:int}/delete"), ActionName("Delete")]
        [Authorize(Roles = Roles.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var ev = await _context.Events.FindAsync(id);
            if (ev != null)
            {
                // The event's attendees are removed by the cascade delete configured in ApplicationDbContext.
                _context.Events.Remove(ev);
                await _context.SaveChangesAsync();

                await TryDeleteBannerAsync(ev.BannerUrl);
                TempData["Message"] = $"Event \"{ev.Title}\" was deleted.";
            }

            return RedirectToAction(nameof(Index));
        }

        private void ValidateBanner(IFormFile? bannerImage)
        {
            if (bannerImage == null)
            {
                return;
            }

            var error = _blobStorage.ValidateImage(bannerImage);
            if (error != null)
            {
                ModelState.AddModelError("bannerImage", error);
            }
        }

        // Uploads the banner to Azure Blob Storage. Returns its URL, or null (with a form error) if the upload failed.
        private async Task<string?> TryUploadBannerAsync(IFormFile bannerImage)
        {
            try
            {
                return await _blobStorage.UploadImageAsync(bannerImage);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Uploading the banner image to Azure Blob Storage failed.");

                var message = ex is InvalidOperationException
                    ? ex.Message
                    : "Azure Blob Storage could not be reached or rejected the upload. Please try again.";
                ModelState.AddModelError("bannerImage", $"The banner image could not be uploaded. {message}");
                return null;
            }
        }

        // Deleting an old banner is cleanup only, so a failure is logged instead of shown to the user.
        private async Task TryDeleteBannerAsync(string? bannerUrl)
        {
            try
            {
                await _blobStorage.DeleteAsync(bannerUrl);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not delete banner blob {BannerUrl}.", bannerUrl);
            }
        }
    }
}
