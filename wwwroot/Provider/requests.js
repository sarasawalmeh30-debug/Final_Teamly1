(() => {
    "use strict";

    let requests = [];
    const categories = {
        new: { title: "New Project Requests" },
        previous: { title: "Previous Requests" },
        expired: { title: "Expired Requests" }
    };
    let activeTab = "new";
    let isCompanyAccount = false;
    let membership = null;
    const requestList = document.getElementById("request-list");
    const emptyState = document.getElementById("empty-state");
    const feedbackMessage = document.getElementById("feedback-message");

    const getRequests = () => requests;

    function escapeHTML(value) {
        return String(value).replace(/[&<>"']/g, character => ({
            "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;"
        })[character]);
    }

    function statusLabel(status) {
        return ({
            Pending: "New request",
            Accepted: "Accepted",
            Rejected: "Rejected",
            Expired: "Expired",
            Withdrawn: "Withdrawn"
        })[status] || "Request status unavailable";
    }

    function statusClass(status) {
        return ({
            Pending: "status-new",
            Accepted: "status-accepted",
            Rejected: "status-rejected",
            Expired: "status-expired",
            Withdrawn: "status-expired"
        })[status] || "status-expired";
    }

    function listForTab(tab) {
        return getRequests().filter(request => {
            if (tab === "new") return request.status === "Pending";
            if (tab === "previous") return request.status === "Accepted" || request.status === "Rejected" || request.status === "Withdrawn";
            return tab === "expired" && request.status === "Expired";
        });
    }

    function updateCounts() {
        document.getElementById("new-count").textContent = listForTab("new").length;
        document.getElementById("previous-count").textContent = listForTab("previous").length;
        document.getElementById("expired-count").textContent = listForTab("expired").length;
    }

    const dialog = document.createElement("dialog");
    dialog.className = "request-detail";
    dialog.setAttribute("aria-labelledby", "request-title");
    document.body.append(dialog);
    const search = document.createElement("input");
    search.type = "search";
    search.placeholder = "Search requests";
    search.setAttribute("aria-label", search.placeholder);
    search.className = "inbox-search";
    document.querySelector(".request-list-column .section-heading").append(search);
    search.addEventListener("input", renderList);

    function stamp(value) {
        return value ? bookingInstant(value).toLocaleString("en-US", {
            timeZone:"Asia/Amman", dateStyle:"medium", timeStyle:"short"
        }) : "Not provided";
    }

    function badge(r) {
        return `<span class="status-badge ${statusClass(r.status)}">${statusLabel(r.status)}</span>`;
    }

    function renderRow(r) {
        return `<tr>
            <td><strong dir="auto">${escapeHTML(r.project)}</strong><small>Request #${Number(r.id)}</small></td>
            <td dir="auto">${escapeHTML(r.client || "—")}</td>
            <td dir="auto">${escapeHTML(r.service)}</td>
            <td>${escapeHTML(r.date)}<small>${escapeHTML(r.time)}</small></td>
            <td>${escapeHTML(r.budget)}</td>
            <td>${badge(r)}</td>
            <td><button type="button" class="inbox-open" data-id="${Number(r.id)}" aria-haspopup="dialog" aria-label="Details for request #${Number(r.id)}">Details <span aria-hidden="true">→</span></button></td>
        </tr>`;
    }

    // Notes written by TEAMLY itself, which can be translated. A provider's own words stay as written.
    const systemReasons = ["Provider rejected the request.", "The provider confirmed an overlapping booking."];

    function askReason(open) {
        const form = dialog.querySelector(".reject-form");
        form.hidden = !open;
        dialog.querySelector("footer").hidden = open;
        dialog.querySelector(".decision-error").hidden = open;
        (open ? form.querySelector("textarea") : dialog.querySelector("[data-reject-open]")).focus();
    }

    function showDetails(r) {
        const pending = r.status === "Pending";
        const accepted = r.status === "Accepted";
        const team = r.teamAssignments || [];
        const blocked = isCompanyAccount && !r.teamApprovalReady;
        const limitReached = pending && planIsFull();
        const facts = [
            ["Client", r.client], ["Service", r.service], ["Project budget", r.budget],
            ["Project", "#" + r.projectId], ["Location", r.location], ["Packages", r.packageCount],
            ["Starts · Amman", r.scheduledFor ? stamp(r.scheduledFor) : r.date],
            ["Ends · Amman", r.end], ["Response deadline · Amman", stamp(r.responseDueAt)],
            ["Booking", r.bookingId && "#" + r.bookingId], ["Provider",r.provider],
            ["Project location", r.projectLocation !== r.location && r.projectLocation]
        ];
        dialog.innerHTML = `
            <header><strong id="request-title">Request #${Number(r.id)}</strong>
                <button type="button" data-close aria-label="Close request details" autofocus>×</button></header>
            <div class="inbox-body">
                <section class="inbox-summary">
                    <div><strong dir="auto">${escapeHTML(r.project)}</strong>
                    <small>Received ${escapeHTML(stamp(r.createdAt))} · Amman</small></div>${badge(r)}
                </section>
                <section><h3>Request details</h3><dl>${facts.filter(([,v]) => v || v === 0).map(([label,value]) =>
                    `<div><dt>${label}</dt><dd dir="auto">${escapeHTML(value)}</dd></div>`).join("")}</dl></section>
                <section><h3>Client message</h3><p dir="auto">${escapeHTML(r.message || "No message provided.")}</p>
                    ${r.deliveryNotes && r.deliveryNotes !== r.message ? `<h3>Delivery notes</h3><p dir="auto">${escapeHTML(r.deliveryNotes)}</p>` : ""}
                </section>
                ${isCompanyAccount && (pending || team.length) ? `<section><h3>Team approval</h3>
                    ${team.map(a=>`<p><bdi>${escapeHTML(a.name)}</bdi> · ${escapeHTML(a.status)}</p>`).join("")}
                    ${pending ? `${blocked ? "<p>Assign a team and wait for all assigned employees to approve before accepting.</p>" : ""}
                    <a href="/Company/Team/Index?requestId=${Number(r.id)}">Assign team →</a>` : ""}
                </section>` : ""}
                ${r.status === "Rejected" && r.rejectionReason ? `<section><h3>Reason for rejection</h3>
                    <p dir="auto"${systemReasons.includes(r.rejectionReason) ? "" : ' translate="no"'}>${escapeHTML(r.rejectionReason)}</p></section>` : ""}
            </div>
            <div class="decision-error" role="alert">${limitReached ? `<span>You reached your plan limit for this month.</span> <a href="/Provider/Subscription/Index">Upgrade your plan</a>` : ""}</div>
            ${pending ? `<form class="reject-form" novalidate hidden>
                <label for="reject-reason">Why are you rejecting this request?</label>
                <small id="reject-hint">The client will see this reason.</small>
                <textarea id="reject-reason" rows="3" maxlength="300" dir="auto" required aria-describedby="reject-hint reject-error"
                    placeholder="Example: I am already booked at this time"></textarea>
                <p id="reject-error" role="alert"></p>
                <div><span class="reject-count" aria-hidden="true">0 / 300</span>
                    <button type="button" data-reject-back>Back</button>
                    <button type="submit" class="reject-send" data-action="reject">Send rejection</button></div>
            </form>` : ""}
            ${pending || accepted ? `<footer>${pending ? `
                <button type="button" class="reject-button" data-reject-open>Reject</button>
                <button class="accept-button" data-action="accept" ${blocked || limitReached ? "disabled" : ""}>Accept</button>` : `
                <a href="/Bookings/Index?projectId=${Number(r.projectId)}">Track service &amp; sign</a>
                <a class="accept-button" href="/Client/Conversation/Index?role=provider&amp;conversation=${encodeURIComponent(r.conversationId || "")}">Open Group Chat</a>`}</footer>` : ""}`;
        dialog.dataset.id = r.id;
        dialog.showModal();
    }

    function renderList() {
        document.getElementById("list-title").textContent = categories[activeTab].title;
        const q = search.value.trim().toLowerCase();
        const rows = listForTab(activeTab).filter(r=>[r.id,r.project,r.client,r.service,r.location,r.status]
            .some(value=>String(value ?? "").toLowerCase().includes(q)));
        requestList.innerHTML = rows.length ? `<table aria-labelledby="list-title">
            <thead><tr><th>Project</th><th>Client</th><th>Service</th><th>Date · Amman</th>
            <th>Project budget</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>${rows.map(renderRow).join("")}</tbody></table>` : "";
        emptyState.hidden = rows.length > 0;
        emptyState.querySelector("h3").textContent = q ? "No matching requests" : "No requests here yet";
        emptyState.querySelector("p").hidden = !!q;
        document.querySelectorAll(".request-tab").forEach(tab => {
            const active = tab.dataset.tab === activeTab;
            tab.classList.toggle("is-active", active);
            tab.setAttribute("aria-selected", String(active));
        });
        document.getElementById("requests-panel").setAttribute("aria-labelledby", "tab-" + activeTab);
        updateCounts();
    }

    function announceAction(message, state) {
        const announcement = document.getElementById("action-announcement");
        announcement.textContent = message;
        announcement.hidden = false;
        announcement.classList.toggle("is-error", state === "error");
    }

    let saving = false;
    async function processRequest(button) {
        const id = dialog.dataset.id;
        const accept = button.dataset.action === "accept";
        if (saving || button.disabled) return;
        const box = dialog.querySelector("#reject-reason");
        const reason = accept ? null : box.value.trim();
        if (!accept && !reason) {
            box.value = "";
            box.setAttribute("aria-invalid", "true");
            dialog.querySelector("#reject-error").textContent = "Write the reason before rejecting this request.";
            dialog.querySelector(".reject-count").textContent = "0 / 300";
            box.focus();
            return;
        }
        saving = true;
        const controls = [...dialog.querySelectorAll("button:enabled")];
        controls.forEach(control => control.disabled = true);
        if (box) box.readOnly = true;
        dialog.querySelector(".decision-error").textContent = "";
        dialog.querySelector(".decision-error").hidden = false;
        const label = button.textContent;
        button.textContent = "Saving…";
        try {
            await window.TEAMLY.request("/api/requests/" + id + "/decision", {method:"POST",body:{accept, reason}});
            dialog.close();
            announceAction(accept ? "Request accepted. The client has been notified." : "Request rejected. The client received your reason.", "success");
            await loadRequests(false);
            document.querySelector(".request-tab.is-active").focus({preventScroll:true});
        } catch (error) {
            dialog.querySelector(".decision-error").textContent = error.message || "Could not update the request.";
        } finally {
            saving = false;
            controls.forEach(control => control.disabled = false);
            if (box) box.readOnly = false;
            button.textContent = label;
        }
    }

    function handleTabKeydown(event) {
        if (!["ArrowLeft", "ArrowRight", "Home", "End"].includes(event.key)) return;
        const tabs = [...document.querySelectorAll(".request-tab")];
        const currentIndex = tabs.findIndex(tab => tab.dataset.tab === activeTab);
        const nextIndex = event.key === "Home" ? 0
            : event.key === "End" ? tabs.length - 1
            : (currentIndex + (event.key === "ArrowRight" ? 1 : -1) + tabs.length) % tabs.length;
        event.preventDefault();
        tabs[nextIndex].focus();
        activateTab(tabs[nextIndex].dataset.tab);
    }

    function activateTab(tab) {
        if (!categories[tab]) return;
        activeTab = tab;
        search.value = "";
        renderList();
    }

    document.querySelectorAll(".request-tab").forEach(tab => {
        tab.addEventListener("click", () => activateTab(tab.dataset.tab));
        tab.addEventListener("keydown", handleTabKeydown);
    });

    requestList.addEventListener("click", event => {
        const button = event.target.closest(".inbox-open");
        const request = button && requests.find(item => String(item.id) === button.dataset.id);
        if (request) showDetails(request);
    });
    dialog.addEventListener("cancel", event => { if (saving) event.preventDefault(); });
    dialog.addEventListener("click", event => {
        if (saving) return;
        if (event.target.closest("[data-close]")) dialog.close();
        if (event.target.closest("[data-reject-open]")) askReason(true);
        if (event.target.closest("[data-reject-back]")) askReason(false);
        const button = event.target.closest("[data-action='accept']");
        if (button) processRequest(button);
    });
    dialog.addEventListener("submit", event => {
        event.preventDefault();
        processRequest(event.target.querySelector("[data-action='reject']"));
    });
    dialog.addEventListener("input", event => {
        if (event.target.id !== "reject-reason") return;
        event.target.removeAttribute("aria-invalid");
        dialog.querySelector("#reject-error").textContent = "";
        dialog.querySelector(".reject-count").textContent = event.target.value.length + " / 300";
    });
    dialog.addEventListener("close", () => {
        const url = new URL(location.href);
        if (url.searchParams.has("requestId")) {
            url.searchParams.delete("requestId");
            history.replaceState(history.state, "", url);
        }
    });

    document.querySelectorAll(".feedback-option").forEach(button => {
        button.addEventListener("click", () => {
            const choice = button.dataset.feedback;
            if (choice === "help") {
                window.location.href = "/Client/Help/Index";
                return;
            }

            document.querySelectorAll(".feedback-option").forEach(option => {
                const selected = option === button;
                option.classList.toggle("is-selected", selected);
                option.setAttribute("aria-pressed", String(selected));
            });

            feedbackMessage.textContent = "Feedback is not connected to a project yet.";
        });
    });

    const planIsFull = () => membership?.limit != null && membership.used >= membership.limit;
    function renderPlanUsage() {
        const note = document.getElementById("plan-usage");
        note.hidden = !membership || membership.limit == null;
        if (note.hidden) return;
        note.classList.toggle("is-full", planIsFull());
        document.getElementById("plan-usage-text").textContent = planIsFull()
            ? "You reached your plan limit for this month."
            : `${membership.used} of ${membership.limit} accepted requests used this month`;
    }
    function bookingInstant(value) {
        // Older inbox responses omit the UTC suffix on stored booking timestamps.
        return new Date(/(?:Z|[+-]\d{2}:\d{2})$/i.test(value) ? value : value + "Z");
    }
    async function loadRequests(initial = true) {
        try {
            const [data, provider, plan] = await Promise.all([window.TEAMLY.request("/api/requests/inbox"), window.TEAMLY.request("/api/providers/me"),
                window.TEAMLY.request("/api/subscriptions/current").catch(() => null)]);
            membership = plan;
            renderPlanUsage();
            isCompanyAccount = provider.providerType === "Company";
            const teamShortcut = document.getElementById("company-team-shortcut");
            teamShortcut.hidden = !isCompanyAccount;
            teamShortcut.classList.toggle("is-company", isCompanyAccount);

            requests = data.map(item => ({ ...item, project: item.project || "Untitled project", projectLocation:item.location,
                budget: item.budget == null ? "Not specified" : `${item.budget} JOD`,
                date: item.scheduledFor ? bookingInstant(item.scheduledFor).toLocaleDateString("en-GB", { timeZone: "Asia/Amman" }) : item.eventDate ? new Date(item.eventDate).toLocaleDateString() : "Not specified",
                time: item.scheduledFor ? bookingInstant(item.scheduledFor).toLocaleTimeString("en-US", { timeZone:"Asia/Amman", hour: "numeric", minute: "2-digit", hour12: true }) : "Not specified",
                end: item.scheduledFor && item.scheduledDurationHours ? new Date(bookingInstant(item.scheduledFor).getTime()+item.scheduledDurationHours*3600000).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true, timeZone: "Asia/Amman" }) : "",
                location: item.deliveryLocation || item.location || "Not specified", service: item.service || "Project request" }));
            const id = new URLSearchParams(location.search).get("requestId");
            const target = initial && id && requests.find(item => String(item.id) === id);
            if (target) activeTab = target.status === "Pending" ? "new" : target.status === "Expired" ? "expired" : "previous";
            renderList();
            if (target) showDetails(target);
        } catch (error) {
            requests = [];
            renderList();
            announceAction(error.message || "Sign in as a provider to load requests.", "error");
        }
    }
    loadRequests();
})();
