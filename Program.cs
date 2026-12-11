using Assignment_1.Data;
using Assignment_1.Hubs;
using Assignment_1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// EF Core context for Azure SQL Database. The connection string lives in User Secrets (local)
// or the App Service connection strings (Azure), never in appsettings.json.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'DefaultConnection' not found. Add your Azure SQL Database connection string " +
        "to User Secrets (local) or to the App Service connection strings (Azure).");
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
        // Azure SQL can drop connections briefly (or be waking up from auto-pause), so retry transient failures.
        sqlOptions.EnableRetryOnFailure()));

// ASP.NET Core Identity: user accounts + roles (Organizer, Attendee), stored in ApplicationDbContext.
// Login / Register / Logout are handled by AccountController (cookie paths default to /Account/...).
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        // Same key length the existing migration (and Azure database) was created with.
        options.Stores.MaxLengthForKeys = 128;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddControllersWithViews();

// SignalR: live attendee updates and private Organizer notifications (see Hubs/EventHub.cs).
builder.Services.AddSignalR();

// Azure Blob Storage for event banner images.
builder.Services.AddSingleton<IBlobStorageService, BlobStorageService>();

var app = builder.Build();

// Apply migrations and seed roles, test users, events and attendees.
await SeedDatabaseAsync(app);

if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("AzureBlobStorage")))
{
    app.Logger.LogWarning("Connection string 'AzureBlobStorage' not found. Banner image uploads will be unavailable.");
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

// Authentication (who are you?) must come before Authorization (are you allowed?).
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// EventsController and AttendeesController use attribute routing.
// This conventional route serves HomeController and AccountController (/Account/Login, ...).
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// SignalR hub endpoint: the browser connects to /hubs/events.
app.MapHub<EventHub>(EventHub.Path);

app.Run();

static async Task SeedDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    try
    {
        await DbInitializer.InitializeAsync(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred creating or seeding the database.");
    }
}
