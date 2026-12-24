// ========================================
// 1. LOAD THE EXISTING SIDEBAR
// ========================================

async function loadSidebar() {
    const container = document.getElementById("sidebar-container");

    try {
        const response = await fetch("../sidebar_client/sidbar.html");

        if (!response.ok) {
            throw new Error("Sidebar HTML file not found");
        }

        container.innerHTML = await response.text();

        // Load sidebar CSS once
        if (!document.querySelector("[data-sidebar-css]")) {
            const css = document.createElement("link");

            css.rel = "stylesheet";
            css.href = "../sidebar_client/sidbar.css";
            css.dataset.sidebarCss = "true";

            document.head.appendChild(css);
        }

    } catch (error) {
        console.error("Sidebar loading error:", error);
    }
}

loadSidebar();


// ========================================
// 2. DATABASE PROJECT STATE
// ========================================

// These are example values.
// Later, load them from your backend/database.

let project = { id: null, name: '', type: '', services: [], date: '', location: '', budget: 0, currency: 'JOD', providers: [] };
let restoredTrackingProviderId = null;
let pendingProfileAlternative = null;
let alternativeProviders = [];

// 3. CURRENT PAGE STATE
// ========================================

// Possible values:
// "Pending", "Rejected", "Accepted"

let selectedAlternativeId = pendingProfileAlternative ? Number(pendingProfileAlternative.id) : null;
let selectedTrackingProviderId = restoredTrackingProviderId ?? project.providers[0]?.id ?? null;

function getCurrentProvider() {
    return project.providers.find(provider => String(provider.id) === String(selectedTrackingProviderId)) || project.providers[0] || null;
}

let requestGroups = [];
const picker = getElement("requestPicker");
const optionsPanel = getElement("requestOptions");
const newestFirst = (a, b) => b.id - a.id;

document.addEventListener("click", event => {
    if (!picker.contains(event.target)) picker.open = false;
});
picker.addEventListener("keydown", event => {
    if (event.key === "Escape") {
        picker.open = false;
        picker.querySelector("summary").focus();
    }
});
picker.addEventListener("focusout", event => {
    if (event.relatedTarget && !picker.contains(event.relatedTarget)) picker.open = false;
});

function renderTrackingProviderSelector() {
    const current = getCurrentProvider();
    selectedTrackingProviderId = current?.id ?? null;
    getElement("pickerName").textContent = current ? current.name + " · #" + project.id : "Choose a provider";
    const status = getElement("pickerStatus");
    status.hidden = !current;
    status.dataset.state = status.textContent = current?.status || "";
    const groups = requestGroups.filter(group => group.id !== project.id);
    if (project.id) groups.push({ id: project.id, name: project.name, requests: project.providers });
    const list = document.createDocumentFragment();
    for (const group of groups.sort(newestFirst)) {
        if (!group.requests.length) continue;
        const heading = document.createElement("h4");
        heading.textContent = "#" + group.id + " · " + group.name;
        list.append(heading);
        for (const request of [...group.requests].sort(newestFirst)) {
            const link = document.createElement("a");
            const url = new URL(location.href);
            url.searchParams.set("projectId", group.id);
            url.searchParams.set("requestId", request.id);
            url.searchParams.delete("alternativeSelected");
            link.href = url.href;
            link.innerHTML = '<span class="picker-copy"><strong></strong><small></small></span><span class="picker-pill"></span>';
            link.querySelector("strong").textContent = request.name || request.provider;
            link.querySelector("small").textContent = request.service;
            link.lastChild.dataset.state = link.lastChild.textContent = request.status;
            if (request.id === current?.id) link.setAttribute("aria-current", "page");
            list.append(link);
        }
    }
    if (!list.childElementCount) list.append("No requests yet.");
    if (!picker.open) optionsPanel.replaceChildren(list);
}

function getElement(id) {
    return document.getElementById(id);
}


// ========================================
// 4. FORMAT PROJECT INFORMATION
// ========================================

function formatBudget(provider) {
    if (provider?.budget == null) return "Not set";
    return Number(provider.budget).toLocaleString("en-US", { maximumFractionDigits: 2 }) + " JOD";
}

function formatDate() {
    if (!project.date) return "Not set";
    return project.timeRange ? `${project.date} at ${project.timeRange}`
        : project.time ? `${project.date} at ${project.time}` : project.date;
}


// ========================================
// 5. RENDER PROJECT DETAILS
// ========================================

function renderProjectDetails() {
    const provider = getCurrentProvider();
    getElement("projectName").textContent = project.name;
    getElement("projectId").textContent = project.id;

    getElement("projectLocation").textContent = project.location;
    getElement("projectBudget").textContent = formatBudget(provider);

    getElement("projectTeamCount").textContent =
        `${project.providers.length} Provider${project.providers.length === 1 ? "" : "s"}`;

    getElement("detailServices").textContent = provider?.service ||
        (project.services.length ? project.services.join(", ") : "Not selected");

    const providerDate = provider?.date || project.date;
    const providerTime = provider?.time || project.time || "";
    getElement("detailDate").textContent = providerDate
        ? `${providerDate}${providerTime ? ` at ${providerTime}` : ""}`
        : formatDate();
    getElement("detailLocation").textContent = project.location;

    getElement("selectedCount").textContent =
        `${project.providers.length} of ${project.providers.length}`;

    getElement("teamProgress").style.width =
        project.providers.length > 0 ? "100%" : "0%";
}


// ========================================
// 6. RENDER SELECTED PROVIDER
// ========================================

function renderProvider() {
    const provider = getCurrentProvider();

    if (!provider) {
        getElement("providerName").textContent = "No provider selected";
        getElement("providerService").textContent = "Not selected";

        getElement("providerAvatar").textContent = "--";
        getElement("providerRating").textContent = "--";

        getElement("sideProviderName").textContent = "No provider selected";
        getElement("sideProviderService").textContent = "Not selected";

        getElement("sideProviderAvatar").textContent = "--";
        getElement("sideProviderRating").textContent = "--";

        getElement("providerStatus").textContent = "No Request";
        getElement("sideProviderStatus").textContent = "No Request";

        getElement("timeRemaining").textContent = "--";

        return;
    }

    getElement("providerName").textContent = provider.name;
    getElement("providerService").textContent = provider.service;

    getElement("providerAvatar").textContent = provider.initials;
    getElement("providerRating").textContent = provider.rating;

    getElement("sideProviderName").textContent = provider.name;
    getElement("sideProviderService").textContent = provider.service;

    getElement("sideProviderAvatar").textContent = provider.initials;
    getElement("sideProviderRating").textContent = provider.rating;

    const statusText = {
        Pending: "Pending Request",
        Rejected: "Rejected",
        Expired: "Expired",
        Withdrawn: "Withdrawn",
        Accepted: "Accepted"
    };

    const badgeClass = {
        Pending: "pending",
        Rejected: "rejected",
        Expired: "rejected",
        Withdrawn: "rejected",
        Accepted: "accepted"
    };

    getElement("providerStatus").textContent =
        statusText[provider.status];

    getElement("sideProviderStatus").textContent =
        provider.status;

    getElement("providerStatus").className =
        `status-badge ${badgeClass[provider.status]}`;

    getElement("sideProviderStatus").className =
        `status-badge ${badgeClass[provider.status]}`;

    updateRemainingTime();
}


// ========================================
// 7. UPDATE RESPONSE TIMER
// ========================================

function updateRemainingTime() {
    const provider = getCurrentProvider();

    if (!provider) {
        getElement("timeRemaining").textContent = "--";
        return;
    }

    if (provider.status === "Accepted") {
        getElement("timeRemaining").textContent = "Accepted";
        return;
    }

    if (provider.status === "Rejected" || provider.status === "Expired") {
        getElement("timeRemaining").textContent = "Request rejected";
        return;
    }

    if (provider.status === "Withdrawn") {
        getElement("timeRemaining").textContent = "Request withdrawn";
        return;
    }

    const remaining = Math.max(
        0,
        provider.responseDeadline - Date.now()
    );

    const totalMinutes = Math.floor(remaining / 60000);

    const hours = Math.floor(totalMinutes / 60);
    const minutes = totalMinutes % 60;

    getElement("timeRemaining").textContent =
        remaining === 0
            ? "Time expired"
            : `${hours}h ${minutes}m`;
}


// ========================================
// 8. UPDATE TEAM PROCESS
// ========================================

function renderTeamProcess() {
    const provider = getCurrentProvider();
    const processLine = getElement("processLine");

    const waitingStep = getElement("waitingStep");
    const confirmedStep = getElement("confirmedStep");

    const waitingCircle = getElement("waitingCircle");
    const confirmedCircle = getElement("confirmedCircle");

    waitingStep.classList.remove("active");
    confirmedStep.classList.remove("confirmed");
    processLine.classList.toggle("is-confirmed", provider?.status === "Accepted");

    waitingCircle.innerHTML = "2";
    confirmedCircle.innerHTML = '<i class="fa fa-check"></i>';

    if (!provider) {
        processLine.classList.remove("is-confirmed");
        getElement("projectStatus").textContent = "No Provider";
        getElement("waitingText").textContent = "No request";
        getElement("confirmedText").textContent = "Not confirmed";
        return;
    }

    if (provider.status === "Pending") {
        waitingStep.classList.add("active");

        getElement("waitingText").textContent = "Awaiting reply";
        getElement("confirmedText").textContent = "Not confirmed";

        getElement("projectStatus").textContent = "In Progress";
        getElement("projectStatus").className = "status-badge pending";
    }

    if (provider.status === "Rejected" || provider.status === "Expired") {
        waitingStep.classList.add("active");

        waitingCircle.innerHTML = '<i class="fa fa-times"></i>';

        getElement("waitingText").textContent = provider.status === "Expired" ? "Response window expired" : "Request rejected";
        getElement("confirmedText").textContent = "Not confirmed";

        getElement("projectStatus").textContent = provider.status === "Expired" ? "Request Expired" : "Request Rejected";
        getElement("projectStatus").className = "status-badge rejected";
    }

    if (provider.status === "Withdrawn") {
        waitingStep.classList.add("active");
        waitingCircle.innerHTML = '<i class="fa fa-times"></i>';
        getElement("waitingText").textContent = "Request withdrawn";
        getElement("confirmedText").textContent = "Not confirmed";
        getElement("projectStatus").textContent = "Cancelled";
        getElement("projectStatus").className = "status-badge rejected";
    }

    if (provider.status === "Accepted") {
        waitingCircle.innerHTML = '<i class="fa fa-check"></i>';

        confirmedStep.classList.add("confirmed");

        getElement("waitingText").textContent = "Response received";
        getElement("confirmedText").textContent = "Provider accepted";

        getElement("projectStatus").textContent = "Confirmed";
        getElement("projectStatus").className = "status-badge accepted";
    }
}


// ========================================
// 9. SHOW THE CORRECT STATE PANEL
// ========================================

function renderStatePanel() {
    const provider = getCurrentProvider();

    getElement("pendingPanel").hidden = true;
    getElement("alternativesPanel").hidden = true;
    getElement("connectPanel").hidden = true;

    getElement("requestTimerBox").hidden = true;

    if (!provider) {
        getElement("pendingPanel").hidden = false;

        getElement("pendingPanel").querySelector("p").textContent =
            "Choose a provider to send a new request.";

        return;
    }

    if (provider.status === "Pending") {
        getElement("pendingPanel").hidden = false;
        getElement("requestTimerBox").hidden = false;
    }

    if (provider.status === "Rejected" || provider.status === "Expired") {
        getElement("alternativesPanel").hidden = false;
        const note = getElement("rejectionReason");
        const reason = provider.status === "Rejected" ? provider.rejectionReason : "";
        note.hidden = !reason;
        const words = note.querySelector("p");
        // Only TEAMLY's own note is translated. A provider's words stay as written.
        words.translate = reason === "The provider confirmed an overlapping booking.";
        words.textContent = reason;
        const description = getElement("alternativesDescription");
        if (description) {
            description.textContent = "Explore matching services and check availability.";
        }

        renderAlternativeProviders();
    }

    if (provider.status === "Accepted") {
        getElement("connectPanel").hidden = false;

        getElement("acceptedProviderName").textContent = provider.name;
        const chatLink = getElement("openChatBtn");
        if (chatLink && project.conversationId) {
            const chat = new URL("/Client/Conversation/Index", window.location.origin);
            chat.searchParams.set("conversation", project.conversationId);
            chat.searchParams.set("projectId", project.id);
            chatLink.href = chat.pathname + chat.search;
        }
    }
}


// ========================================
// 10. RENDER ALTERNATIVE PROVIDERS
// ========================================

function renderAlternativeProviders() {
    const container = getElement("alternativeProviders");

    container.replaceChildren();

    const matches = alternativeProviders;
    if (!matches.length) {
        container.innerHTML = '<p class="no-alternatives">There are no alternative providers for this service right now.</p>';
        getElement("sendRequestBtn").disabled = true;
        return;
    }

    matches.forEach(provider => {
        const card = document.createElement("article");

        card.className = "alternative-provider";
        card.dataset.providerId = String(provider.id);

        if (provider.id === selectedAlternativeId) {
            card.classList.add("selected");
        }

        const top = document.createElement("div");
        top.className = "alternative-top";

        const avatar = document.createElement("div");
        avatar.className = "provider-avatar small-avatar";
        avatar.textContent = provider.initials;

        const info = document.createElement("div");
        info.className = "alternative-info";

        const name = document.createElement("h4");
        name.textContent = provider.name;

        const service = document.createElement("p");

        const rating = document.createElement("div");
        rating.className = "alternative-rating";
        const hasRating = provider.rating > 0;
        rating.textContent = hasRating ? "★ " + provider.rating.toFixed(1) : "New";
        rating.classList.toggle("unrated", !hasRating);
        rating.setAttribute("aria-label", hasRating ? "Rating " + provider.rating.toFixed(1) + " out of 5" : "No reviews yet");

        service.textContent = provider.service;
        const location = document.createElement("small");
        location.className = "alternative-location";
        location.textContent = provider.location || "Location not listed";
        info.append(name, service, location);
        if (provider.planTier === 2) {
            const featured = document.createElement("span");
            featured.className = "featured-badge";
            featured.textContent = "Featured";
            name.after(featured);
        }
        top.append(avatar, info, rating);

        const profileButton = document.createElement("button");
        profileButton.type = "button";
        profileButton.className = "profile-btn";
        profileButton.textContent = "View Profile";
        profileButton.setAttribute("aria-label", "View Profile — " + provider.name);
        profileButton.addEventListener("click", () => openProviderProfile(provider.id));
        card.append(top, profileButton);

        container.appendChild(card);
    });

    getElement("sendRequestBtn").disabled =
        selectedAlternativeId === null;
    if (pendingProfileAlternative && selectedAlternativeId === Number(pendingProfileAlternative.id)) {
        getElement("selectionMessage").textContent = `${pendingProfileAlternative.name} selected for ${pendingProfileAlternative.date} at ${pendingProfileAlternative.time}. Click Send Request to send the request.`;
    }
}


// ========================================
// 11. OPEN THE EXISTING PROVIDER PROFILE PAGE
// ========================================

function openProviderProfile(providerId) {
    const provider = alternativeProviders.find(item => Number(item.id) === Number(providerId));
    if (!provider) return;
    const params = new URLSearchParams({ providerId: String(provider.id), returnTo: "tracking",
        requestId: String(getCurrentProvider()?.id || ""), projectId: String(project.id) });
    params.set("service", provider.service);
    if (provider.offerId) params.set("offerId", provider.offerId);
    window.location.href = `/Client/ProviderProfile/Index?${params}`;
}

getElement("sendRequestBtn").addEventListener("click", async function () {
    const provider = pendingProfileAlternative || alternativeProviders.find(item => Number(item.id) === Number(selectedAlternativeId));
    if (!provider || !project.id) return;
    const scheduledFor = provider.scheduledFor || null;
    try {
        const created = await window.TEAMLY.request("/api/requests", { method: "POST", body: {
            projectId: Number(project.id), providerProfileId: Number(provider.id), scheduledFor,
            offerId: provider.offerId, packageCount: window.TEAMLY.packageCount(provider), deliveryLocation: provider.deliveryLocation, deliveryNotes: provider.deliveryNotes,
                scheduledDurationHours: Number(provider.durationHours) || 1,
            reservationId: Number(provider.reservationId),
            message: `Request for ${provider.date} at ${provider.time}`
        }});
        await window.TEAMLY.session.remove("tracking-return");
        const nextUrl = new URL(location.href);
        nextUrl.searchParams.set("projectId", String(project.id));
        nextUrl.searchParams.set("requestId", String(created.id));
        nextUrl.searchParams.delete("alternativeSelected");
        history.replaceState({}, "", nextUrl);
        selectedAlternativeId = null; pendingProfileAlternative = null;
        getElement("trackingMessage").textContent = `Request sent to ${provider.name}. Waiting for a response.`;
        await loadTracking();
    } catch (error) { getElement("trackingMessage").textContent = error.message; }
});


function rejectionReason(r) {
    const note = (r.history || []).filter(h => h.newStatus === "Rejected").pop()?.note || "";
    // Requests rejected before reasons were required only hold this default note.
    return note === "Provider rejected the request." ? "" : note;
}

function mapRequest(r) {
    const scheduled = r.scheduledFor ? new Date(r.scheduledFor) : null;
    const name = r.provider || "Provider";
    return { id:r.id, requestId:r.id, providerProfileId:r.providerProfileId, name, service:r.service, budget:r.providerBudget,
        rating:Number(r.providerRating)||0, location:r.providerLocation||project.location, price:Number(r.providerPrice)||0,
        bio:r.providerDescription||"", status:r.status, rejectionReason:rejectionReason(r), responseDeadline:r.responseDueAt?new Date(r.responseDueAt).getTime():0,
        date:scheduled?scheduled.toLocaleDateString("en-GB",{day:"numeric",month:"short",year:"numeric"}):"", time:scheduled?scheduled.toLocaleTimeString("en-US", { hour: "numeric", minute: "2-digit", hour12: true }):"",
        timeRange:scheduled?scheduled.toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true }):"", initials:name.split(/\s+/).map(x=>x[0]).join("").slice(0,2).toUpperCase() };
}

async function loadTracking() {
    const params = new URLSearchParams(location.search);
    try {
        requestGroups = await window.TEAMLY.request("/api/projects/request-groups").catch(() => requestGroups);
        let projectId = Number(params.get("projectId")) || requestGroups.sort(newestFirst).find(p => p.requests.length)?.id;
        if (!projectId) {
            const projects = await window.TEAMLY.request("/api/projects");
            if (!projects.length) throw new Error("Create a project and send a provider request to view tracking.");
            projectId = projects[0].id;
        }
        const data = await window.TEAMLY.request(`/api/projects/${projectId}/tracking`);
        project = { ...data, id:data.id, name:data.name, type:data.serviceCategory, services:[data.serviceCategory],
            date:data.eventDate?new Date(data.eventDate).toLocaleDateString("en-GB",{day:"numeric",month:"short",year:"numeric"}):"", budget:Number(data.budget)||0, currency:"JOD",
            providers:(data.requests||[]).map(mapRequest) };
        const requestedId = Number(params.get("requestId"));
        restoredTrackingProviderId = requestedId || [...project.providers].sort(newestFirst)[0]?.id || null;
        selectedTrackingProviderId = restoredTrackingProviderId;
        const current = getCurrentProvider();
        alternativeProviders = [];
        if (current && ["Rejected","Expired"].includes(current.status)) {
            const suggestions = await window.TEAMLY.request(`/api/projects/${projectId}/requests/${current.id}/recommendations`);
            alternativeProviders = suggestions.map(p=>({ ...p, service:p.service, price:Number(p.startingPrice)||0,
                rating:Number(p.rating)||0, bio:p.description||"", initials:(p.name||"P").split(/\s+/).map(x=>x[0]).join("").slice(0,2).toUpperCase() }));
        }
        if (params.get("alternativeSelected") === "1") {
            const staged = await window.TEAMLY.session.get("tracking-return");
            const stagedProvider = staged?.alternativeProvider;
            pendingProfileAlternative = alternativeProviders.some(p => p.id === Number(stagedProvider?.id) &&
                Number(p.offerId || 0) === Number(stagedProvider?.offerId || 0)) ? stagedProvider : null;
            selectedAlternativeId = pendingProfileAlternative ? Number(pendingProfileAlternative.id) : null;
        }
        renderPage();
        if (params.get("alternativeSelected") === "1" && pendingProfileAlternative)
            getElement("trackingMessage").textContent = `${pendingProfileAlternative.name} selected. Click Send Request to submit it.`;
    } catch (error) {
        project = { id:null, name:"Project unavailable", type:"", services:[], date:"", location:"", budget:0, currency:"JOD", providers:[] };
        renderPage(); getElement("trackingMessage").textContent = error.message;
    }
}

function renderPage() { renderTrackingProviderSelector(); renderProjectDetails(); renderProvider(); renderTeamProcess(); renderStatePanel(); }
setInterval(loadTracking, 60000);
loadTracking();
