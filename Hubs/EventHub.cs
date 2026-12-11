using Microsoft.AspNetCore.SignalR;

namespace Assignment_1.Hubs
{
    // SignalR hub (/hubs/events); controllers push messages through IHubContext<EventHub>.
    // Open to anonymous viewers; Clients.User(id) targets logged-in users by their NameIdentifier claim.
    public class EventHub : Hub
    {
        public const string Path = "/hubs/events";

        // Names of the JavaScript handlers the server calls (connection.on("...") in wwwroot/js).
        public const string AttendeeRegisteredMethod = "AttendeeRegistered";
        public const string AttendeeRemovedMethod = "AttendeeRemoved";
        public const string OrganizerNotificationMethod = "OrganizerNotification";

        // Everyone viewing event 5's detail page is in the group "event-5".
        public static string GroupName(int eventId) => $"event-{eventId}";

        // Called by the event detail page once the connection starts (and again after a reconnect).
        public Task JoinEventGroup(int eventId)
        {
            return Groups.AddToGroupAsync(Context.ConnectionId, GroupName(eventId));
        }

        public Task LeaveEventGroup(int eventId)
        {
            return Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(eventId));
        }
    }
}
