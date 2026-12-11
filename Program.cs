using Assignment_1.Data;
using Assignment_1.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Register the EF Core database context for Azure SQL Database.
// The connection string is NOT stored in appsettings.json (it contains a password):
//   - Locally: right-click the project > Manage User Secrets (or "dotnet user-secrets set ...")
//   - On Azure: App Service > Settings > Environment variables > Connection strings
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

// Azure Blob Storage for event banner images.
builder.Services.AddSingleton<IBlobStorageService, BlobStorageService>();

var app = builder.Build();

// Create the database schema (applying migrations) and seed the initial events and attendees.
CreateDbIfNotExists(app);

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

app.UseAuthorization();

app.MapStaticAssets();

// EventsController and AttendeesController use attribute routing ([Route] / [HttpGet] / [HttpPost]).
// This conventional route still serves HomeController (/, /Home/Privacy, /Home/Error).
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

static void CreateDbIfNotExists(IHost host)
{
    using var scope = host.Services.CreateScope();
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        DbInitializer.Initialize(context);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred creating or seeding the database.");
    }
}
