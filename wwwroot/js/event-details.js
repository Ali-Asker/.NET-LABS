// Event Details page: joins the "event-{eventId}" SignalR group and updates
// the attendee count and list live when someone registers or unregisters.
(function () {
    "use strict";

    const section = document.getElementById("attendee-section");
    if (!section || !window.eventHub) {
        return;
    }

    const eventId = parseInt(section.dataset.eventId, 10);
    const countElement = document.getElementById("attendee-count");
    const listElement = document.getElementById("attendee-list");
    const emptyElement = document.getElementById("attendee-empty");
    const { connection, onConnected } = window.eventHub;

    function setCount(count) {
        countElement.textContent = count;
        emptyElement.hidden = count > 0;
    }

    function findItem(attendeeId) {
        return Array.from(listElement.children).find(li => li.dataset.attendeeId === attendeeId);
    }

    // A new attendee: insert their name in alphabetical order (like the server-rendered list) and highlight it.
    connection.on("AttendeeRegistered", data => {
        if (data.eventId !== eventId) {
            return;
        }

        if (!findItem(data.attendeeId)) {
            const item = document.createElement("li");
            item.dataset.attendeeId = data.attendeeId;
            item.textContent = data.name; // textContent: user input is never treated as HTML.
            item.className = "attendee-new";

            const before = Array.from(listElement.children)
                .find(li => li.textContent.localeCompare(data.name, undefined, { sensitivity: "base" }) > 0);
            listElement.insertBefore(item, before || null);
        }

        setCount(data.count);
    });

    // An attendee unregistered (or an Organizer removed them): take them off the list.
    connection.on("AttendeeRemoved", data => {
        if (data.eventId !== eventId) {
            return;
        }

        findItem(data.attendeeId)?.remove();
        setCount(data.count);
    });

    // Join this event's group once connected (and again after any reconnect).
    onConnected(conn => {
        conn.invoke("JoinEventGroup", eventId)
            .catch(err => console.error("Could not join the event group.", err));
    });
})();
