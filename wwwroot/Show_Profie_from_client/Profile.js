// ========================================
// Provider Profile Data
// ========================================

// The server renders the profile and saves the choice. This runs the gallery, the calendar and the price.
const provider = {
    ...JSON.parse(document.getElementById("provider-data").textContent),
    bookedTimesByDay: {}
};

// Each service has its own unit. Older terms use the unit on the profile.
const priceUnit = () => currentTerms()?.Unit ?? provider.pricingUnit;
const priceQuantity = () => currentTerms()?.Unit ? 1 : provider.pricingQuantity;
const pricingUnitLabels = {
    hour: ["hour", "hours"], photo: ["photo", "photos"], video: ["finished video", "finished videos"],
    favor: ["favor", "favors"], item: ["item", "items"], package: ["package", "packages"]
};
function rateUnitText(quantity = priceQuantity()) {
    const labels = pricingUnitLabels[priceUnit()] || ["service unit", "service units"];
    return `${quantity} ${quantity === 1 ? labels[0] : labels[1]}`;
}
// Some prices need no quantity: a fixed package, or items the client counts one by one in the choices.
const perItem = () => !!currentTerms()?.PerItem;
const asksQuantity = () => !perItem() && priceUnit() !== "package";
const byHour = () => !perItem() && priceUnit() === "hour";
function estimatePrice(quantity) {
    if (perItem()) return (Math.round(currentTerms().Price * 100) + Math.round(optionsTotal() * 100)) / 100;
    if(offerField.dataset.price) {
        const unit = Number(offerField.dataset.price);
        return Math.round(unit * 100) * packageCount(quantity) / 100 + optionsTotal();
    }
    const price = Number(provider.price ?? NaN);
    if (!Number.isFinite(price) || quantity < 1) return null;
    return priceUnit() === "hour"
        ? (quantity / priceQuantity()) * price
        : Math.ceil(quantity / priceQuantity()) * price;
}


// ========================================
// Portfolio Image Viewer
// ========================================

const portfolioButtons = Array.from(document.querySelectorAll(".portfolio-item"));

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

document.querySelectorAll("#video-buttons [data-video]").forEach(button =>
    button.addEventListener("click", () => openProfileVideo(button.dataset.video, button)));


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
const durationSelect = document.getElementById("duration-hours");
const endDate = document.getElementById("booking-end-date");
const endTime = document.getElementById("booking-end-time");
for (let h = 0; h < 24; h++) {
    endTime.add(new Option(formatClock(h * 60), String(h).padStart(2, "0") + ":00"));
}
function bookingEnd() {
    return endDate.value && endTime.value ? endDate.value + "T" + endTime.value : "";
}
function endLabel() {
    // Built from the value because the option text is translated in Arabic.
    const [hour, minute] = endTime.value.split(":").map(Number);
    return `${endDate.value} ${hour % 12 || 12}:${String(minute).padStart(2, "0")} ${hour < 12 ? "AM" : "PM"}`;
}
const offerField = document.getElementById("offer-select");
const periodCount = document.getElementById("period-count");
const periodUnit = document.getElementById("period-unit");
const currentTerms = () => provider.offers[offerField.selectedIndex]?.terms;
// Rented items and halls stay booked until an end time, so the client has to choose one.
const needsEnd = () => currentTerms()?.Override === 2 || ["Decoration", "Venues & Halls"].includes(currentTerms()?.Service);
function setEnd(hours) {
    [endDate.value, endTime.value] = new Date(ammanStart().getTime() + (hours + 3) * 3600000).toISOString().slice(0, 16).split("T");
}
function applyPeriod() {
    const count = Number(periodCount.value);
    if (!selectedDate || !selectedTime || !Number.isInteger(count) || count < 1 || count > 365) return;
    setEnd(count * Number(periodUnit.value));
    refreshEnd();
}
periodCount.addEventListener("input", applyPeriod);
periodUnit.addEventListener("change", applyPeriod);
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
    if (perItem()) return 1;
    return quantity ? Math.ceil(quantity / priceQuantity()) : 1;
}
function refreshEnd(){
    durationChanged();
    if(!selectedTime || !selectedDate) return;
    if(!selectedDurationHours) {
        selectedTimeMessage.textContent=needsEnd() && !bookingEnd() ? "Choose how long you need it to see the total." : "Choose a valid end time.";
        return;
    }
    if(byHour()) selectedBookingQuantity=selectedDurationHours;
    const price=estimatePrice(selectedBookingQuantity);
    detailAvailability.textContent=selectedTime+" – "+endLabel();
    selectedTimeMessage.textContent=detailAvailability.textContent;
    if(!selectedBookingQuantity || !Number.isFinite(price)) return;
    if (perItem() && price <= 0) {
        const hint = document.createElement("div");
        hint.textContent = "Choose what you need below to see the total.";
        selectedTimeMessage.append(hint);
        return;
    }
    const format = n => n.toLocaleString("en-US", {maximumFractionDigits:2});
    const extra = optionsTotal();
    const total = document.createElement("strong");
    total.className = "booking-total";
    const unit = perItem() ? currentTerms().Price : Number(offerField.dataset.price) || Number(provider.price ?? NaN);
    const count = packageCount();
    const units = priceQuantity() === 1 ? rateUnitText(count) : count + " × " + rateUnitText();
    if (!perItem()) total.textContent = units + " × " + format(unit) + " JOD";
    else if (unit > 0) total.append(Object.assign(document.createElement("small"), { textContent: "Base price" }), " " + format(unit) + " JOD");
    const amount = document.createElement("span");
    amount.textContent = "Total "+format(price)+" JOD";
    total.append(amount);
    selectedTimeMessage.append(total);
    if (extra > 0 && unit > 0) {
        const options = document.createElement("div");
        const label = document.createElement("span");
        const sum = document.createElement("bdi");
        label.textContent = "Includes chosen options";
        sum.textContent = " +" + format(extra) + " JOD";
        options.append(label, sum);
        selectedTimeMessage.append(options);
    }
    if (offerField.dataset.deposit) {
        const cents = Math.round(price * 100);
        const rate = Math.round(Number(offerField.dataset.deposit) * 100);
        const deposit = offerField.dataset.fixed === "true" ? Math.min(rate, cents) : Math.round(cents * rate / 10000);
        const fee = Math.round(cents * 15 / 100);
        const breakdown = document.createElement("div");
        breakdown.textContent = "Due on acceptance: " + ((deposit + fee)/100).toFixed(2)
            + " JOD (deposit " + (deposit/100).toFixed(2) + " + TEAMLY fee 15% " + (fee/100).toFixed(2)
            + "). Remaining service balance: " + ((cents - deposit)/100).toFixed(2) + " JOD.";
        selectedTimeMessage.append(breakdown);
    }
}
endDate.onchange = endTime.onchange = () => { periodCount.value = ""; refreshEnd(); };

// ========================================
// Service choices
// ========================================

const choiceSection = document.getElementById("booking-choices");
const choiceFields = document.getElementById("choice-fields");
const choiceTotal = document.getElementById("choice-total");
const maxStylePhotos = 4;
let stylePhotos = [];
let choiceAnswers = {};

function optionsTotal() {
    const cents = Object.entries(choiceAnswers).reduce((sum, [index, value]) => {
        const option = currentTerms().Options[index];
        const price = option.Kind === "number" ? option.Price * Number(value)
            : option.Kind === "choice" ? option.Choices.find(x => x.Label === value).Price : option.Price;
        return sum + Math.round(price * 100);
    }, 0);
    return cents / 100;
}
function answer(index, value) {
    if (value) choiceAnswers[index] = String(value); else delete choiceAnswers[index];
    const total = optionsTotal();
    choiceTotal.hidden = total === 0;
    choiceTotal.querySelector("strong").textContent = "+" + total.toLocaleString("en-US", { maximumFractionDigits: 2 }) + " JOD";
    refreshEnd();
}
function renderChoices(options = []) {
    choiceAnswers = {};
    stylePhotos.forEach(photo => URL.revokeObjectURL(photo.url));
    stylePhotos = [];
    choiceTotal.hidden = true;
    choiceSection.hidden = !options.length;
    choiceFields.replaceChildren();
    const el = (tag, className, text) => {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text) node.textContent = text;
        return node;
    };
    const priceTag = (price, unit = "") => {
        const tag = el("small", "choice-price");
        const amount = el("bdi", "", "+" + price + " JOD");
        tag.append(amount);
        if (unit) tag.append(" ", el("span", "", unit));
        return tag;
    };
    const group = (kind, className) => {
        const rows = options.map((option, index) => [option, index]).filter(([option]) => option.Kind === kind);
        if (!rows.length) return [null, rows];
        const host = el("div", className);
        choiceFields.append(host);
        return [host, rows];
    };

    const [numbers, numberRows] = group("number", "choice-numbers");
    for (const [option, index] of numberRows) {
        const label = el("label", "choice-number");
        const field = el("input");
        field.type = "number"; field.min = 1; field.max = option.Label === "Guests" && currentTerms().Capacity || 100000; field.step = 1; field.inputMode = "numeric"; field.placeholder = "0";
        field.dataset.option = index;
        label.append(el("span", "", option.Label), field);
        if (option.Label === "Guests" && currentTerms().Capacity) {
            const fits = el("small", "choice-price");
            fits.append(el("span", "", "Fits up to"), " ", el("bdi", "", String(currentTerms().Capacity)));
            label.append(fits);
        }
        const sum = el("bdi", "choice-sum");
        if (option.Price > 0) {
            const tag = priceTag(option.Price, "for each piece");
            tag.append(sum);
            label.append(tag);
        }
        field.oninput = () => {
            const valid = field.validity.valid && field.value;
            sum.textContent = valid ? " = " + (Math.round(option.Price * 100) * Number(field.value) / 100).toLocaleString("en-US", { maximumFractionDigits: 2 }) + " JOD" : "";
            answer(index, valid ? field.value : "");
        };
        numbers.append(label);
    }
    const [picks, pickRows] = group("choice", "choice-picks");
    for (const [option, index] of pickRows) {
        const set = el("fieldset", "choice-pick");
        set.append(el("legend", "", option.Label));
        for (const choice of option.Choices) {
            const label = el("label", "choice-card");
            const field = el("input");
            field.type = "radio"; field.name = "choice-" + index;
            // Clicking the chosen card again clears it, because every question is optional.
            field.onclick = () => {
                const again = choiceAnswers[index] === choice.Label;
                field.checked = !again;
                answer(index, again ? "" : choice.Label);
            };
            label.append(field, el("span", "", choice.Label));
            if (choice.Price > 0) label.append(priceTag(choice.Price));
            set.append(label);
        }
        picks.append(set);
    }
    const [extras, extraRows] = group("extra", "choice-pick choice-extra-list");
    if (extras) extras.append(el("strong", "choice-legend", "Extra services"));
    for (const [option, index] of extraRows) {
        const label = el("label", "choice-card");
        const field = el("input");
        field.type = "checkbox";
        field.onchange = () => answer(index, field.checked ? "true" : "");
        label.append(field, el("span", "", option.Label));
        if (option.Price > 0) label.append(priceTag(option.Price));
        extras.append(label);
    }
    const [texts, textRows] = group("text", "choice-texts");
    for (const [option, index] of textRows) {
        const label = el("label");
        const field = el("textarea");
        field.rows = 2; field.maxLength = 1000; field.dir = "auto";
        field.placeholder = "Write what you have in mind";
        field.onchange = () => answer(index, field.value.trim());
        label.append(el("span", "", option.Label), field);
        texts.append(label);
    }
    const [photos, photoRows] = group("photos", "choice-upload");
    if (photoRows.length) {
        photos.append(el("strong", "choice-legend", photoRows[0][0].Label));
        const drop = el("label", "choice-drop");
        const input = el("input");
        input.type = "file"; input.accept = "image/jpeg,image/png,image/webp"; input.multiple = true;
        const icon = el("i", "fa fa-cloud-upload");
        icon.setAttribute("aria-hidden", "true");
        drop.append(input, icon, el("span", "", "Add up to 4 photos"), el("small", "", "JPG, PNG or WebP · Up to 10 MB each"));
        const list = el("div", "choice-photos");
        const note = el("p", "choice-error");
        note.setAttribute("role", "alert");
        const show = () => {
            list.replaceChildren(...stylePhotos.map(photo => {
                const item = el("div");
                const image = el("img");
                image.src = photo.url; image.alt = photo.file.name;
                const remove = el("button", "", "×");
                remove.type = "button";
                remove.setAttribute("aria-label", "Remove photo");
                remove.onclick = () => {
                    URL.revokeObjectURL(photo.url);
                    stylePhotos = stylePhotos.filter(other => other !== photo);
                    note.textContent = "";
                    show();
                };
                item.append(image, remove);
                return item;
            }));
            drop.hidden = stylePhotos.length >= maxStylePhotos;
        };
        const add = files => {
            note.textContent = "";
            for (const file of files) {
                if (!["image/jpeg", "image/png", "image/webp"].includes(file.type) || file.size > 10000000) {
                    note.textContent = "Use JPG, PNG or WebP photos of up to 10 MB each.";
                    continue;
                }
                if (stylePhotos.length >= maxStylePhotos) { note.textContent = "Add up to 4 photos."; break; }
                stylePhotos.push({ file, url: URL.createObjectURL(file) });
            }
            show();
        };
        input.onchange = () => { add([...input.files]); input.value = ""; };
        drop.addEventListener("dragover", event => { event.preventDefault(); drop.classList.add("is-over"); });
        drop.addEventListener("dragleave", () => drop.classList.remove("is-over"));
        drop.addEventListener("drop", event => { event.preventDefault(); drop.classList.remove("is-over"); add([...event.dataTransfer.files]); });
        photos.append(list, drop, note);
    }
}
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
    if (t.PerItem) {
        row(prices, "Pricing", "Priced by item");
        if (t.Price > 0) row(prices, "Base price", t.Price + " JOD");
    } else row(prices, priceQuantity() === 1 ? "Price per " + unitLabels[0] : "Price per " + rateUnitText(), t.Price + " JOD");
    row(prices, "Hall capacity", t.Capacity);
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
        const feeList = document.createElement("div");
        feeList.className = "terms-fee-list";
        host.append(heading, feeList);
        for (const rule of t.Rules) {
            const fees = document.createElement("dl");
            fees.className = "terms-policies terms-fees";
            row(fees, "Item", rule.Item);
            row(fees, "Condition", rule.Damage);
            row(fees, "Details", rule.Description);
            row(fees, "Fee per unit", rule.Fee + " JOD");
            row(fees, "Maximum units", rule.Quantity);
            feeList.append(fees);
        }
    }
}
function showOffers() {
    const { offers } = provider;
    if (!offers.length) {
        document.getElementById("offer-summary").textContent = "The provider must submit approved terms before you can pay.";
        return;
    }
    document.getElementById("offer-label").hidden = false;
    for (const o of offers) offerField.add(new Option(o.terms.Service, o.id));
    offerField.onchange = () => {
        const t = offers[offerField.selectedIndex].terms;
        offerField.dataset.price=t.Price;
        offerField.dataset.deposit=t.Deposit;
        offerField.dataset.fixed=String(t.Fixed);
        document.getElementById("price-from").hidden = t.PerItem;
        document.getElementById("see-prices").hidden = !t.PerItem;
        document.getElementById("detail-price-label").textContent = t.PerItem ? "Price" : "Starting Price";
        const rate = t.PerItem ? "Priced by item" : t.Price+" JOD / "+rateUnitText();
        document.getElementById("provider-price").textContent=rate;
        const priceService = document.getElementById("provider-price-service");
        priceService.textContent=t.Service;
        priceService.hidden=false;
        document.getElementById("detail-price").textContent=rate;
        refreshPricingLabels();
        document.getElementById("period").hidden = byHour();
        askQuantity();
        renderChoices(t.Options);
        refreshEnd();
        renderOfferTerms(t);
    };
    offerField.onchange();
}
const durationControlLabel = document.querySelector("label[for='duration-hours']");
let unitLabels;
function refreshPricingLabels() {
    unitLabels = pricingUnitLabels[priceUnit()] || ["service unit", "service units"];
    durationControlLabel.textContent = priceUnit() === "hour"
        ? "How many consecutive hours?"
        : `How many ${unitLabels[1]} do you need?`;
}
function askQuantity() {
    durationSelect.hidden = durationControlLabel.hidden = !asksQuantity();
    if (selectedDate && selectedTime) timeOptions.querySelector(".time-slot.selected")?.click();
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
    // The earlier warning no longer applies once a date is chosen.
    document.getElementById("select-message").textContent = "";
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
    // Only the hours offered below. A booking that runs overnight also covers hours nobody can pick.
    return (provider.bookedTimesByDay[key] || []).filter(time => availabilityTimeSlots.includes(time));
}

function isFullyBooked(date, bookedTimes = getBookedTimes(date)) {
    return availabilityTimeSlots.every(time => bookedTimes.includes(time));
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
            ? "The crossed-out times are already booked."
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
                endDate.value = endTime.value = periodCount.value = "";
                document.getElementById("booking-duration").textContent = "";
                selectedDurationHours = null;
                selectedBookingQuantity = null;
                timeOptions.querySelectorAll(".time-slot.selected").forEach(slot => slot.classList.remove("selected"));
                button.classList.add("selected");
                populateDurationOptions(time, bookedTimes);
                if (!asksQuantity()) {
                    selectedBookingQuantity = priceQuantity();
                    if (!needsEnd()) setEnd(1);
                    refreshEnd();
                    if (selectedDurationHours) return;
                    detailAvailability.textContent = `Starts at ${time}`;
                    detailAvailability.classList.remove("is-booked");
                    return;
                }
                selectedTimeMessage.textContent = priceUnit() === "hour"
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
    durationSelect.replaceChildren(new Option(priceUnit() === "hour" ? "Choose hours" : "Choose quantity", ""));
    durationSelect.disabled = false;
    if (priceUnit() !== "hour") {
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
    selectedDurationHours = priceUnit() === "hour" ? selectedBookingQuantity : 1;
    if (!selectedDate || !selectedTime || !selectedBookingQuantity) {
        selectedTimeMessage.textContent = "Choose a quantity to see your estimated total.";
        return;
    }
    if (priceUnit() === "hour" || !bookingEnd() && !needsEnd()) setEnd(selectedDurationHours);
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
        const isBooked = availabilityTimeSlots.every(time => bookedTimes.includes(time));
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
                ? "Some times are booked. Select to see the rest."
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

const selectForm = document.getElementById("select-form");
const selectButton = document.getElementById("select-provider");

selectForm.addEventListener("submit", async event => {
    event.preventDefault();
    const message = document.getElementById("select-message");
    const show = text => { message.textContent = text; message.classList.toggle("is-error", Boolean(text)); };
    show("");
    if (!selectedDate) return show("Please select a date before continuing.");
    if (isFullyBooked(selectedDate)) return show("This day is fully booked. Please choose another date.");
    durationChanged();
    if (!bookingEnd() || !selectedTime || !selectedDurationHours || !selectedBookingQuantity)
        return show(selectedTime && selectedBookingQuantity && needsEnd() ? "Choose how long you need it before continuing."
            : asksQuantity() ? "Please choose a start time and quantity before continuing." : "Please choose a start time before continuing.");
    if (perItem() && !(estimatePrice() > 0)) return show("Choose at least one item with a price.");
    if (choiceFields.querySelector("input:invalid")) {
        choiceFields.querySelector("input:invalid").reportValidity();
        return;
    }

    const form = new FormData(selectForm);
    form.set("StartsAt", ammanStart().toISOString());
    form.set("DurationHours", selectedDurationHours);
    form.set("Quantity", selectedBookingQuantity);
    form.set("OfferId", offerField.value);
    form.set("DeliveryLocation", document.getElementById("delivery-location").value);
    form.set("DeliveryNotes", document.getElementById("delivery-notes").value);
    form.set("Choices", JSON.stringify(choiceAnswers));
    for (const photo of stylePhotos) form.append("Photos", photo.file);
    selectButton.disabled = true;
    try {
        const saved = await window.TEAMLY.request(selectForm.getAttribute("action"), { method: "POST", body: form });
        window.location.assign(saved.next);
    } catch (error) {
        show(error.message || "Could not save your selection. Please try again.");
        selectButton.disabled = false;
    }
});


// ========================================
// Initialize
// ========================================

async function loadProviderAvailability() {
    if (!provider.id) return;
    const month=displayedMonth, year=displayedYear;
    const range = new URLSearchParams({ id: provider.id,
        from: new Date(Date.UTC(year,month,1,-3)).toISOString(), to: new Date(Date.UTC(year,month+1,1,-3)).toISOString() });
    const rows = await window.TEAMLY.request("/Client/ProviderProfile/Availability?" + range);
    if (displayedYear !== year || displayedMonth !== month) return;
    provider.bookedTimesByDay = {};
    for (const slot of rows) {
        const start = new Date(Date.parse(slot.startsAt)+3*3600000);
        const end = new Date(start.getTime() + slot.hours * 3600000);
        const hour = new Date(start);
        hour.setUTCMinutes(0, 0, 0);
        while (hour < end) {
            const key = [hour.getUTCFullYear(), String(hour.getUTCMonth() + 1).padStart(2, "0"), String(hour.getUTCDate()).padStart(2, "0")].join("-");
            (provider.bookedTimesByDay[key] ||= []).push(formatClock(hour.getUTCHours() * 60));
            hour.setTime(hour.getTime() + 3600000);
        }
    }
}

renderCalendar();
askQuantity();
if (provider.id) {
    showOffers();
    loadProviderAvailability().then(renderCalendar).catch(error => console.error("Availability could not be loaded:", error));
}
