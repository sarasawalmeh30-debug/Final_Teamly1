/* ==================================
   TEAMLY - FIND YOUR TEAM
================================== */

let IS_LOGGED_IN = false;
let currentUser = null;
let navAuthObserver = null;
async function checkSignedInUser() {
    try {
        return await window.TEAMLY.me();
    } catch {
        // A newly returned page can race the authentication cookie becoming
        // available to its first request. Recheck once before rendering guest UI.
        await new Promise(resolve => setTimeout(resolve, 300));
        try { return await window.TEAMLY.me(); }
        catch { return null; }
    }
}
const authReady = checkSignedInUser();

function applySignedInShell(user) {
    if (!user) return;
    navAuthObserver?.disconnect();
    currentUser = user;
    IS_LOGGED_IN = true;
    document.body.classList.add("provider-authenticated");
    document.body.classList.remove("provider-guest");
    const projectSummaryCard = document.querySelector(".project-summary");
    const projectDetailsCard = document.querySelector(".details-card");
    if (projectSummaryCard) projectSummaryCard.hidden = false;
    if (projectDetailsCard) projectDetailsCard.hidden = false;
    loadSidebar();
    updateTeam();
    refreshRegisteredClientLocation(user);
}

async function refreshRegisteredClientLocation(user) {
    if (!(user?.roles || []).includes("Client")) return;
    try {
        const profile = await window.TEAMLY.request("/api/clients/me");
        registeredClientLocation = String(profile?.location || "").trim();
        project.location = registeredClientLocation;
        renderProjectInformation();
    } catch (error) {
        console.warn("Could not refresh the registered client location.", error);
    }
}

// The shared navbar independently verifies the Identity cookie. If that check
// succeeds after this page's initial check, synchronize the authenticated shell
// so the page cannot remain in guest mode while the navbar shows "Log Out".
window.addEventListener("teamly:auth-state", event => {
    applySignedInShell(event.detail?.user);
});

// Fallback for a navbar script that was already cached in an open tab: it may
// update its Login link without emitting the synchronization event above.
let navAuthCheckPending = false;
navAuthObserver = new MutationObserver(() => {
    const logoutAction = [...document.querySelectorAll("#navbar-container .nav-login")]
        .find(link => link.textContent.trim().toLowerCase() === "log out");
    if (!logoutAction || navAuthCheckPending) return;
    navAuthCheckPending = true;
    window.TEAMLY.me()
        .then(applySignedInShell)
        .catch(() => {})
        .finally(() => { navAuthCheckPending = false; });
});
navAuthObserver.observe(document.body, { childList: true, subtree: true, characterData: true });

window.addEventListener("pageshow", () => {
    window.TEAMLY.me().then(applySignedInShell).catch(() => {});
});


/* ==================================
   PROJECT DATA
================================== */

let project = { name: "My project", location: "", budget: 0, description: "", date: null, services: [] };
let registeredClientLocation = "";


/* ==================================
   PROVIDER DATA
================================== */

let providers = [];
let availableServices = [];

/* Provider records are loaded from SQL Server through the API. */

/* ==================================
   STATE
================================== */

/*
  One provider can be selected for each required service.
*/

const selectedProviders = new Map();

// Temporary selection state is kept server-side in ASP.NET Core Session.
const destination = document.getElementById("request-destination");
let openProjects = [];
let newProjectDraft;
function chooseDestination() {
    const target = openProjects.find(p => p.id === Number(destination.value));
    if (!nameField.readOnly) newProjectDraft = project;
    project = target ? { ...newProjectDraft, name:target.name, location:target.location, budget:target.budget } : newProjectDraft;
    nameField.readOnly = Boolean(target);
    const edit = document.getElementById("edit-project-name");
    if (edit) edit.hidden = Boolean(target);
    if (nameFeedback) nameFeedback.textContent = "";
    nameRevision++;
    renderProjectInformation();
}
destination.addEventListener("change", chooseDestination);

const providerSelectionKey = "provider-selection";
let providerSelectionDraftWrite = Promise.resolve();
function saveProviderSelectionDraft() {
    const draft = {
        selected: [...selectedProviders.entries()], searchQuery, destinationId: destination.value,
        filters: { service: serviceFilter.value, rating: ratingFilter.value,
            location: locationFilter.value, sort: sortFilter.value }, scrollY: window.scrollY, savedAt: Date.now()
    };
    providerSelectionDraftWrite = providerSelectionDraftWrite.catch(() => {})
        .then(() => window.TEAMLY.session.put(providerSelectionKey, draft));
    return providerSelectionDraftWrite.catch(() => {});
}

let searchQuery = "";


/* ==================================
   DOM ELEMENTS
================================== */

const providersGrid = document.getElementById("providers-grid");
const searchInput = document.getElementById("provider-search");

const serviceFilter = document.getElementById("service-filter");
const ratingFilter = document.getElementById("rating-filter");
const locationFilter = document.getElementById("location-filter");
const sortFilter = document.getElementById("sort-filter");
availableServices.forEach(service => {
    if (![...serviceFilter.options].some(option => option.value === service)) {
        serviceFilter.add(new Option(service, service));
    }
});

const resultsCount = document.getElementById("results-count");
const emptyState = document.getElementById("empty-state");

const teamServices = document.getElementById("team-services");
const teamProgressText = document.getElementById("team-progress-text");
const teamProgressPercent = document.getElementById("team-progress-percent");
const teamProgressBar = document.getElementById("team-progress-bar");
const progressFill = document.getElementById("progress-fill");

const teamTotalPrice = document.getElementById("team-total-price");
const sendRequestButton = document.getElementById("send-request-btn");
const requestNote = document.getElementById("request-note");

const accountModal = document.getElementById("account-modal");
const messageModal = document.getElementById("message-modal");
let trackingAfterMessageOk = false;
let createdProjectId = null;


/* ==================================
   HELPERS
================================== */

function formatPrice(price, currency = "JOD") {
    return `${price.toLocaleString("en-US")} ${currency}`;
}

function pricingUnitText(provider) {
    const labels = { hour: "hour", photo: "photo", video: "finished video", favor: "favor", item: "item", package: "package" };
    const unit = labels[provider.pricingUnit] || "service";
    const quantity = Number(provider.pricingQuantity) > 0 ? Number(provider.pricingQuantity) : 1;
    return `${quantity} ${quantity === 1 ? unit : `${unit}s`}`;
}

let providerBookings = [];
function getProviderBooking(provider) {
    return providerBookings.find(booking => booking.id != null
        ? Number(booking.id) === Number(provider.id)
        : String(booking.name || "").toLowerCase() === getProviderName(provider).toLowerCase()
            && String(booking.service || "").toLowerCase() === String(provider.service || "").toLowerCase()) || null;
}
function calculateProviderPrice(provider, booking = getProviderBooking(provider)) {
    if(booking?.offerPrice) return Math.round(booking.offerPrice*100)*(window.TEAMLY.packageCount(booking))/100;
    if (!Number.isFinite(provider.price)) return null;
    const covered = Number(provider.pricingQuantity) > 0 ? Number(provider.pricingQuantity) : 1;
    const requested = provider.pricingUnit === "hour"
        ? Number(booking?.durationHours) || covered
        : Number(booking?.quantity) || covered;
    return provider.pricingUnit === "hour"
        ? (requested / covered) * provider.price
        : Math.ceil(requested / covered) * provider.price;
}

function bookingDateTime(booking) {
    if(booking?.scheduledFor) return booking.scheduledFor;
    if (!booking?.date || !booking?.time) return null;
    const match = /^(\d{1,2}):(\d{2})\s*(AM|PM)$/i.exec(booking.time.trim());
    if (!match) return null;
    let hour = Number(match[1]) % 12;
    if (match[3].toUpperCase() === "PM") hour += 12;
    const local = new Date(`${booking.date}T${String(hour).padStart(2, "0")}:${match[2]}:00`);
    return Number.isNaN(local.getTime()) ? null : local.toISOString();
}


function escapeHTML(value) {
    return String(value).replace(/[&<>"']/g, character => ({
        "&": "&amp;",
        "<": "&lt;",
        ">": "&gt;",
        '"': "&quot;",
        "'": "&#39;"
    })[character]);
}


function getProviderName(provider) {
    return `${provider.firstName} ${provider.lastName}`.trim();
}


function getInitials(provider) {
    return (
        provider.firstName.charAt(0) +
        provider.lastName.charAt(0)
    ).toUpperCase();
}


function getProviderById(id) {
    return providers.find(provider => provider.id === id);
}


function normalizeFilterValue(value) {
    return String(value ?? "").trim().toLocaleLowerCase();
}


function isRequiredService(service) {
    return availableServices.includes(service);
}


function isProviderSelected(providerId) {
    return [...selectedProviders.values()].includes(providerId);
}


/* ==================================
   PROJECT INFORMATION
================================== */

function renderProjectInformation() {
    const name = String(project.name || "");
    const location = String(project.location || "Location not set");
    const budget = formatPrice(project.budget);
    const requiredCount = availableServices.length;

    const projectNameInput = document.getElementById("project-name");
    if (projectNameInput && projectNameInput.value !== name) projectNameInput.value = name;
    document.getElementById("project-location").textContent = location;
    document.getElementById("project-budget").textContent = budget;
    document.getElementById("required-count").textContent = requiredCount;

    document.getElementById("details-project-name").textContent = name;
    document.getElementById("details-location").textContent = location;
    document.getElementById("details-budget").textContent = budget;
    document.getElementById("details-required").textContent = requiredCount;

    teamProgressBar.setAttribute("aria-valuemax", requiredCount);
}


/* ==================================
   RENDER PROVIDER CARDS
================================== */

function renderProviders(list) {
    providersGrid.innerHTML = "";

    resultsCount.textContent =
        `${list.length} provider${list.length === 1 ? "" : "s"} found`;

    emptyState.hidden = list.length !== 0;

    list.forEach(provider => {
        const selected = isProviderSelected(provider.id);
        const providerName = escapeHTML(getProviderName(provider));
        const serviceName = escapeHTML(
            provider.displayService || provider.service
        );
        const locationRow = provider.location
            ? `
                <div class="provider-location">
                    <i class="fa fa-map-marker"></i>
                    <span>${escapeHTML(provider.location)}${/Jordan\s*$/i.test(provider.location) ? "" : ", Jordan"}</span>
                </div>
            `
            : "";
        const priceRow = Number.isFinite(provider.price)
            ? `
                <div class="provider-price">
                    <span>Starting from</span>
                    <strong>${formatPrice(provider.price, provider.currency || "JOD")} / ${escapeHTML(pricingUnitText(provider))}</strong>
                </div>
            `
            : "";
        const description = provider.trackingContext && provider.description
            ? `<p class="provider-context-note">${escapeHTML(provider.description)}</p>`
            : "";
        const actions = provider.trackingContext
            ? ""
            : `
                <div class="provider-actions">
                    <button
                        type="button"
                        class="view-profile-btn ${IS_LOGGED_IN ? "" : "login-required"}"
                        data-action="view-profile"
                        data-provider-id="${provider.id}"
                        aria-label="View profile of ${providerName}">
                        <i class="fa fa-user"></i>
                        View Profile
                    </button>
                </div>
            `;

        const card = document.createElement("article");

        card.className =
            `provider-card ${selected ? "selected" : ""}${provider.planTier ? " is-highlighted" : ""}${provider.trackingContext ? " tracking-recommendation" : ""}`;

        card.innerHTML = `
            <div class="provider-card-top">

                <div class="provider-avatar">
                    ${escapeHTML(getInitials(provider))}
                </div>

                <div class="provider-heading">
                    <h3>${providerName}</h3>
                    ${provider.planTier === 2 ? '<span class="featured-badge"><i class="fa fa-star" aria-hidden="true"></i> <span>Featured</span></span>' : ""}

                    <div class="provider-service">
                        ${serviceName}
                    </div>

                    <div class="provider-rating">
                        ${provider.rating ? '<span aria-hidden="true">&#9733;</span>' : ""}
                        <strong>${provider.rating ? provider.rating.toFixed(1) : "New"}</strong>
                    </div>
                </div>

            </div>

            ${description}
            ${locationRow}
            ${priceRow}
            ${actions}
        `;

        providersGrid.appendChild(card);
    });
}


/* ==================================
   SEARCH AND FILTER
================================== */

function getFilteredProviders() {
    let result = [...providers];

    const service = serviceFilter.value;
    const minRating = Number(ratingFilter.value);


    const location = locationFilter.value;

    const query = searchQuery.trim().toLowerCase();


    // Search by name, service, or location

    if (query) {
        result = result.filter(provider => {
            const searchableText = [
                getProviderName(provider),
                provider.service,
                provider.location
            ].join(" ").toLowerCase();

            return searchableText.includes(query);
        });
    }


    // Filter by service

    if (service !== "all") {
        result = result.filter(provider =>
            (provider.services || [provider.service]).some(value => normalizeFilterValue(value) === normalizeFilterValue(service)) ||
            normalizeFilterValue(provider.displayService) === normalizeFilterValue(service)
        );
    }


    // Filter by minimum rating

    result = result.filter(provider =>
        provider.rating >= minRating
    );


    // Filter by location

    if (location !== "all") {
        result = result.filter(provider =>
            normalizeFilterValue(provider.location) === normalizeFilterValue(location)
        );
    }


    // Sorting

    if (sortFilter.value === "any") return result;

    const direction = sortFilter.value === "price-high" ? -1 : 1;
    result.sort((a, b) => {
        const hasA = Number.isFinite(a.price);
        const hasB = Number.isFinite(b.price);
        if (!hasA || !hasB) return Number(hasB) - Number(hasA);
        return direction * (a.price - b.price);
    });

    return result;
}


function applyFilters() {
    const filteredProviders = getFilteredProviders();

    renderProviders(filteredProviders);
}


function clearFilters() {
    searchInput.value = "";
    searchQuery = "";

    serviceFilter.value = "all";
    ratingFilter.value = "0";
    locationFilter.value = "all";
    sortFilter.value = "any";

    applyFilters();
}


function updateTeam() {
    const selectedCount = selectedProviders.size;
    const progressTarget = providers.length;
    const percent = !progressTarget
        ? 0
        : Math.round((selectedCount / progressTarget) * 100);

    teamProgressText.textContent = `${selectedCount} provider${selectedCount === 1 ? "" : "s"} selected`;

    teamProgressPercent.textContent = `${percent}%`;
    progressFill.style.width = `${percent}%`;

    teamProgressBar.setAttribute("aria-valuemax", progressTarget || availableServices.length);
    teamProgressBar.setAttribute(
        "aria-valuenow",
        selectedCount
    );


    teamServices.innerHTML = "";

    let totalPrice = 0;

    if (selectedCount === 0) {
        teamServices.innerHTML = '<p class="team-selection-empty">Choose any providers you need to build your team.</p>';
    }

    selectedProviders.forEach(providerId => {
        const provider = getProviderById(providerId);
        if (!provider) return;
        const service = provider.service;
        const item = document.createElement("div");
        item.className = "team-service-item";

        const calculatedPrice = calculateProviderPrice(provider);
        if (Number.isFinite(calculatedPrice)) totalPrice += calculatedPrice;
        const location = provider.location ? `${provider.location}, Jordan` : "Location not provided";
        const price = Number.isFinite(calculatedPrice) ? formatPrice(calculatedPrice) : "Price on request";
        item.innerHTML = `
            <div class="team-service-top">
                <strong>${escapeHTML(service)}</strong>
                <span class="service-check completed"><i class="fa fa-check"></i></span>
            </div>
            <div class="selected-provider-info">
                <div class="selected-provider-avatar">${escapeHTML(getInitials(provider))}</div>
                <div class="selected-provider-text">
                    <strong>${escapeHTML(getProviderName(provider))}</strong>
                    <span>${escapeHTML(location)}</span>
                </div>
                <button type="button" class="remove-provider-btn" data-action="remove-provider" data-provider-id="${provider.id}" aria-label="Remove ${escapeHTML(getProviderName(provider))}">
                    <i class="fa fa-times"></i>
                </button>
            </div>
            <div class="selected-price">${price}</div>
        `;

        teamServices.appendChild(item);
    });

    teamTotalPrice.textContent = formatPrice(totalPrice);
    project.budget = totalPrice;
    const budgetText = formatPrice(totalPrice);
    const projectBudget = document.getElementById("project-budget");
    const detailsBudget = document.getElementById("details-budget");
    if (projectBudget) projectBudget.textContent = budgetText;
    if (detailsBudget) detailsBudget.textContent = budgetText;

    // Guests can open the login prompt from Send Request even before making a selection.
    const canSendRequest = !IS_LOGGED_IN || selectedCount > 0;
    sendRequestButton.disabled = !canSendRequest;
    sendRequestButton.style.opacity = canSendRequest ? "1" : "0.55";
    sendRequestButton.style.cursor = canSendRequest ? "pointer" : "not-allowed";

    if (!IS_LOGGED_IN) {
        requestNote.textContent = "Please log in before sending your request.";
    } else if (selectedCount === 0) {
        requestNote.textContent = "Select any providers you need to send your request.";
    } else {
        requestNote.textContent = "Your team is ready to receive your request.";
    }
}


/* ==================================
   VIEW PROFILE
================================== */

function viewProviderProfile(providerId) {
    const provider = getProviderById(providerId);

    if (!provider) {
        return;
    }
    // Preserve all previously selected providers while the client books this provider's date and time.
    saveProviderSelectionDraft();
    const params = new URLSearchParams({
        providerId: String(provider.id),
        name: getProviderName(provider),
        service: provider.service,
        rating: String(provider.rating),
        location: provider.location ? `${provider.location}, Jordan` : "Location not provided",
        price: `${provider.price} ${provider.currency || "JOD"}`,
        pricingUnit: provider.pricingUnit || "package",
        pricingQuantity: String(provider.pricingQuantity || 1),
        description: provider.description || "",
        providerType: provider.providerType || "individual"
    });
    window.location.href = `/Client/ProviderProfile/Index?${params}`;
}


/* ==================================
   SEND REQUEST
================================== */

async function sendRequest() {
    // Recheck the Identity cookie on submit so this action never relies on a stale
    // page-level login flag after returning from the login screen.
    try {
        currentUser = await window.TEAMLY.me();
        IS_LOGGED_IN = Boolean(currentUser);
    } catch (error) {
        currentUser = null;
        IS_LOGGED_IN = false;
    }
    document.body.classList.toggle("provider-authenticated", IS_LOGGED_IN);
    document.body.classList.toggle("provider-guest", !IS_LOGGED_IN);
    const projectSummaryCard = document.querySelector(".project-summary");
    const projectDetailsCard = document.querySelector(".details-card");
    if (projectSummaryCard) projectSummaryCard.hidden = !IS_LOGGED_IN;
    if (projectDetailsCard) projectDetailsCard.hidden = !IS_LOGGED_IN;
    if (IS_LOGGED_IN) loadSidebar();
    updateTeam();

    if (!IS_LOGGED_IN) { openAccountModal(); return; }
    if (!currentUser?.roles?.includes("Client")) {
        showMessage("Client account required", "Sign in with a client account to send provider requests.");
        return;
    }
    if (selectedProviders.size === 0) {
        showMessage("Choose providers", "Please select at least one provider before sending your request.");
        return;
    }
    project.name = String(document.getElementById("project-name").value || "").trim();
    if (!project.name) {
        showMessage("Project name required", "Enter a name for your project before sending the request.");
        document.getElementById("project-name").focus();
        return;
    }
    if (!String(project.location || "").trim()) {
        showMessage("Location required", "Open My Profile from the sidebar, add your city and country, then return here to send your request.");
        return;
    }
    const target = openProjects.find(p => p.id === Number(destination.value));
    if (target && target.requests.some(r => ["Pending","Accepted"].includes(r.status) && selectedProviders.has(r.providerProfileId))) {
        showMessage("Provider already requested", "Remove providers who already have a pending or accepted request on this project.");
        return;
    }
    destination.disabled = true;
    sendRequestButton.disabled = true;
    try {
        const team = [...selectedProviders.values()].map(getProviderById).filter(Boolean);
        const appointments = team.map(provider => ({ provider, booking: getProviderBooking(provider) }));
        const missingAppointment = appointments.find(item => !bookingDateTime(item.booking));
        if (missingAppointment) {
            showMessage("Choose a time", `Choose a date and time for ${getProviderName(missingAppointment.provider)} before sending the request.`);
            return;
        }
        // A guest can choose providers and dates without locking a slot. Create
        // server reservations only after they sign in and press Send Request.
        for (const { provider, booking } of appointments) {
            const reservation = await window.TEAMLY.request(`/api/providers/${provider.id}/reservations`, {
                method: "POST", body: { scheduledFor: bookingDateTime(booking), durationHours: Number(booking.durationHours) || 1 }
            });
            booking.reservationId = reservation.id;
        }
        await window.TEAMLY.session.put("provider-bookings", providerBookings);
        const serviceNames = [...new Set(team.map(x => x.service).filter(Boolean))];
        // Use each provider's saved booking quantity here as well as in the UI;
        // otherwise the zero-budget fallback would count only one base package.
        const estimate = team.reduce((sum, provider) => {
            const amount = calculateProviderPrice(provider);
            return sum + (Number.isFinite(amount) ? amount : 0);
        }, 0);
        const eventDate = project.date && !Number.isNaN(Date.parse(project.date)) ? new Date(project.date).toISOString() : bookingDateTime(appointments[0]?.booking);
        const savedProject = target || await window.TEAMLY.request("/api/projects", { method: "POST", body: {
            name: String(project.name || "My project").slice(0, 180),
            description: String(project.description || "Project created from provider selection.").slice(0, 1000),
            location: String(project.location || "").slice(0, 160),
            serviceCategory: String(serviceNames.join(", ") || "Event Planners").slice(0, 100),
            budget: Number(project.budget) > 0 ? Number(project.budget) : estimate,
            eventDate
        }});
        createdProjectId = savedProject.id;
        if (!target) await window.TEAMLY.session.remove("project").catch(() => {});
        let sent = 0;
        for (const { provider, booking } of appointments) {
            await window.TEAMLY.request("/api/requests", { method: "POST", body: {
                projectId: savedProject.id, providerProfileId: provider.id,
                scheduledFor: bookingDateTime(booking),
                offerId: booking.offerId, packageCount: window.TEAMLY.packageCount(booking), deliveryLocation: booking.deliveryLocation, deliveryNotes: booking.deliveryNotes,
                scheduledDurationHours: Number(booking.durationHours) || 1,
                reservationId: Number(booking.reservationId),
                message: `Please contact me about ${booking.service || provider.service || "your service"} on ${booking.date} at ${booking.timeRange || booking.time}.${booking.quantity ? " Quantity: "+pricingUnitText({...booking, pricingQuantity:booking.quantity}) : ""}`
            }});
            sent++;
        }
        // The selection draft is only for the pre-send/login flow. Once every
        // request is saved, clear it so a later visit starts with no providers selected.
        selectedProviders.clear();
        providerBookings = [];
        await providerSelectionDraftWrite.catch(() => {});
        await Promise.all([
            window.TEAMLY.session.remove(providerSelectionKey).catch(() => {}),
            window.TEAMLY.session.remove("provider-bookings").catch(() => {})
        ]);
        updateTeam();
        trackingAfterMessageOk = true;
        showMessage("Requests sent", `Your project is saved. ${sent} provider request${sent === 1 ? " was" : "s were"} sent.`);
    } catch (error) {
        showMessage("Could not send request", error.message || "Please retry.");
    } finally {
        destination.disabled = false;
        sendRequestButton.disabled = selectedProviders.size === 0;
    }
}

/* ==================================
   ACCOUNT MODAL
================================== */

function openAccountModal() {
    accountModal.hidden = false;

    document.body.style.overflow = "hidden";

    document.getElementById("close-account-modal").focus();
}


function closeAccountModal() {
    accountModal.hidden = true;

    document.body.style.overflow = "";
}


async function openContinuePage() {
    /*
      Replace this with your actual registration page path.
    */

    await saveProviderSelectionDraft();
    const returnTo = encodeURIComponent("/Client/Marketplace/Index");
    window.location.href = `/Client/Account/ChooseAccount?returnTo=${returnTo}`;
}


async function openLoginPage() {
    /*
      Replace this with your actual login page path.
    */

    await saveProviderSelectionDraft();
    const returnTo = encodeURIComponent("/Client/Marketplace/Index");
    window.location.href = `/Client/Account/Login?returnTo=${returnTo}`;
}


/* ==================================
   GENERAL MESSAGE MODAL
================================== */

function showMessage(title, message) {
    document.getElementById("message-title").textContent = title;

    document.getElementById("message-text").textContent = message;

    messageModal.hidden = false;

    document.body.style.overflow = "hidden";

    document.getElementById("message-ok-btn").focus();
}


function closeMessageModal() {
    messageModal.hidden = true;
    trackingAfterMessageOk = false;

    document.body.style.overflow = "";
}


/* ==================================
   SIDEBAR
================================== */

async function loadSidebar() {
    if (!IS_LOGGED_IN) {
        return;
    }

    const container = document.getElementById("sidebar-container");

    if (!container) {
        return;
    }
    if (container.querySelector("#sidebar")) {
        window.initializeSidebar?.();
        return;
    }

    try {
        const response = await fetch("../sidebar_client/sidbar.html");

        if (!response.ok) {
            throw new Error(
                `Unable to load sidebar.html: ${response.status}`
            );
        }

        container.innerHTML = await response.text();
        container.hidden = false;
        // The page already includes the shared sidebar stylesheet and script.
        // Initialize explicitly after inserting its markup so this page does
        // not depend on a second, dynamically injected copy of the script.
        window.initializeSidebar?.();

    } catch (error) {
        console.error("Sidebar loading failed:", error);
    }
}


/* ==================================
   EVENT LISTENERS
================================== */

// Search

searchInput.addEventListener("input", () => {
    searchQuery = searchInput.value;
    applyFilters();
});


// Filters

serviceFilter.addEventListener("change", applyFilters);
ratingFilter.addEventListener("change", applyFilters);
locationFilter.addEventListener("change", applyFilters);
sortFilter.addEventListener("change", applyFilters);


// Clear filters

document.getElementById("clear-filters")
    .addEventListener("click", clearFilters);

document.getElementById("empty-clear-btn")
    .addEventListener("click", clearFilters);


// Provider card buttons

providersGrid.addEventListener("click", event => {
    const button = event.target.closest("button[data-action]");

    if (!button) {
        return;
    }

    const action = button.dataset.action;
    const providerId = Number(button.dataset.providerId);



    if (action === "view-profile") {
        viewProviderProfile(providerId);
    }
});


// Your Team buttons

teamServices.addEventListener("click", event => {
    const button = event.target.closest("button[data-action]");

    if (!button) {
        return;
    }

    const action = button.dataset.action;
        const providerId = Number(button.dataset.providerId);


    if (action === "remove-provider") {
        selectedProviders.delete(providerId);

        updateTeam();
        applyFilters();
    }


    if (action === "choose-service") {
        serviceFilter.value = service;

        searchQuery = "";
        searchInput.value = "";

        applyFilters();

        document.querySelector(".provider-list-section")
            .scrollIntoView({
                behavior: "smooth",
                block: "start"
            });
    }
});


// Send request

sendRequestButton.addEventListener("click", sendRequest);


// Account modal

document.getElementById("close-account-modal")
    .addEventListener("click", closeAccountModal);

document.getElementById("continue-btn")
    .addEventListener("click", openContinuePage);

document.getElementById("login-btn")
    .addEventListener("click", openLoginPage);


// Message modal

document.getElementById("close-message-modal")
    .addEventListener("click", closeMessageModal);

document.getElementById("message-ok-btn")
    .addEventListener("click", () => {
        if (trackingAfterMessageOk) {
            window.location.href = createdProjectId ? `/Client/Tracking/Index?projectId=${encodeURIComponent(createdProjectId)}` : "/Client/Tracking/Index";
            return;
        }

        closeMessageModal();
    });


// Clicking the dark background closes the dialogs.

[accountModal, messageModal].forEach(modal => {
    modal.addEventListener("click", event => {
        if (event.target === modal) {
            modal.hidden = true;
            document.body.style.overflow = "";
        }
    });
});


// Escape closes open dialogs.

document.addEventListener("keydown", event => {
    if (event.key === "Escape") {
        closeAccountModal();
        closeMessageModal();
    }
});

const nameField = document.getElementById("project-name");
const nameFeedback = document.getElementById("name-feedback");
let nameRevision = 0;
document.getElementById("edit-project-name")?.addEventListener("click", () => {
    nameField.focus();
    nameField.select();
});
nameField.addEventListener("keydown", event => {
    if (event.key === "Enter" && !event.isComposing) {
        event.preventDefault();
        nameField.blur();
    }
});
nameField.addEventListener("input", event => {
    nameRevision++;
    if (nameFeedback) nameFeedback.textContent = "";
    project.name = event.currentTarget.value.slice(0, 180);
    document.getElementById("details-project-name").textContent = project.name || "My project";
});
nameField.addEventListener("change", async () => {
    const revision = nameRevision;
    const feedback = (message, error = false) => {
        if (!nameFeedback || revision !== nameRevision) return;
        nameFeedback.classList.toggle("name-error", error);
        nameFeedback.textContent = message;
    };
    if (!project.name.trim()) {
        feedback("Enter a project name.", true);
        return;
    }
    try {
        await window.TEAMLY.session.put("project", project);
        feedback("Name saved to draft");
        setTimeout(() => feedback(""), 2500);
    } catch {
        feedback("Could not save the draft. Edit the name to try again.", true);
    }
});


/* ==================================
   INITIALIZE PAGE
================================== */

async function initializeProviderPage() {
    const pageParams = new URLSearchParams(window.location.search);
    try {
        currentUser = await authReady;
        IS_LOGGED_IN = Boolean(currentUser);
        document.body.classList.add(IS_LOGGED_IN ? "provider-authenticated" : "provider-guest");
        // Load the workspace sidebar immediately after checking the Identity cookie.
        // Do not wait for provider/service data: those API calls can fail independently.
        if (IS_LOGGED_IN) await loadSidebar();
        const projectSummaryCard = document.querySelector(".project-summary");
        const projectDetailsCard = document.querySelector(".details-card");
        if (projectSummaryCard) projectSummaryCard.hidden = !IS_LOGGED_IN;
        if (projectDetailsCard) projectDetailsCard.hidden = !IS_LOGGED_IN;

        if (IS_LOGGED_IN && currentUser?.roles?.includes("Client")) {
            try {
                const clientProfile = await window.TEAMLY.request("/api/clients/me");
                registeredClientLocation = String(clientProfile?.location || "").trim();
                project.location = registeredClientLocation;
            } catch (error) {
                console.warn("Could not load the registered client location.", error);
            }
        }

        const [serviceData, directory] = await Promise.all([
            window.TEAMLY.request("/api/services"),
            window.TEAMLY.request("/api/providers")
        ]);
        availableServices = serviceData.map(item => item.name);
        providers = directory.map(item => {
            const parts = String(item.name || item.displayBusinessName || "Provider").split(/\\s+/);
            return {
                id: item.id, firstName: parts.shift() || "Provider", lastName: parts.join(" "),
                service: item.service, services: String(item.service || "").split(",").map(value => value.trim()).filter(Boolean), rating: Number(item.averageRating) || 0,
                location: item.location || "", price: item.startingPrice == null ? null : Number(item.startingPrice),
                currency: "JOD", pricingUnit: item.pricingUnit || "package", pricingQuantity: item.pricingQuantity || 1,
                description: item.description || "", providerType: item.providerType, planTier: Number(item.planTier) || 0
            };
        });
        availableServices.forEach(service => {
            if (![...serviceFilter.options].some(option => option.value === service)) serviceFilter.add(new Option(service, service));
        });

        providerBookings = await window.TEAMLY.session.get("provider-bookings").catch(() => []) || [];
        const draftProject = await window.TEAMLY.session.get("project").catch(() => null);
        if (draftProject && typeof draftProject === "object") {
            project = { ...project, ...draftProject };
        }
        // The client's registration profile is authoritative; a stale temporary
        // draft must not replace the location saved in their account.
        if (registeredClientLocation) project.location = registeredClientLocation;
        renderProjectInformation();

        const requestedService = pageParams.get("service");
        if (requestedService && [...serviceFilter.options].some(option => option.value === requestedService)) serviceFilter.value = requestedService;

        let restoredDraft = false, restoredScrollY = 0;
        let draft = await window.TEAMLY.session.get(providerSelectionKey).catch(() => null);
        // Older saved drafts did not record whether their provider choices were
        // submitted. Drop such a draft when those providers already have requests.
        if (draft && !Number.isFinite(draft.savedAt) && Array.isArray(draft.selected) && draft.selected.length) {
            const oldSelectedIds = draft.selected.map(([, providerId]) => Number(providerId)).filter(Number.isFinite);
            const oldRequests = await window.TEAMLY.request("/api/requests").catch(() => []);
            const previouslySubmitted = oldSelectedIds.length > 0 && oldSelectedIds.every(providerId =>
                oldRequests.some(request => Number(request.providerProfileId) === providerId));
            if (previouslySubmitted) {
                await Promise.all([
                    window.TEAMLY.session.remove(providerSelectionKey).catch(() => {}),
                    window.TEAMLY.session.remove("provider-bookings").catch(() => {})
                ]);
                providerBookings = [];
                draft = null;
            }
        }
        if (draft && Array.isArray(draft.selected)) {
            draft.selected.forEach(([, providerId]) => {
                const id = Number(providerId);
                if (providers.some(provider => provider.id === id)) selectedProviders.set(id, id);
            });
            if (draft.filters) {
                [[serviceFilter, draft.filters.service], [ratingFilter, draft.filters.rating],
                    [locationFilter, draft.filters.location], [sortFilter, draft.filters.sort]].forEach(([control, value]) => {
                    if (control && [...control.options].some(option => option.value === value)) control.value = value;
                });
            }
            if (typeof draft.searchQuery === "string") searchQuery = draft.searchQuery;
            if (Number.isFinite(draft.scrollY)) restoredScrollY = draft.scrollY;
            if (searchInput) searchInput.value = searchQuery;
            restoredDraft = selectedProviders.size > 0;
            await window.TEAMLY.session.remove(providerSelectionKey).catch(() => {});
        }

        if (currentUser?.roles?.includes("Client")) {
            const groups = await window.TEAMLY.request("/api/projects/request-groups").catch(() => []);
            openProjects = groups.filter(p => p.canAdd);
            for (const p of openProjects) destination.add(new Option(p.name + " · #" + p.id, p.id));
            destination.parentElement.hidden = !openProjects.length;
            if (draft?.destinationId && openProjects.some(p => p.id === Number(draft.destinationId))) {
                destination.value = draft.destinationId;
                chooseDestination();
            }
        }

        const selectedProviderName = pageParams.get("profileSelected");
        const selectedId = Number(pageParams.get("providerId"));
        const chosenProvider = providers.find(provider => (selectedId && provider.id === selectedId) ||
            (selectedProviderName && getProviderName(provider).toLocaleLowerCase() === selectedProviderName.trim().toLocaleLowerCase()));
        if (chosenProvider) selectedProviders.set(chosenProvider.id, chosenProvider.id);
        if (selectedProviderName || selectedId) {
            pageParams.delete("profileSelected"); pageParams.delete("selectedService"); pageParams.delete("providerId");
            const cleanQuery = pageParams.toString();
            window.history.replaceState({}, "", `${window.location.pathname}${cleanQuery ? `?${cleanQuery}` : ""}${window.location.hash}`);
        }

        applyFilters(); updateTeam();
        if (restoredDraft && restoredScrollY > 0) window.scrollTo(0, restoredScrollY);
    } catch (error) {
        providers = []; availableServices = [];
        renderProjectInformation(); applyFilters(); updateTeam();
        showMessage("Provider directory unavailable", error.message || "Please refresh and try again.");
    }
}
initializeProviderPage();





