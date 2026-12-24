(() => {
    "use strict";

    const byId = id => document.getElementById(id);
    const alertBox = byId("dashboardAlert");
    const statusLabels = { Pending: "Pending", Accepted: "Accepted", Rejected: "Rejected", Expired: "Expired", Withdrawn: "Withdrawn" };
    const escapeHTML = value => String(value ?? "").replace(/[&<>"']/g, character => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[character]);
    const countByStatus = (requests, status) => requests.filter(item => item.status === status).length;

    function showAlert(message) {
        alertBox.textContent = message;
        alertBox.hidden = !message;
    }

    function renderProfile(profile) {
        const fields = [
            ["Business name", Boolean(profile?.displayBusinessName)],
            ["Service category", Boolean(profile?.serviceCategory)],
            ["Description", Boolean(profile?.description)],
            ["Service location", Boolean(profile?.location)],
            ["Starting price", profile?.startingPrice !== null && profile?.startingPrice !== undefined],
            ["Portfolio", (profile?.portfolio || []).length > 0]
        ];
        const complete = fields.filter(([, isComplete]) => isComplete).length;
        const percentage = Math.round(complete / fields.length * 100);
        byId("profileScore").textContent = `${percentage}%`;
        byId("profileProgress").style.width = `${percentage}%`;
        const missing = fields.filter(([,done]) => !done);
        byId("profileHint").textContent = !missing.length ? "All profile details are complete."
            : missing.length === 1 ? "One step left. Add your " + missing[0][0].toLowerCase() + "."
            : missing.length + " details left to complete your profile.";
        byId("profileChecklist").innerHTML = fields.map(([label, isComplete]) => `
            <li class="${isComplete ? "is-complete" : ""}" aria-label="${escapeHTML(label)} ${isComplete ? "complete" : "missing"}"><i aria-hidden="true"></i>${escapeHTML(label)}</li>
        `).join("");
    }

    function renderChart(requests) {
        const pending = countByStatus(requests, "Pending");
        const accepted = countByStatus(requests, "Accepted");
        const closed = requests.length - pending - accepted;
        const total = requests.length;
        byId("event-label").textContent = "At a glance";
        byId("event-name").textContent = total === 1 ? "1 request" : total + " requests";
        byId("event-info").textContent = total
            ? [pending + " pending", accepted + " accepted", closed + " closed"].join(" \u00b7 ")
            : "New client requests will appear here.";
        byId("event-link").textContent = "View requests";
        byId("event-link").href = "/Provider/Requests/Index";
        byId("totalRequests").textContent = total;
        byId("pendingRequests").textContent = pending;
        byId("acceptedRequests").textContent = accepted;
        byId("donutTotal").textContent = total;
        for (const [key,count] of Object.entries({Pending:pending,Accepted:accepted,Closed:closed})) {
            const label = byId("legend" + key);
            label.textContent = count;
            label.parentElement.style.setProperty("--share", (total ? count * 100 / total : 0) + "%");
            label.parentElement.dataset.share = total ? Math.round(count * 100 / total) + "%" : "—";
        }
        byId("requestDonut").setAttribute("aria-label", total + " total requests");
        byId("requestDonut").querySelector("span").textContent = total === 1 ? "request" : "requests";
        byId("chartNote").textContent = !total ? "No requests yet" : pending ? `${pending} ${pending === 1 ? "request needs" : "requests need"} your reply` : "You're all caught up.";
    }

    function statusClass(status) {
        if (status === "Accepted") return "accepted";
        if (["Rejected", "Expired", "Withdrawn"].includes(status)) return "closed";
        return "";
    }

    const amman = { timeZone:"Asia/Amman" };
    const formatDate = (date, options) => date.toLocaleString("en-GB", { ...amman, ...options });
    function renderToday() {
        const today = new Date();
        byId("day-name").textContent = formatDate(today, {weekday:"long"});
        byId("day-number").textContent = formatDate(today, {day:"numeric"});
        byId("day-month").textContent = formatDate(today, {month:"long", year:"numeric"});
    }

    function renderRecent(requests, query = "") {
        const recent = [...requests].sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt)).slice(0, query ? requests.length : 5);
        const list = byId("recentRequests");
        byId("recentEmpty").hidden = recent.length > 0 || !!query;
        document.querySelector(".recent-panel h2").textContent = query ? "Search results" : "Recent requests";
        if (query && !recent.length) {
            list.hidden = false;
            list.textContent = "No matching requests.";
            return;
        }
        list.hidden = recent.length === 0;
        if (!recent.length) {
            list.replaceChildren();
            return;
        }
        list.innerHTML = recent.map(item => {
            const project = item.project || "Untitled project";
            const service = item.service || "Provider request";
            const status = statusLabels[item.status] || "Unknown";
            const date = item.createdAt ? new Intl.DateTimeFormat(undefined, { dateStyle: "medium" }).format(new Date(item.createdAt)) : "Recently";
            const client = item.client || "Client";
            const initials = client.trim().split(/\s+/).slice(0,2).map(part => Array.from(part)[0]).join("").toUpperCase();
            return `<div class="recent-row">
                <div class="recent-project"><span class="recent-icon" aria-hidden="true">${escapeHTML(initials)}</span><span class="recent-project-copy"><strong dir="auto">${escapeHTML(project)}</strong><small dir="auto">${escapeHTML(client)}</small></span></div>
                <span class="recent-service" dir="auto">${escapeHTML(service)}</span>
                <span class="recent-date">${escapeHTML(date)}</span>
                <span class="request-status ${statusClass(item.status)}">${escapeHTML(status)}</span>
            </div>`;
        }).join("");
    }

    // The server returns these numbers only while a Business plan is active.
    async function loadInsights() {
        try {
            const plan = await window.TEAMLY.request("/api/subscriptions/current");
            if (plan.plan !== "Business") return;
            const data = await window.TEAMLY.request("/api/providers/me/insights");
            byId("insightsList").innerHTML = [
                ["Requests in 30 days", data.received],
                ["Acceptance rate", data.acceptanceRate == null ? "—" : `${data.acceptanceRate}%`],
                ["Average reply time", data.replyHours == null ? "—" : `${data.replyHours} hours`],
                ["Returning clients", data.returningClients],
                ["Average rating", data.rating == null ? "—" : Number(data.rating).toFixed(1)]
            ].map(([label, value]) => `<div><dt>${label}</dt><dd>${escapeHTML(value)}</dd></div>`).join("");
            byId("insightsPanel").hidden = false;
        } catch { /* The rest of the dashboard works without insights. */ }
    }

    async function loadDashboard() {
        showAlert("");
        byId("recentRequests").innerHTML = '<div class="dashboard-loading"><span></span>Loading your requests…</div>';
        byId("recentRequests").hidden = false;
        byId("recentEmpty").hidden = true;
        try {
            const results = await Promise.allSettled([
                window.TEAMLY.me(),
                window.TEAMLY.request("/api/providers/me"),
                window.TEAMLY.request("/api/requests/inbox"),
                window.TEAMLY.request("/api/notifications?page=1")
            ]);
            const errors = [];
            const take = (index, label, fallback) => {
                const result = results[index];
                if (result.status === "fulfilled") return result.value;
                errors.push(label);
                return fallback;
            };
            const user = take(0, "account", {});
            const profile = take(1, "provider profile", null);
            const companyTeamLink = byId("company-team-dashboard-link");
            if (companyTeamLink) companyTeamLink.hidden = profile?.providerType !== "Company";
            const requests = take(2, "requests", []);
            const notifications = take(3, "notifications", {unread: 0});
            const firstName = String(user.displayName || profile?.displayBusinessName || "Provider").trim().split(/\s+/)[0];
            byId("dashboard-title").innerHTML = `Hello, ${escapeHTML(firstName)}! <span class="welcome-wave" aria-hidden="true">👋</span>`;
            if (profile) renderProfile(profile);
            else byId("profileHint").textContent = "Profile information unavailable.";
            if (results[2].status === "fulfilled") renderChart(requests);
            else byId("chartNote").textContent = "Request counts unavailable.";
            renderToday();
            renderRecent(requests);
            const search = byId("request-search");
            search.addEventListener("input", () => {
                const q = search.value.trim().toLowerCase();
                document.querySelector(".provider-home").classList.toggle("searching", !!q);
                renderRecent(requests.filter(r => [r.project,r.service,r.client,r.status].some(v => v?.toLowerCase().includes(q))),q);
            });
            byId("unreadNotifications").textContent = notifications.unread;
            showAlert(errors.length ? `Some dashboard information could not load: ${errors.join(", ")}. Reload the page to try again.` : "");
        } catch (error) {
            showAlert(error.message || "Could not load the provider dashboard.");
            byId("recentRequests").hidden = true;
            byId("recentEmpty").hidden = false;
        }
    }

    loadDashboard();
    loadInsights();
})();
