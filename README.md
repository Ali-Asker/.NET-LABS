# Event Manager 2.0 (Assignment 2)

Assignment 2 builds on the Assignment 1 Event Manager. Events and attendees are stored in an
**Azure SQL Database** through **Entity Framework Core**, and each event can have a **banner image stored in
Azure Blob Storage**.

- Branch: `assignment2`
- ASP.NET Core MVC (.NET 10), EF Core 10 (SQL Server provider), Azure.Storage.Blobs

## What's included

| Requirement | Where |
| --- | --- |
| DbContext (created, configured, registered) | `Data/ApplicationDbContext.cs`, `Program.cs` |
| Azure SQL Database | `UseSqlServer(...)` with retry-on-failure in `Program.cs`, connection string `DefaultConnection` |
| DbInitializer (applies migrations, seeds 3 events × 2 attendees) | `Data/DbInitializer.cs`, called from `Program.cs` |
| Migrations | `Migrations/` (`InitialCreate`) |
| Event CRUD + banner upload | `Controllers/EventsController.cs`, `Views/Events/` |
| Attendee CRUD (within an event) + Sign Up | `Controllers/AttendeesController.cs`, `Views/Attendees/` |
| Azure Blob Storage upload | `Services/BlobStorageService.cs` |
| Attribute routing | `[Route]`, `[HttpGet]`, `[HttpPost]` on both controllers |

## Routes

| Method | Route | Action |
| --- | --- | --- |
| GET | `/events` | Event list |
| GET | `/events/{id}` | Event details (info, banner, attendees) |
| GET/POST | `/events/create` | Create event (with banner upload) |
| GET/POST | `/events/{id}/edit` | Edit event (replace banner) |
| GET/POST | `/events/{id}/delete` | Delete event (also deletes its attendees and banner) |
| GET | `/events/{eventId}/attendees` | Manage attendees for an event |
| GET/POST | `/events/{eventId}/attendees/create` | Add attendee |
| GET/POST | `/events/{eventId}/attendees/{id}/edit` | Edit attendee |
| GET/POST | `/events/{eventId}/attendees/{id}/delete` | Delete attendee |
| GET/POST | `/events/{eventId}/signup` | Public sign-up form (the Assignment 1 feature) |

## Setup

The connection strings contain passwords/keys, so they are **not** stored in `appsettings.json` or committed to Git.

### 1. Azure SQL Database

1. Create the Azure SQL server and database in the Azure portal (Content > Extra Material > Azure Database).
2. Server > **Networking**: tick **Allow Azure services and resources to access this server** and add your client IP.
3. Database > **Connection strings** > **ADO.NET (SQL authentication)**: copy it and fill in your password.

Make sure the `Initial Catalog` in the connection string matches the database name exactly. On startup,
`DbInitializer` creates the database if it doesn't exist, applies the migrations (tables) and seeds data.

### 2. Azure Blob Storage

1. Create a Storage account.
2. Storage account > Settings > **Configuration** > **Allow Blob anonymous access** = **Enabled** > Save.
3. Security + networking > **Access keys** > copy a **Connection string**.

The app creates the `event-banners` container with **Blob** (anonymous read) access the first time a banner is uploaded,
so banner URLs can be shown directly in the browser.

### 3. Run locally (User Secrets)

In Visual Studio, right-click the project > **Manage User Secrets** and paste:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=tcp:<server>.database.windows.net,1433;Initial Catalog=<database>;User ID=<user>;Password=<password>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;",
    "AzureBlobStorage": "DefaultEndpointsProtocol=https;AccountName=<account>;AccountKey=<key>;EndpointSuffix=core.windows.net"
  }
}
```

Run the app. On startup `DbInitializer` applies the `InitialCreate` migration and seeds the sample data.

### 4. Deploy to Azure App Service

1. App Service > Settings > **Environment variables** > **Connection strings**, add:
   - `DefaultConnection` (type **SQLAzure**): the Azure SQL connection string
   - `AzureBlobStorage` (type **Custom**): the storage account connection string
2. Publish from Visual Studio (right-click project > **Publish**).

## AI usage

AI was used for this assignment. The Assignment 2 changes on this branch were written with the help of
**Claude Code** (Anthropic's AI coding assistant), working from the assignment instructions and my Assignment 1 code:

- `Data/ApplicationDbContext.cs`, `Data/DbInitializer.cs`, `Migrations/`
- `Services/IBlobStorageService.cs`, `Services/BlobStorageService.cs`
- `Controllers/EventsController.cs`, `Controllers/AttendeesController.cs`
- `Models/Event.cs`, `Models/Attendee.cs`
- `Views/Events/*`, `Views/Attendees/*`, `Views/Home/Index.cshtml`, `Views/Shared/_Layout.cshtml`, `wwwroot/css/site.css`
- `Program.cs`, `appsettings.json`, this README
