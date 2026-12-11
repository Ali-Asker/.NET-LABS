// One shared SignalR connection per page (window.eventHub), loaded by _Layout.cshtml.
// Also shows the private "OrganizerNotification" message as a banner for Organizers.
(function () {
    "use strict";

    if (typeof signalR === "undefined") {
        console.error("SignalR client library not loaded.");
        return;
    }

    const hubUrl = document.currentScript?.dataset.hubUrl || "/hubs/events";

    const connection = new signalR.HubConnectionBuilder()
        .withUrl(hubUrl)
        .withAutomaticReconnect()
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    const connectedCallbacks = [];

    function runConnectedCallbacks() {
        connectedCallbacks.forEach(callback => callback(connection));
    }

    // Run callback now if already connected, and again every time the connection (re)starts.
    // A reconnect gets a new connection id and loses its groups, so groups must be joined again.
    function onConnected(callback) {
        connectedCallbacks.push(callback);
        if (connection.state === signalR.HubConnectionState.Connected) {
            callback(connection);
        }
    }

    // Elements with a data-hub-status attribute show the connection state (e.g. "Live" badge on Event Details).
    function setStatus(text, cssClass) {
        document.querySelectorAll("[data-hub-status]").forEach(element => {
            element.textContent = text;
            element.classList.remove("text-bg-light", "text-bg-success", "text-bg-warning", "text-bg-danger");
            element.classList.add(cssClass);
        });
    }

    connection.onreconnecting(() => setStatus("Reconnecting…", "text-bg-warning"));
    connection.onreconnected(() => {
        setStatus("● Live", "text-bg-success");
        runConnectedCallbacks();
    });
    connection.onclose(() => {
        setStatus("Offline", "text-bg-danger");
        setTimeout(start, 5000);
    });

    async function start() {
        if (connection.state !== signalR.HubConnectionState.Disconnected) {
            return;
        }

        try {
            await connection.start();
            setStatus("● Live", "text-bg-success");
            runConnectedCallbacks();
        } catch (err) {
            console.error("SignalR connection failed, retrying in 5 seconds.", err);
            setStatus("Offline", "text-bg-danger");
            setTimeout(start, 5000);
        }
    }

    // ---- Private Organizer notifications (sent with Clients.User(organizerUserId)) ----

    function showOrganizerNotification(notification) {
        const container = document.getElementById("organizer-notifications");
        if (!container) {
            return;
        }

        const alert = document.createElement("div");
        alert.className = "alert alert-info alert-dismissible fade show shadow organizer-notification";
        alert.setAttribute("role", "alert");

        const title = document.createElement("strong");
        title.textContent = "New registration";
        alert.appendChild(title);
        alert.appendChild(document.createElement("br"));

        // textContent (not innerHTML) so names/emails/titles can never inject HTML.
        alert.appendChild(document.createTextNode(notification.message + " "));

        if (notification.url) {
            const link = document.createElement("a");
            link.href = notification.url;
            link.className = "alert-link";
            link.textContent = "View event";
            alert.appendChild(link);
        }

        const close = document.createElement("button");
        close.type = "button";
        close.className = "btn-close";
        close.setAttribute("data-bs-dismiss", "alert");
        close.setAttribute("aria-label", "Close");
        alert.appendChild(close);

        container.prepend(alert);
    }

    if (document.body.dataset.organizer === "true") {
        connection.on("OrganizerNotification", showOrganizerNotification);
    }

    window.eventHub = { connection, onConnected };

    // Start after the page's own scripts (rendered after this one) have registered their handlers.
    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", start);
    } else {
        setTimeout(start, 0);
    }
})();
