// ========================================
// Provider Profile Data
// ========================================

const params = new URLSearchParams(window.location.search);
function fitProfileBesideSidebar() {
    const page = document.querySelector(".profile-page");
    const sidebar = document.getElementById("sidebar");
    if (!page || !sidebar) return;

    if (window.matchMedia("(max-width: 768px)").matches) {
        ["box-sizing", "width", "max-width", "margin-left", "margin-right"].forEach(name => page.style.removeProperty(name));
        return;
    }

    const sidebarWidth = Math.ceil(sidebar.getBoundingClientRect().width);
    const leftSpace = sidebarWidth + 24;
    page.style.setProperty("box-sizing", "border-box", "important");
    page.style.setProperty("width", `min(1240px, calc(100% - ${leftSpace + 24}px))`, "important");
    page.style.setProperty("max-width", "none", "important");
    page.style.setProperty("margin-left", `${leftSpace}px`, "important");
    page.style.setProperty("margin-right", "24px", "important");
}

async function initializeProfileSidebar() {
    try {
        const user = await window.TEAMLY.me();
        document.body.classList.add("profile-authenticated");
        document.body.classList.remove("profile-guest");
        const container = document.getElementById("sidebar-container");
        if (!container || container.querySelector("#sidebar")) return;
        const response = await fetch("../sidebar_client/sidbar.html", { credentials: "same-origin", cache: "no-cache" });
        if (!response.ok) throw new Error(`Sidebar request failed (${response.status}).`);
        container.innerHTML = await response.text();
        container.hidden = false;
        window.initializeSidebar?.();
        requestAnimationFrame(fitProfileBesideSidebar);
        window.addEventListener("resize", fitProfileBesideSidebar);
    } catch {
        document.body.classList.add("profile-guest");
        document.body.classList.remove("profile-authenticated");
    }
}
initializeProfileSidebar();

const profileBackLink = document.querySelector(".profile-header .back-link");
if (profileBackLink && params.get("returnTo") === "tracking") {
    const tracking = new URL("/Client/Tracking/Index", location.origin);
    for (const key of ["projectId", "requestId"]) {
        if (/^\d+$/.test(params.get(key))) tracking.searchParams.set(key, params.get(key));
    }
    profileBackLink.href = tracking.href;
    profileBackLink.innerHTML = '<i class="fa fa-arrow-left"></i> Back to Tracking';
}

const provider = {
    id: Number(params.get("providerId")) || null,
    name: params.get("name") || "Provider profile",
    service: params.get("service") || "Photography",
    rating: params.get("rating") || "4.8",
    location: params.get("location") || "Amman, Jordan",
    price: params.get("price") || "100 JOD",
    pricingUnit: params.get("pricingUnit") || "package",
    pricingQuantity: Math.max(1, Number(params.get("pricingQuantity")) || 1),
    description:
        params.get("description") ||
        "Capturing beautiful moments and creating memorable photography experiences.",
    providerType: params.get("providerType") || "individual",

    video: params.get("video") || "",

    bookedDays: [],
    bookedTimesByDay: {}
};

const pricingUnitLabels = {
    hour: ["hour", "hours"], photo: ["photo", "photos"], video: ["finished video", "finished videos"],
    favor: ["favor", "favors"], item: ["item", "items"], package: ["package", "packages"]
};
function rateUnitText(quantity = provider.pricingQuantity) {
    const labels = pricingUnitLabels[provider.pricingUnit] || ["service unit", "service units"];
    return `${quantity} ${quantity === 1 ? labels[0] : labels[1]}`;
}
function estimatePrice(quantity) {
    if(offerField.dataset.price) {
        const unit = Number(offerField.dataset.price);
        return Math.round(unit * 100) * packageCount(quantity) / 100;
    }
    const price = Number.parseFloat(provider.price);
    if (!Number.isFinite(price) || quantity < 1) return null;
    return provider.pricingUnit === "hour"
        ? (quantity / provider.pricingQuantity) * price
        : Math.ceil(quantity / provider.pricingQuantity) * price;
}


// ========================================
// Display Provider Information
// ========================================

function displayProvider() {
    document.getElementById("provider-name").textContent = provider.name;

    document.getElementById("provider-service").textContent =
        provider.service;

    document.getElementById("provider-rating").textContent =
        provider.rating;

    document.getElementById("provider-location").textContent =
        provider.location;

    document.getElementById("provider-description").textContent =
        provider.description;

    const rateText = `${provider.price} / ${rateUnitText()}`;
    document.getElementById("provider-price").textContent = rateText;

    document.getElementById("provider-avatar").textContent =
        provider.name.trim().charAt(0).toUpperCase() || "P";

    document.getElementById("detail-service").textContent =
        provider.service;

    document.getElementById("detail-location").textContent =
        provider.location;

    document.getElementById("detail-rating").textContent =
        `${provider.rating} / 5`;

    document.getElementById("detail-price").textContent = rateText;

}


// ========================================
// Portfolio Image Viewer
// ========================================

let portfolioButtons = Array.from(document.querySelectorAll(".portfolio-item"));

const imageModal = document.getElementById("image-modal");
const expandedImage = document.getElementById("expanded-image");

let currentImageIndex = 0;

function showPortfolioImage(index) {
    if (portfolioButtons.length === 0) return;

    currentImageIndex =
        (index + portfolioButtons.length) % portfolioButtons.length;

    const button = portfolioButtons[currentImageIndex];
    const image = button.querySelector("img");

    expandedImage.src = button.dataset.image;
    expandedImage.alt = image.alt;

    imageModal.hidden = false;
    document.getElementById("close-image").focus();
}

portfolioButtons.forEach((button, index) => {
    button.addEventListener("click", () => {
        showPortfolioImage(index);
    });
});

document.getElementById("previous-image").addEventListener("click", () => {
    showPortfolioImage(currentImageIndex - 1);
});

document.getElementById("next-image").addEventListener("click", () => {
    showPortfolioImage(currentImageIndex + 1);
});

function closeImageModal() {
    imageModal.hidden = true;
}

document.getElementById("close-image").addEventListener(
    "click",
    closeImageModal
);

imageModal.addEventListener("click", event => {
    if (event.target === imageModal) {
        closeImageModal();
    }
});

document.addEventListener("keydown", event => {
    if (event.key === "Escape") {
        if (!imageModal.hidden) closeImageModal();
        if (!profileVideoModal.hidden) closeProfileVideo();
        return;
    }

    if (imageModal.hidden) return;

    if (event.key === "ArrowRight") {
        showPortfolioImage(currentImageIndex + 1);
    }

    if (event.key === "ArrowLeft") {
        showPortfolioImage(currentImageIndex - 1);
    }
});


// Update portfolio count

function renderPortfolioImages(items) {
    const grid = document.getElementById("portfolio-grid");
    grid.replaceChildren();
    const imageItems = items.filter(item => !isPortfolioVideo(item.assetUrl));
    imageItems.forEach((item, index) => {
        const button = document.createElement("button");
        button.className = "portfolio-item";
        button.type = "button";
        button.setAttribute("aria-label", `View portfolio image ${index + 1}: ${item.title || "Provider work"}`);
        button.dataset.image = item.assetUrl;
        const image = document.createElement("img");
        image.src = item.assetUrl;
        image.alt = item.title || `Provider portfolio image ${index + 1}`;
        const overlay = document.createElement("span");
        overlay.innerHTML = '<i class="fa fa-search-plus" aria-hidden="true"></i>';
        button.append(image, overlay);
        grid.append(button);
    });
    portfolioButtons = Array.from(grid.querySelectorAll(".portfolio-item"));
    portfolioButtons.forEach((button, index) => button.addEventListener("click", () => showPortfolioImage(index)));
    document.getElementById("portfolio-count").textContent = `${imageItems.length} Photos`;
}

function isPortfolioVideo(url) {
    return /\.(mp4|mov|webm)(?:$|[?#])/i.test(String(url || ""));
}

const profileVideoModal = document.getElementById("profile-video-modal");
const profileVideoPlayer = document.getElementById("profile-video-player");
let lastVideoButton = null;

function openProfileVideo(url, button) {
    lastVideoButton = button;
    profileVideoPlayer.src = url;
    profileVideoModal.hidden = false;
    document.body.style.overflow = "hidden";
    profileVideoPlayer.play().catch(() => {});
    document.getElementById("close-profile-video").focus();
}

function closeProfileVideo() {
    profileVideoPlayer.pause();
    profileVideoPlayer.removeAttribute("src");
    profileVideoPlayer.load();
    profileVideoModal.hidden = true;
    document.body.style.overflow = "";
    lastVideoButton?.focus();
}

document.getElementById("close-profile-video").addEventListener("click", closeProfileVideo);
profileVideoModal.addEventListener("click", event => {
    if (event.target === profileVideoModal) closeProfileVideo();
});

function renderProfileVideos(items) {
    const list = document.getElementById("video-buttons");
    list.replaceChildren();
    const videos = items.filter(item => isPortfolioVideo(item.assetUrl));
    if (videos.length === 0 && provider.video) videos.push({ assetUrl: provider.video, title: "Profile video" });
    list.closest(".video-section").hidden = videos.length === 0;
    videos.forEach((video, index) => {
        const button = document.createElement("button");
        button.className = "video-button";
        button.type = "button";
        button.innerHTML = '<i class="fa fa-video-camera" aria-hidden="true"></i>';
        button.append(document.createTextNode(video.title || `Watch Video ${index + 1}`));
        button.addEventListener("click", () => openProfileVideo(video.assetUrl, button));
        list.append(button);
    });
}


// ========================================
// Availability Calendar
// ========================================

const calendarDays = document.getElementById("calendar-days");
const calendarMonth = document.getElementById("calendar-month");
const selectedDateMessage = document.getElementById("selected-date");
const detailAvailability = document.getElementById("detail-availability");
const timeAvailability = document.getElementById("time-availability");
const availabilityNote = document.getElementById("availability-note");
const timeOptions = document.getElementById("time-options");
const selectedTimeMessage = document.getElementById("selected-time");
selectedTimeMessage.setAttribute("aria-atomic","true");
const durationSelect = document.getElementById("duration-hours");
durationSelect.parentElement.insertAdjacentHTML("afterend", `
    <div id="booking-options">
        <section class="booking-info">
            <h3><i class="fa fa-calendar-o" aria-hidden="true"></i> Booking details</h3>
            <div class="booking-fields">
                <div>
                    <div class="end-fields">
                        <label>End date<input type="date" id="booking-end-date" aria-describedby="booking-duration"></label>
                        <label>Time · Amman<select id="booking-end-time" aria-describedby="booking-duration"><option value="">Select time</option></select></label>
                    </div>
                    <small id="booking-duration" aria-live="polite"></small>
                </div>
                <label>Location<input dir="auto" id="delivery-location" maxlength="300" placeholder="Venue or street address"></label>
            </div>
            <label>Notes (optional)<textarea dir="auto" id="delivery-notes" maxlength="1500" rows="2" placeholder="Add access instructions or special requests"></textarea></label>
        </section>
        <section class="booking-terms" aria-labelledby="terms-title">
            <div class="terms-heading">
                <h3 id="terms-title"><i class="fa fa-file-text-o" aria-hidden="true"></i> Terms</h3>
                <label id="offer-label" hidden>Service<select id="offer-select"></select></label>
            </div>
            <div id="offer-summary" aria-live="polite"></div>
        </section>
    </div>`);
const endDate = document.getElementById("booking-end-date");
const endTime = document.getElementById("booking-end-time");
for (let h = 0; h < 24; h++) {
    endTime.add(new Option(formatClock(h * 60), String(h).padStart(2, "0") + ":00"));
}
function bookingEnd() {
    return endDate.value && endTime.value ? endDate.value + "T" + endTime.value : "";
}
function endLabel() {
    return endDate.value + " " + endTime.selectedOptions[0].text;
}
const offerField = document.getElementById("offer-select");
function ammanStart() {
    const minutes = timeToMinutes(selectedTime);
    return new Date(Date.UTC(selectedDate.getFullYear(), selectedDate.getMonth(), selectedDate.getDate(),
        Math.floor(minutes / 60) - 3, minutes % 60));
}
function durationChanged() {
    if (!selectedDate || !selectedTime || !bookingEnd()) {
        selectedDurationHours = null;
        document.getElementById("booking-duration").textContent = "";
        return;
    }
    const hours = (new Date(bookingEnd() + "+03:00") - ammanStart()) / 3600000;
    selectedDurationHours = Number.isInteger(hours) && hours > 0 && hours <= 8760 ? hours : null;
    document.getElementById("booking-duration").textContent = selectedDurationHours
        ? [Math.floor(hours / 24), hours % 24].map((n,i) => n ? n+" "+(i?"hour":"day")+(n===1?"":"s") : "").filter(Boolean).join(" · ") : "Choose a later end time in whole hours.";
}
function packageCount(quantity = selectedBookingQuantity) {
    return quantity ? Math.ceil(quantity / provider.pricingQuantity) : 1;
}
function refreshEnd(){
    durationChanged();
    if(!selectedTime || !selectedDate) return;
    if(!selectedDurationHours) {
        selectedTimeMessage.textContent="Choose a valid end time.";
        return;
    }
    if(provider.pricingUnit==="hour") selectedBookingQuantity=selectedDurationHours;
    const price=estimatePrice(selectedBookingQuantity);
    detailAvailability.textContent=selectedTime+" – "+endLabel();
    selectedTimeMessage.textContent=detailAvailability.textContent;
    if(!selectedBookingQuantity || !Number.isFinite(price)) return;
    const format = n => n.toLocaleString("en-US", {maximumFractionDigits:2});
    const total = document.createElement("strong");
    total.className = "booking-total";
    const unit = Number(offerField.dataset.price) || Number.parseFloat(provider.price);
    const count = packageCount();
    const units = provider.pricingQuantity === 1 ? rateUnitText(count) : count + " × " + rateUnitText();
    total.textContent = units + " × " + format(unit) + " JOD";
    const amount = document.createElement("span");
    amount.textContent = "Total "+format(price)+" JOD";
    total.append(amount);
    selectedTimeMessage.append(total);
    if (offerField.dataset.deposit) {
        const cents = Math.round(price * 100);
        const rate = Math.round(Number(offerField.dataset.deposit) * 100);
        const deposit = offerField.dataset.fixed === "true" ? rate : Math.round(cents * rate / 10000);
        const fee = Math.round(cents * 15 / 100);
        const breakdown = document.createElement("div");
        breakdown.textContent = "Due on acceptance: " + ((deposit + fee)/100).toFixed(2)
            + " JOD (deposit " + (deposit/100).toFixed(2) + " + TEAMLY fee 15% " + (fee/100).toFixed(2)
            + "). Remaining service balance: " + ((cents - deposit)/100).toFixed(2) + " JOD.";
        selectedTimeMessage.append(breakdown);
    }
}
endDate.onchange = endTime.onchange = refreshEnd;
function renderOfferTerms(t) {
    const host = document.getElementById("offer-summary");
    const prices = document.createElement("dl");
    prices.className = "terms-prices";
    const policies = document.createElement("dl");
    policies.className = "terms-policies";
    function row(list, title, value) {
        if (value == null || !String(value).trim()) return;
        const pair = document.createElement("div");
        const label = document.createElement("dt");
        const detail = document.createElement("dd");
        label.textContent = title;
        detail.dir = "auto";
        detail.textContent = value;
        pair.append(label, detail);
        list.append(pair);
    }
    row(prices, provider.pricingQuantity === 1 ? "Price per " + unitLabels[0] : "Price per " + rateUnitText(), t.Price + " JOD");
    row(prices, "Deposit", t.Deposit + (t.Fixed ? " JOD" : "%"));
    for (const [key,title] of Object.entries({
        Description:"What’s included", Cancellation:"Cancellation policy", Refund:"Deposit refunds",
        Delivery:"Delivery & setup", Returns:"Return & pickup", Care:"Care & responsibility",
        Late:"Late fees", Notes:"Additional terms"
    })) row(policies, title, t[key]);
    host.replaceChildren(prices, policies);
    if (t.Rules?.length) {
        const heading = document.createElement("h4");
        heading.textContent = "Damage & loss fees";
        host.append(heading);
        for (const rule of t.Rules) {
            const fees = document.createElement("dl");
            fees.className = "terms-policies terms-fees";
            row(fees, "Item", rule.Item);
            row(fees, "Condition", rule.Damage);
            row(fees, "Details", rule.Description);
            row(fees, "Fee per unit", rule.Fee + " JOD");
            row(fees, "Maximum units", rule.Quantity);
            host.append(fees);
        }
    }
}
async function loadOffers(id) {
    const published = await window.TEAMLY.request("/api/terms/provider/" + id);
    const matchingOffer = params.get("returnTo") === "tracking" && params.get("offerId");
    const offers = matchingOffer ? published.filter(o => String(o.id) === matchingOffer) : published;
    if (!offers.length) {
        document.getElementById("offer-summary").textContent = "The provider must submit approved terms before you can pay.";
        return;
    }
    document.getElementById("offer-label").hidden = false;
    for (const o of offers) {
        o.terms = JSON.parse(o.content);
        offerField.add(new Option(o.terms.Service, o.id));
    }
    offerField.onchange = () => {
        const t = offers[offerField.selectedIndex].terms;
        offerField.dataset.price=t.Price;
        offerField.dataset.deposit=t.Deposit;
        offerField.dataset.fixed=String(t.Fixed);
        const rate = t.Price+" JOD / "+rateUnitText();
        document.getElementById("provider-price").textContent=rate+" · "+t.Service;
        document.getElementById("detail-price").textContent=rate;
        provider.service=t.Service;
        refreshEnd();
        renderOfferTerms(t);
    };
    offerField.onchange();
}
const durationControlLabel = document.querySelector("label[for='duration-hours']");
let unitLabels;
function refreshPricingLabels() {
    unitLabels = pricingUnitLabels[provider.pricingUnit] || ["service unit", "service units"];
    durationControlLabel.textContent = provider.pricingUnit === "hour"
        ? "How many consecutive hours?"
        : `How many ${unitLabels[1]} do you need?`;
}
refreshPricingLabels();
const availabilityTimeSlots = [
    "9:00 AM", "10:00 AM", "11:00 AM", "12:00 PM",
    "1:00 PM", "2:00 PM", "3:00 PM", "4:00 PM",
    "5:00 PM", "6:00 PM", "7:00 PM"
];

let displayedYear = new Date().getFullYear();
let displayedMonth = new Date().getMonth();

let selectedDate = null;
let selectedTime = null;
let selectedDurationHours = null;
let selectedBookingQuantity = null;

function selectCalendarDate(day) {
    selectedDate = new Date(displayedYear, displayedMonth, day);
    selectedTime = null;
    selectedDurationHours = null;
    selectedBookingQuantity = null;
    renderCalendar();
    selectedDateMessage.textContent =
        `Selected date: ${selectedDate.toLocaleDateString("en-US", {
            weekday: "long", month: "long", day: "numeric", year: "numeric"
        })}. Choose a time below.`;
    renderTimeAvailability(selectedDate);
}

function getBookedTimes(date) {
    const key = `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
    return provider.bookedTimesByDay[key] || [];
}

function isFullyBooked(date, bookedTimes = getBookedTimes(date)) {
    return provider.bookedDays.includes(date.getDate()) ||
        availabilityTimeSlots.every(time => bookedTimes.includes(time));
}

function renderTimeAvailability(date) {
    timeAvailability.hidden = false;
    timeOptions.replaceChildren();
    selectedTimeMessage.textContent = "";
    durationSelect.replaceChildren(new Option("Choose a start time first", ""));
    durationSelect.disabled = true;

    const bookedTimes = getBookedTimes(date);
    const fullDay = isFullyBooked(date, bookedTimes);
    availabilityNote.hidden = !fullDay && bookedTimes.length === 0;
    availabilityNote.textContent = fullDay
        ? "This day is fully booked. Please choose another date."
        : bookedTimes.length
            ? `Booked hours for this day: ${bookedTimes.join(", ")}.`
            : "";

    if (fullDay) detailAvailability.textContent = "Fully booked";
    else if (bookedTimes.length) detailAvailability.textContent = "Limited availability";
    else detailAvailability.textContent = "Available";
    detailAvailability.classList.toggle("is-booked", fullDay || bookedTimes.length > 0);

    availabilityTimeSlots.forEach(time => {
        const button = document.createElement("button");
        const isBooked = fullDay || bookedTimes.includes(time);
        button.type = "button";
        button.className = isBooked ? "time-slot booked" : "time-slot";
        button.textContent = time;
        button.disabled = isBooked;
        button.setAttribute("aria-label", isBooked ? `${time}, booked` : `Choose ${time}`);
        if (!isBooked) {
            button.addEventListener("click", () => {
                selectedTime = time;
                endDate.value = endTime.value = "";
                document.getElementById("booking-duration").textContent = "";
                selectedDurationHours = null;
                selectedBookingQuantity = null;
                timeOptions.querySelectorAll(".time-slot.selected").forEach(slot => slot.classList.remove("selected"));
                button.classList.add("selected");
                populateDurationOptions(time, bookedTimes);
                selectedTimeMessage.textContent = provider.pricingUnit === "hour"
                    ? `Start time: ${time}. Choose how many consecutive hours you need.`
                    : `Start time: ${time}. Choose how many ${unitLabels[1]} you need.`;
                detailAvailability.textContent = `Starts at ${time}`;
                detailAvailability.classList.remove("is-booked");
            });
        }
        timeOptions.append(button);
    });
}

function timeToMinutes(time) {
    const match = /^(\d{1,2}):(\d{2})\s*(AM|PM)$/i.exec(time);
    if (!match) return NaN;
    let hour = Number(match[1]) % 12;
    if (match[3].toUpperCase() === "PM") hour += 12;
    return hour * 60 + Number(match[2]);
}

function formatClock(minutes) {
    const hour24 = Math.floor(minutes / 60) % 24;
    const minute = minutes % 60;
    const suffix = hour24 >= 12 ? "PM" : "AM";
    const hour12 = hour24 % 12 || 12;
    return `${hour12}:${String(minute).padStart(2, "0")} ${suffix}`;
}

function populateDurationOptions(startTime, bookedTimes) {
    const startIndex = availabilityTimeSlots.indexOf(startTime);
    durationSelect.replaceChildren(new Option(provider.pricingUnit === "hour" ? "Choose hours" : "Choose quantity", ""));
    durationSelect.disabled = false;
    if (provider.pricingUnit !== "hour") {
        [...Array.from({ length: 100 }, (_, index) => index + 1), 150, 200, 250, 500].forEach(quantity => {
            durationSelect.add(new Option(`${quantity} ${quantity === 1 ? unitLabels[0] : unitLabels[1]}`, String(quantity)));
        });
        return;
    }

    let maxHours = 0;
    for (let index = startIndex; index < availabilityTimeSlots.length && index < startIndex + 8; index++) {
        if (bookedTimes.includes(availabilityTimeSlots[index])) break;
        maxHours++;
    }

    for (let hours = 1; hours <= maxHours; hours++) {
        durationSelect.add(new Option(`${hours} ${hours === 1 ? "hour" : "hours"}`, String(hours)));
    }
    durationSelect.disabled = maxHours === 0;
    durationSelect.value = "";
}

durationSelect.addEventListener("change", () => {
    selectedBookingQuantity = Number(durationSelect.value) || null;
    selectedDurationHours = provider.pricingUnit === "hour" ? selectedBookingQuantity : 1;
    if (!selectedDate || !selectedTime || !selectedBookingQuantity) {
        selectedTimeMessage.textContent = "Choose a quantity to see your estimated total.";
        return;
    }
    if(!bookingEnd() || provider.pricingUnit==="hour") [endDate.value, endTime.value] = new Date(ammanStart().getTime() + (selectedDurationHours + 3) * 3600000).toISOString().slice(0,16).split("T");
    refreshEnd();
});

function renderCalendar() {
    calendarDays.innerHTML = "";

    const monthName = new Date(
        displayedYear,
        displayedMonth,
        1
    ).toLocaleDateString("en-US", {
        month: "long",
        year: "numeric"
    });

    calendarMonth.textContent = monthName;

    // First weekday of the displayed month.
    const firstWeekday = new Date(
        displayedYear,
        displayedMonth,
        1
    ).getDay();

    // Number of days in the displayed month.
    const daysInMonth = new Date(
        displayedYear,
        displayedMonth + 1,
        0
    ).getDate();

    const today = new Date();
    today.setHours(0, 0, 0, 0);

    // Add empty cells before day 1.
    for (let i = 0; i < firstWeekday; i++) {
        const emptyCell = document.createElement("div");

        emptyCell.className = "calendar-day empty";
        emptyCell.setAttribute("aria-hidden", "true");

        calendarDays.appendChild(emptyCell);
    }

    for (let day = 1; day <= daysInMonth; day++) {
        const button = document.createElement("button");

        button.type = "button";
        button.className = "calendar-day";
        button.textContent = day;

        const date = new Date(
            displayedYear,
            displayedMonth,
            day
        );

        const isPast = date < today;
        const bookedTimes = getBookedTimes(date);
        const isBooked = provider.bookedDays.includes(day) ||
            availabilityTimeSlots.every(time => bookedTimes.includes(time));
        const hasBookedTimes = bookedTimes.length > 0 && !isBooked;
        const isSelected =
            selectedDate &&
            selectedDate.getFullYear() === displayedYear &&
            selectedDate.getMonth() === displayedMonth &&
            selectedDate.getDate() === day;

        if (isPast) {
            button.classList.add("past");
            button.disabled = true;
            button.title = "This date has already passed.";

        } else if (isBooked) {
            button.classList.add("booked");
            button.textContent = `${day} ×`;
            button.title = "This date is fully booked. Select it to view details.";
            button.addEventListener("click", () => selectCalendarDate(day));

        } else {
            button.classList.add("available");
            if (hasBookedTimes) button.classList.add("partially-booked");
            button.title = hasBookedTimes
                ? `Partially booked: ${bookedTimes.join(", ")}. Select to see times.`
                : "Select this available date.";
            button.addEventListener("click", () => selectCalendarDate(day));
        }

        if (isSelected) {
            button.classList.add("selected");
        }

        calendarDays.appendChild(button);
    }
}


// Previous month

document.getElementById("previous-month").addEventListener("click", () => {
    displayedMonth--;

    if (displayedMonth < 0) {
        displayedMonth = 11;
        displayedYear--;
    }

    selectedDate = null;
    selectedTime = null;
    selectedDurationHours = null;
    selectedBookingQuantity = null;
    timeAvailability.hidden = true;
    detailAvailability.classList.remove("is-booked");

    selectedDateMessage.textContent =
        "Select an available date to check availability.";

    detailAvailability.textContent = "Check calendar";

    loadProviderAvailability().then(renderCalendar).catch(error => console.error("Availability could not be refreshed:", error));
});


// Next month

document.getElementById("next-month").addEventListener("click", () => {
    displayedMonth++;

    if (displayedMonth > 11) {
        displayedMonth = 0;
        displayedYear++;
    }

    selectedDate = null;
    selectedTime = null;
    selectedDurationHours = null;
    selectedBookingQuantity = null;
    timeAvailability.hidden = true;
    detailAvailability.classList.remove("is-booked");

    selectedDateMessage.textContent =
        "Select an available date to check availability.";

    detailAvailability.textContent = "Check calendar";

    loadProviderAvailability().then(renderCalendar).catch(error => console.error("Availability could not be refreshed:", error));
});


// ========================================
// Select Provider
// ========================================

function buildSelectedProvider() {
    return {
        id: provider.id,
        name: provider.name,
        service: provider.service,
        rating: Number(provider.rating) || 0,
        location: provider.location,
        price: Number.parseFloat(provider.price) || 0,
        pricingUnit: provider.pricingUnit,
        pricingQuantity: provider.pricingQuantity,
        quantity: selectedBookingQuantity,
        packageCount: packageCount(),
        estimatedPrice: estimatePrice(selectedBookingQuantity),
        replacesProviderId: params.get("returnTo") === "tracking" ? Number(params.get("trackingProviderId")) || undefined : undefined,
        bio: provider.description,
        date: [selectedDate.getFullYear(), String(selectedDate.getMonth() + 1).padStart(2, "0"), String(selectedDate.getDate()).padStart(2, "0")].join("-"),
        time: selectedTime,
        scheduledFor: ammanStart().toISOString(),
        offerPrice: Number(offerField.dataset.price)||null,
        offerId: Number(offerField.value) || null,
        deliveryLocation: document.getElementById("delivery-location").value,
        deliveryNotes: document.getElementById("delivery-notes").value,
        durationHours: selectedDurationHours,
        endTime: formatClock(timeToMinutes(selectedTime) + selectedDurationHours * 60),
        timeRange: selectedTime+" – "+endLabel()
    };
}

async function persistProviderSelection(selectedProvider) {
    const message = document.getElementById("select-message");
    try {
        const reservation = await window.TEAMLY.request(`/api/providers/${provider.id}/reservations`, {
            method: "POST", body: { scheduledFor: selectedProvider.scheduledFor, durationHours: selectedProvider.durationHours }
        });
        selectedProvider.reservationId = reservation.id;
        const savedBookings = await window.TEAMLY.session.get("provider-bookings").catch(() => []);
        const bookings = Array.isArray(savedBookings) ? savedBookings : [];
        const existingIndex = bookings.findIndex(item =>
            (selectedProvider.id != null && item.id != null && Number(item.id) === Number(selectedProvider.id)) ||
            (String(item.name || "").toLowerCase() === selectedProvider.name.toLowerCase() &&
             String(item.service || "").toLowerCase() === selectedProvider.service.toLowerCase())
        );
        if (existingIndex >= 0) bookings[existingIndex] = selectedProvider;
        else bookings.push(selectedProvider);
        await window.TEAMLY.session.put("provider-bookings", bookings);
        if (params.get("returnTo") === "tracking") {
            await window.TEAMLY.session.put("tracking-return", { alternativeProvider: selectedProvider });
        }
        return true;
    } catch (error) {
        console.error("Could not save provider selection:", error);
        message.textContent = error.message || "Could not save your selection. Please try again.";
        message.classList.add("is-error");
        return false;
    }
}

document.getElementById("select-provider").addEventListener("click", async () => {
    const message = document.getElementById("select-message");
    message.classList.remove("is-error");

    if (!selectedDate) {
        message.textContent =
            "Please select a date before continuing.";
        message.classList.add("is-error");

        return;
    }

    if (isFullyBooked(selectedDate)) {
        message.textContent = "This day is fully booked. Please choose another date.";
        message.classList.add("is-error");

        return;
    }

    if (!provider.pricingUnit) {
        message.textContent = "This provider has not set a pricing unit yet.";
        message.classList.add("is-error");
        return;
    }

    durationChanged();
    if (!bookingEnd() || !selectedTime || !selectedDurationHours || !selectedBookingQuantity) {
        message.textContent = "Please choose a start time and quantity before continuing.";
        message.classList.add("is-error");

        return;
    }

    let user = null;
    try { user = await window.TEAMLY.me(); } catch { /* Guests can select; only sending the request requires login. */ }
    if (!user) {
        try {
            const selectedProvider = buildSelectedProvider();
            const savedBookings = await window.TEAMLY.session.get("provider-bookings").catch(() => []);
            const bookings = Array.isArray(savedBookings) ? savedBookings : [];
            const existingIndex = bookings.findIndex(item => Number(item.id) === Number(selectedProvider.id));
            if (existingIndex >= 0) bookings[existingIndex] = selectedProvider;
            else bookings.push(selectedProvider);
            await window.TEAMLY.session.put("provider-bookings", bookings);
        } catch (error) {
            message.textContent = error.message || "Could not preserve your selection. Please try again.";
            message.classList.add("is-error");
            return;
        }
        const returnParams = new URLSearchParams({ profileSelected: provider.name, selectedService: provider.service });
        window.location.assign(`/Client/Marketplace/Index?${returnParams}`);
        return;
    }

    if (!(user.roles || []).includes("Client")) {
        message.textContent = "Please sign in with a client account to select a provider.";
        message.classList.add("is-error");
        return;
    }

    if (!await persistProviderSelection(buildSelectedProvider())) return;

    if (params.get("returnTo") === "tracking") {
        const back = new URLSearchParams({ alternativeSelected: "1", projectId: params.get("projectId") || "", requestId: params.get("requestId") || "" });
        window.location.href = `/Client/Tracking/Index?${back}`;
        return;
    }

    // Return to the provider list so the client sees the updated selection.
    const returnParams = new URLSearchParams({
        profileSelected: provider.name,
        selectedService: provider.service
    });
    window.location.href = `/Client/Marketplace/Index?${returnParams.toString()}`;
});


// ========================================
// Initialize
// ========================================

async function loadProviderProfile() {
    let providerId = Number(params.get("providerId"));
    if (!providerId) {
        document.getElementById("provider-name").textContent = "Choose a provider";
        document.getElementById("provider-description").textContent = "Return to provider search and open a registered provider profile.";
        document.getElementById("portfolio-grid").replaceChildren();
        document.getElementById("select-provider").disabled = true;
        renderCalendar(); return;
    }
    try {
        const data = await window.TEAMLY.request(`/api/providers/${providerId}`);
        Object.assign(provider, { id:data.id, pricingUnit:data.pricingUnit || "package", pricingQuantity:Number(data.pricingQuantity) || 1, name:data.name, service:data.service, rating:String(data.averageRating || "New"), location:data.location, price:`${data.startingPrice ?? "Price on request"} JOD`, description:data.description, bookedDays:[], bookedTimesByDay:{} });
        refreshPricingLabels();
        displayProvider();
        await loadOffers(providerId);
        const portfolio = data.portfolio || [];
        renderPortfolioImages(portfolio);
        renderProfileVideos(portfolio);
        await loadProviderAvailability();
        renderCalendar();
    } catch(error) { document.getElementById("provider-description").textContent=error.message; renderCalendar(); }
}

async function loadProviderAvailability() {
    if (!provider.id) return;
    const month=displayedMonth, year=displayedYear;
    const from = new Date(Date.UTC(year,month,1,-3));
    const to = new Date(Date.UTC(year,month+1,1,-3));
    const rows = await window.TEAMLY.request(`/api/providers/${provider.id}/availability?from=${encodeURIComponent(from.toISOString())}&to=${encodeURIComponent(to.toISOString())}`);
    if (displayedYear !== year || displayedMonth !== month) return;
    provider.bookedTimesByDay = {};
    for (const slot of rows.filter(slot => !slot.mine)) {
        const start = new Date(Date.parse(slot.scheduledFor)+3*3600000);
        const end = new Date(start.getTime() + slot.durationHours * 3600000);
        const hour = new Date(start);
        hour.setUTCMinutes(0, 0, 0);
        while (hour < end) {
            const key = [hour.getUTCFullYear(), String(hour.getUTCMonth() + 1).padStart(2, "0"), String(hour.getUTCDate()).padStart(2, "0")].join("-");
            (provider.bookedTimesByDay[key] ||= []).push(formatClock(hour.getUTCHours() * 60));
            hour.setTime(hour.getTime() + 3600000);
        }
    }
}
loadProviderProfile();