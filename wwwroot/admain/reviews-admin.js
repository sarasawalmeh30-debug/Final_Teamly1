(() => {
    "use strict";
    const list = document.getElementById("admin-review-list");
    const count = document.getElementById("review-count");
    const errorBox = document.getElementById("admin-review-error");
    const search = document.getElementById("review-search");
    const ratingFilter = document.getElementById("review-rating");
    let reviews = [];
    const esc = value => String(value ?? "").replace(/[&<>"']/g, ch => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[ch]));
    const date = value => value ? new Date(value).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true }) : "Date not available";

    function renderStats() {
        const average = reviews.length ? reviews.reduce((sum, item) => sum + Number(item.rating || 0), 0) / reviews.length : 0;
        const fiveStars = reviews.filter(item => Number(item.rating) === 5).length;
        document.getElementById("review-stats").innerHTML = [
            ["Total reviews", reviews.length], ["Average rating", reviews.length ? `${average.toFixed(1)} / 5` : "—"], ["5-star reviews", fiveStars]
        ].map(([label, value]) => `<article><span>${esc(label)}</span><strong>${esc(value)}</strong></article>`).join("");
    }

    function render() {
        const query = search.value.trim().toLowerCase();
        const selectedRating = ratingFilter.value;
        const shown = reviews.filter(item => {
            const haystack = `${item.client || ""} ${item.clientEmail || ""} ${item.provider || ""} ${item.projectName || ""} ${item.service || ""} ${item.comment || ""}`.toLowerCase();
            return (!query || haystack.includes(query)) && (selectedRating === "all" || Number(item.rating) === Number(selectedRating));
        });
        count.textContent = `Matched ${shown.length} of ${reviews.length} reviews`;
        list.replaceChildren();
        if (!shown.length) {
            const state = document.createElement("p"); state.className = "admin-review-state";
            state.textContent = reviews.length ? "No reviews match these filters." : "No client reviews have been submitted yet.";
            list.append(state); return;
        }
        shown.forEach(item => {
            const row = document.createElement("article"); row.className = "admin-review-row";
            const stars = "★".repeat(Math.max(0, Math.min(5, Number(item.rating)))) + "☆".repeat(5 - Math.max(0, Math.min(5, Number(item.rating))));
            row.innerHTML = `<div class="admin-review-main"><div class="admin-review-top"><h3>${esc(item.client || "Client")}</h3><span class="admin-review-provider">to ${esc(item.provider || "Provider")}</span></div><div class="admin-review-meta"><span><i class="fa fa-folder-o" aria-hidden="true"></i>${esc(item.projectName || `Project ${item.projectId}`)}</span><span><i class="fa fa-briefcase" aria-hidden="true"></i>${esc(item.service || "Service")}</span><span><i class="fa fa-calendar-o" aria-hidden="true"></i>${esc(date(item.createdAt))}</span></div><p class="admin-review-comment">${esc(item.comment)}</p></div><div class="admin-review-rating" aria-label="${Number(item.rating)} out of 5 stars">${stars}<strong>${Number(item.rating)}.0</strong></div>`;
            list.append(row);
        });
    }

    async function load() {
        try { reviews = await window.TEAMLY.request("/api/admin/reviews"); renderStats(); render(); }
        catch (error) { count.textContent = "Reviews could not be loaded."; list.innerHTML = "<p class=\"admin-review-state\">Review data is unavailable.</p>"; errorBox.textContent = error.message || "Could not load client reviews."; errorBox.hidden = false; }
    }

    search.addEventListener("input", render);
    ratingFilter.addEventListener("change", render);
    window.TEAMLY.me().then(user => {
        if (!user.roles?.includes("Admin")) throw new Error("Admin access required. Sign in with an administrator account to view reviews.");
        document.body.style.visibility = "";
        return load();
    }).catch(error => {
        document.body.style.visibility = "";
        count.textContent = "Review access unavailable.";
        list.innerHTML = "<p class=\"admin-review-state\">Sign in with an administrator account to view database reviews.</p>";
        errorBox.textContent = error.message || "Your admin session could not be verified.";
        errorBox.hidden = false;
    });
})();
