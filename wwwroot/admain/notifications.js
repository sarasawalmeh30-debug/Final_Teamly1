(() => {
    "use strict";
    document.body.style.visibility = "hidden"; window.TEAMLY.me().then(user => { if (!user.roles?.includes("Admin")) throw new Error("Admin access required."); document.body.style.visibility = ""; }).catch(() => location.replace("/Client/Account/Login"));

    const $ = selector => document.querySelector(selector);
    const esc = value => String(value == null ? "" : value).replace(/[&<>"']/g, ch => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[ch]));
    const timestamp = value => {
        const time = Date.parse(value || "");
        return Number.isFinite(time) ? new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true }).format(time) : "Time unavailable";
    };
    let events = [];
    let read = new Set();
    function normalizeEvent(event) {
        if (!event || typeof event !== "object") return null;
        const kind = ["registration", "feedback", "zoom", "contact"].includes(event.kind) ? event.kind : "activity";
        return {
            id: String(event.id || `${kind}-${event.timestamp || Date.now()}-${Math.random().toString(36).slice(2, 7)}`),
            kind,
            title: String(event.title || (kind === "registration" ? "New account registered" : kind === "feedback" ? "Feedback received" : kind === "zoom" ? "Zoom meeting requested" : kind === "contact" ? "New Contact Us message" : "TEAMLY activity")),
            actor: String(event.actor || event.user || "TEAMLY user"),
            detail: String(event.detail || event.body || event.message || "Activity recorded."),
            timestamp: event.timestamp || event.createdAt || null,
            link: event.link || (kind==="registration" ? "/Admin/Approvals/Index" : ""),
            readAt: event.readAt || null
        };
    }
    function iconFor(kind) {
        return kind === "registration" ? "fa-user-plus" : kind === "feedback" ? "fa-commenting-o" : kind === "zoom" ? "fa-video-camera" : kind === "contact" ? "fa-envelope-o" : "fa-bell-o";
    }
    function kindLabel(kind) {
        return kind === "registration" ? "Registration" : kind === "feedback" ? "Feedback" : kind === "zoom" ? "Zoom request" : kind === "contact" ? "Contact Us" : "Activity";
    }
    function renderStats() {
        const counts = {
            all: events.length,
            registration: events.filter(event => event.kind === "registration").length,
            feedback: events.filter(event => event.kind === "feedback").length,
            zoom: events.filter(event => event.kind === "zoom").length,
            contact: events.filter(event => event.kind === "contact").length
        };
        $("#notificationStats").innerHTML = [
            ["All notifications", counts.all, "fa-bell-o"], ["Registrations", counts.registration, "fa-user-plus"],
            ["Feedback", counts.feedback, "fa-commenting-o"], ["Zoom requests", counts.zoom, "fa-video-camera"],
            ["Contact Us", counts.contact, "fa-envelope-o"]
        ].map(([label, value, icon]) => `<article class="notification-stat"><span><i class="fa ${icon}" aria-hidden="true"></i>${esc(label)}</span><strong>${value}</strong></article>`).join("");
    }
    function renderList() {
        const query = $("#notificationSearch").value.trim().toLowerCase();
        const filter = $("#notificationFilter").value;
        const shown = events.filter(event => {
            const text = `${event.title} ${event.actor} ${event.detail}`.toLowerCase();
            return (filter === "all" || event.kind === filter) && (!query || text.includes(query));
        });
        $("#notificationList").innerHTML = shown.length ? shown.map(event => {
            const isUnread = !read.has(event.id);
            return `<article class="notification-item ${isUnread ? "is-unread" : ""}" data-kind="${esc(event.kind)}">
                <span class="notification-icon" aria-hidden="true"><i class="fa ${iconFor(event.kind)}"></i></span>
                <div class="notification-copy"><div class="notification-title-row"><h3>${esc(event.title)}</h3>${isUnread ? `<span class="unread-dot" title="Unread"></span>` : ""}</div>
                    <p><strong>${esc(event.actor)}</strong> · ${esc(event.detail)}</p>
                    ${/^\/(Bookings|Admin|Provider)\//.test(event.link)?`<a href="${esc(event.link)}">Review →</a>`:""}<div class="notification-meta"><span><i class="fa fa-clock-o" aria-hidden="true"></i>${esc(timestamp(event.timestamp))}</span></div>
                </div>
                <div class="notification-item-actions"><span class="notification-type ${esc(event.kind)}">${esc(kindLabel(event.kind))}</span>${isUnread ? `<button class="read-one-button" type="button" data-read-notification="${esc(event.id)}">Mark read</button>` : `<span class="read-label">Read</span>`}</div>
            </article>`;
        }).join("") : `<p class="notification-empty">${events.length ? "No notifications match this filter." : "No notifications have been recorded yet."}</p>`;
        $("#markAllRead").disabled = events.every(event => read.has(event.id));
    }
    async function markRead(id) {
        try {
            const event = events.find(item => item.id === String(id));
            if (!event) return;
            const result = await window.TEAMLY.request(`/api/admin/notifications/${encodeURIComponent(id)}/read`, { method: "PUT", body: {} });
            event.readAt = result.readAt;
            read.add(event.id);
            $("#notificationsError").hidden = true;
            renderList();
        } catch (error) {
            $("#notificationsError").textContent = error.message || "Read status could not be saved.";
            $("#notificationsError").hidden = false;
        }
    }
    function initialize(data) {
        events = (data.notifications || []).map(normalizeEvent).filter(Boolean).sort((a, b) => {
            const timeA = Date.parse(a.timestamp || ""), timeB = Date.parse(b.timestamp || "");
            if (!Number.isFinite(timeA)) return Number.isFinite(timeB) ? 1 : 0;
            if (!Number.isFinite(timeB)) return -1;
            return timeB - timeA;
        });
        read = new Set(events.filter(event => event.readAt).map(event => event.id));
        const name = data.admin && data.admin.name || "Admin";
        $("#notificationsAdminName").textContent = name;
        $("#notificationsAdminAvatar").textContent = name.charAt(0).toUpperCase();
        window.TEAMLY_ADMIN_NAME = name;
        renderStats();
        renderList();
    }

    $("#notificationSearch").addEventListener("input", renderList);
    $("#notificationFilter").addEventListener("change", renderList);
    $("#markAllRead").addEventListener("click", async () => {
        const unread = events.filter(event => !read.has(event.id));
        for (const event of unread) await markRead(event.id);
    });
    $("#notificationList").addEventListener("click", event => {
        const button = event.target.closest("[data-read-notification]");
        if (button) markRead(button.dataset.readNotification);
    });

    Promise.resolve().then(() => {
        if (!window.TEAMLY_ADMIN_DATA || typeof window.TEAMLY_ADMIN_DATA.load !== "function") throw new Error("Admin data loader is unavailable.");
        return window.TEAMLY_ADMIN_DATA.load({ allNotifications: true });
    }).then(data => {
        if (!data || !Array.isArray(data.clients)) throw new Error("Client account records are unavailable.");
        initialize(data);
    }).catch(error => {
        console.error(error);
        $("#notificationsError").textContent = "Notifications could not be loaded. Check that this page is running through the project server and Admin_data.js is available.";
        $("#notificationsError").hidden = false;
        $("#notificationList").innerHTML = `<p class="notification-empty">Activity feed could not be loaded.</p>`;
    });
})();
