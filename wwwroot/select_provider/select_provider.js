// The server searches, prices the team and sends the requests.
// This refreshes the list while typing and runs the two dialogs.
(() => {
    "use strict";
    const filters = document.getElementById("provider-filters");
    const results = document.getElementById("provider-results");

    // ---- Back to the page the visitor came from, at the same scroll position
    const backLink = document.getElementById("page-back");
    const originKey = "teamly.marketplace.origin";
    const readOrigin = () => { try { return JSON.parse(sessionStorage.getItem(originKey)); } catch { return null; } };
    if (performance.getEntriesByType("navigation")[0]?.type === "navigate") {
        const from = document.referrer ? new URL(document.referrer) : null;
        const inside = from?.origin === location.origin;
        // Looking at a provider or signing in is part of this page, so the earlier origin stays.
        const step = inside && /^\/Client\/(Marketplace|ProviderProfile|Account)\b/i.test(from.pathname);
        try {
            if (!inside) sessionStorage.removeItem(originKey);
            else if (!step) {
                const entry = window.navigation?.entries()[window.navigation.currentEntry.index - 1];
                sessionStorage.setItem(originKey, JSON.stringify({ url: from.href, key: entry?.key }));
            }
        } catch { /* Without storage the link opens the home page. */ }
    }
    const origin = readOrigin();
    if (origin?.url) backLink.href = origin.url;
    backLink.addEventListener("click", event => {
        if (!origin?.url || event.button || event.ctrlKey || event.metaKey || event.shiftKey) return;
        event.preventDefault();
        const open = () => window.location.assign(origin.url);
        if (origin.key && window.navigation?.entries().some(entry => entry.key === origin.key)) window.navigation.traverseTo(origin.key).committed.catch(open);
        else if (document.referrer === origin.url) history.back();
        else open();
    });

    // ---- Search and filters
    let latest = 0, typing;
    async function search() {
        const turn = ++latest;
        const url = new URL(filters.action);
        for (const [key, value] of new FormData(filters)) if (value.trim()) url.searchParams.set(key, value);
        const response = await fetch(url, { credentials: "same-origin", cache: "no-store" });
        if (!response.ok) { filters.submit(); return; }
        const page = new DOMParser().parseFromString(await response.text(), "text/html");
        if (turn !== latest) return;
        results.innerHTML = page.getElementById("provider-results").innerHTML;
        document.getElementById("results-count").textContent = page.getElementById("results-count").textContent;
        // Remove buttons keep the filters that are on now.
        page.querySelectorAll("#team-services form").forEach((form, index) => {
            const current = document.querySelectorAll("#team-services form")[index];
            if (current) current.setAttribute("action", form.getAttribute("action"));
        });
        history.replaceState(null, "", url);
    }
    const update = () => search().catch(() => filters.submit());
    filters.addEventListener("submit", event => { event.preventDefault(); clearTimeout(typing); update(); });
    filters.addEventListener("change", event => { if (event.target.type !== "search") update(); });
    document.getElementById("provider-search").addEventListener("input", () => { clearTimeout(typing); typing = setTimeout(update, 250); });

    // ---- Project name and destination
    const nameField = document.getElementById("project-name");
    const destination = document.getElementById("request-destination");
    const editName = document.getElementById("edit-project-name");
    const feedback = document.getElementById("name-feedback");
    const sendForm = document.getElementById("send-form");
    const text = (id, value) => { document.getElementById(id).textContent = value; };
    let feedbackTimer;

    function say(message, isError = false) {
        clearTimeout(feedbackTimer);
        feedback.textContent = message;
        feedback.classList.toggle("name-error", isError);
        if (message && !isError) feedbackTimer = setTimeout(() => say(""), 2500);
    }
    async function saveDraft(message) {
        try {
            await window.TEAMLY.request("/Client/Marketplace/Draft", { method: "POST", body: new FormData(sendForm), headers: { Accept: "application/json" } });
            say(message);
        } catch { say("Could not save the draft. Edit the name to try again.", true); }
    }
    editName.addEventListener("click", () => { nameField.focus(); nameField.select(); });
    nameField.addEventListener("keydown", event => {
        if (event.key === "Enter" && !event.isComposing) { event.preventDefault(); nameField.blur(); }
    });
    nameField.addEventListener("input", () => {
        say("");
        if (!destination.value) destination.options[0].dataset.name = nameField.value;
        text("details-project-name", nameField.value || "My project");
    });
    nameField.addEventListener("change", () => {
        if (nameField.value.trim()) saveDraft("Name saved to draft");
        else say("Enter a project name.", true);
    });
    destination.addEventListener("change", () => {
        const { name, location, budget } = destination.selectedOptions[0].dataset;
        nameField.value = name;
        nameField.readOnly = editName.hidden = Boolean(destination.value);
        text("details-project-name", name);
        for (const id of ["project-location", "details-location"]) text(id, location);
        for (const id of ["project-budget", "details-budget"]) text(id, budget);
        saveDraft("");
    });

    // ---- Dialogs
    const accountModal = document.getElementById("account-modal");
    const messageModal = document.getElementById("message-modal");
    const okButton = document.getElementById("message-ok-btn");
    function open(modal, focus) {
        modal.hidden = false;
        document.body.style.overflow = "hidden";
        focus.focus();
    }
    function close(modal) {
        modal.hidden = true;
        document.body.style.overflow = "";
    }
    if (document.body.classList.contains("provider-guest"))
        document.getElementById("send-request-btn").addEventListener("click", () => open(accountModal, document.getElementById("close-account-modal")));
    if (!messageModal.hidden) open(messageModal, okButton);
    for (const [id, modal] of [["close-account-modal", accountModal], ["close-message-modal", messageModal]])
        document.getElementById(id).addEventListener("click", () => close(modal));
    okButton.addEventListener("click", () => {
        if (okButton.dataset.next) window.location.assign(okButton.dataset.next);
        else close(messageModal);
    });
    for (const modal of [accountModal, messageModal])
        modal.addEventListener("click", event => { if (event.target === modal) close(modal); });
    document.addEventListener("keydown", event => {
        if (event.key === "Escape") { close(accountModal); close(messageModal); }
    });
    const back = encodeURIComponent("/Client/Marketplace/Index");
    document.getElementById("continue-btn").addEventListener("click", () => window.location.assign(`/Client/Account/ChooseAccount?returnTo=${back}`));
    document.getElementById("login-btn").addEventListener("click", () => window.location.assign(`/Client/Account/Login?returnTo=${back}`));
})();
