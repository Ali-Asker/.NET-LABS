# Event Manager 3.0 (Assignment 3)

Assignment 3 builds on the Assignment 2 Event Manager (Azure SQL Database + Azure Blob Storage banners) and turns it
into a real-time, role-aware app:

- **ASP.NET Core Identity**: accounts, login, and the **Organizer** / **Attendee** roles
- **Attendee self-registration**: logged-in users register (and unregister) themselves for events
- **ASP.NET Core SignalR**: live attendee list on the event page + a private notification to the event's Organizer

- Branch: `assignment3`
- ASP.NET Core MVC (.NET 10), EF Core 10 (SQL Server provider), ASP.NET Core Identity, SignalR, Azure.Storage.Blobs

## Test accounts (seeded on startup)

| Role | Email | Password |
| --- | --- | --- |
| Organizer | `organizer@example.com` | `Organizer123!` |
| Attendee | `attendee@example.com` | `Attendee123!` |

Anyone can also create an account with **Register** in the navbar; new accounts get the Attendee role.
There is no email confirmation, forgot password, "remember me" or account management.

## What's included

| Requirement | Where |
| --- | --- |
| `ApplicationDbContext` extends `IdentityDbContext` | `Data/ApplicationDbContext.cs` |
| Identity + roles registered, `UseAuthentication()` before `UseAuthorization()` | `Program.cs` |
| Organizer and Attendee roles + one seed user per role | `Data/DbInitializer.cs`, `Models/Roles.cs` |
| `_LoginPartial` in the layout (Login / Register / Logout, role badge) | `Views/Shared/_LoginPartial.cshtml`, `Views/Shared/_Layout.cshtml` |
| Login / Register / Logout / Access denied | `Controllers/AccountController.cs`, `Models/AccountViewModels.cs`, `Views/Account/` |
| `UserId` on `Attendee`, `OrganizerUserId` on `Event` + migration | `Models/Attendee.cs`, `Models/Event.cs`, `Migrations/*_AddIdentityAndSelfRegistration.cs` |
| Register action stores `User.FindFirstValue(ClaimTypes.NameIdentifier)` | `AttendeesController.Register` |
| Duplicate registration prevented (check before saving + unique index on `EventId, UserId`) | `AttendeesController.Register`, `ApplicationDbContext` |
| Self-unregister (deletes the user's own Attendee record) | `AttendeesController.Unregister` |
| Create / Edit / Delete events restricted to Organizer; `OrganizerUserId` stored on create | `EventsController` (`[Authorize(Roles = Roles.Organizer)]`) |
| Organizer can still add / edit / remove attendees directly | `AttendeesController` Index / Create / Edit / Delete (Organizer only) |
| SignalR hub (`JoinEventGroup`, group `event-{eventId}`) | `Hubs/EventHub.cs` |
| `AddSignalR()` + `MapHub<EventHub>("/hubs/events")` | `Program.cs` |
| `IHubContext` → `Clients.Group("event-{id}")`: new count + new attendee's name | `AttendeesController.BroadcastAttendeeRegisteredAsync` |
| `IHubContext` → `Clients.User(organizerUserId)`: "{email} just registered for your {title}." | `AttendeesController.NotifyOrganizerAsync` |
| JavaScript client: join the event group on page load, update count + list live | `wwwroot/js/event-hub.js`, `wwwroot/js/event-details.js`, `Views/Events/Details.cshtml` |
| Organizer sees the private notification as a banner | `wwwroot/js/event-hub.js` (loaded on every page for Organizers) |
| SignalR JavaScript client library (`@microsoft/signalr` 10.0.11) | `wwwroot/lib/microsoft-signalr/` |
| Azure SQL Database (not LocalDB) | `UseSqlServer(...)` in `Program.cs`, connection string `DefaultConnection` |

## How the real-time part works

1. The Event Details page (`/events/5`) opens a SignalR connection to `/hubs/events` and calls
   `JoinEventGroup(5)`, which adds the connection to the group `event-5`.
2. A logged-in user registers at `/events/5/register`. `AttendeesController.Register` saves the Attendee with the
   user's Id (`ClaimTypes.NameIdentifier`), then uses `IHubContext<EventHub>` to:
   - `Clients.Group("event-5").SendAsync("AttendeeRegistered", { eventId, attendeeId, name, count })`: every
     browser viewing the event updates the count and adds the name to the list without reloading.
   - `Clients.User(event.OrganizerUserId).SendAsync("OrganizerNotification", { message, url })`: only the
     Organizer who created the event gets "attendee@example.com just registered for your Career Fair."
     Organizers are connected on every page, so the banner appears wherever they are.
3. Unregistering (or an Organizer removing an attendee) sends `AttendeeRemoved` to the group, so the list shrinks live too.

## Routes

| Method | Route | Who | Action |
| --- | --- | --- | --- |
| GET | `/events` | Anyone | Event list |
| GET | `/events/{id}` | Anyone | Event details (banner, live attendee list, Register / Unregister) |
| GET/POST | `/events/create` | Organizer | Create event (with banner upload) |
| GET/POST | `/events/{id}/edit` | Organizer | Edit event (replace banner) |
| GET/POST | `/events/{id}/delete` | Organizer | Delete event (also deletes its attendees and banner) |
| GET/POST | `/events/{eventId}/register` | Logged in | Register yourself for an event |
| POST | `/events/{eventId}/unregister` | Logged in | Unregister yourself |
| GET | `/events/{eventId}/attendees` | Organizer | Manage attendees for an event |
| GET/POST | `/events/{eventId}/attendees/create` | Organizer | Add attendee |
| GET/POST | `/events/{eventId}/attendees/{id}/edit` | Organizer | Edit attendee |
| GET/POST | `/events/{eventId}/attendees/{id}/delete` | Organizer | Remove attendee |
| GET/POST | `/Account/Login`, `/Account/Register` | Anyone | Log in / create an account |
| POST | `/Account/Logout` | Logged in | Log out |
| WS | `/hubs/events` | Anyone | SignalR hub |

## Setup

The connection strings contain passwords/keys, so they are **not** stored in `appsettings.json` or committed to Git.

### 1. Azure SQL Database

1. Create the Azure SQL server and database in the Azure portal.
2. Server > **Networking**: tick **Allow Azure services and resources to access this server** and add your client IP.
3. Database > **Connection strings** > **ADO.NET (SQL authentication)**: copy it and fill in your password.

On startup `DbInitializer` applies all migrations (`InitialCreate`, `AddIdentityAndSelfRegistration`), seeds the
roles and test users, gives any event without an organizer to `organizer@example.com`, and seeds sample events into
an empty database.

### 2. Azure Blob Storage (event banners)

1. Create a Storage account.
2. Storage account > Settings > **Configuration** > **Allow Blob anonymous access** = **Enabled** > Save.
3. Security + networking > **Access keys** > copy a **Connection string**.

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

Run the app. The first start applies the `AddIdentityAndSelfRegistration` migration to the Azure SQL database.

To try the live updates: open an event in one browser window (any user), log in as the Organizer in a private/incognito
window, then log in as the Attendee in another browser and register for that event.

### 4. Deploy to Azure App Service

1. App Service > Settings > **Environment variables** > **Connection strings**, add:
   - `DefaultConnection` (type **SQLAzure**): the Azure SQL connection string
   - `AzureBlobStorage` (type **Custom**): the storage account connection string
2. App Service > Settings > **Configuration** > **General settings**: turn **Web sockets** **On** (SignalR's fastest
   transport; without it SignalR falls back to Server-Sent Events / long polling).
3. Publish from Visual Studio (right-click project > **Publish**). The project file was renamed to
   `Assignment-3.csproj`, so in the publish profile's settings tick
   **File Publish Options > Remove additional files at destination** once, to clear the old `Assignment-2.dll`.

## AI usage

AI was used for this assignment. The Assignment 3 changes on this branch were written with the help of
**Claude Code** (Anthropic's AI coding assistant), working from the Assignment 3 instructions and my Assignment 2 code:

- Identity: `Data/ApplicationDbContext.cs`, `Data/DbInitializer.cs`, `Models/Roles.cs`, `Program.cs`,
  `Controllers/AccountController.cs`, `Models/AccountViewModels.cs`, `Views/Account/*`, `Views/Shared/_LoginPartial.cshtml`
- Self-registration: `Models/Attendee.cs`, `Models/Event.cs`, `Controllers/AttendeesController.cs`,
  `Controllers/EventsController.cs`, `Views/Attendees/Register.cshtml`, `Views/Attendees/Index.cshtml`
- SignalR: `Hubs/EventHub.cs`, `wwwroot/js/event-hub.js`, `wwwroot/js/event-details.js`
- Views and styling: `Views/Events/Details.cshtml`, `Views/Events/Index.cshtml`, `Views/Home/Index.cshtml`,
  `Views/Shared/_Layout.cshtml`, `wwwroot/css/site.css`
- Migration `Migrations/*_AddIdentityAndSelfRegistration.cs` (generated with `dotnet ef migrations add`)
- This README

Assignment 2 (Azure SQL Database, Blob Storage banners) was also written with the help of Claude Code.
