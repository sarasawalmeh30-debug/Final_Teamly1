(() => {
    "use strict";
    const list = document.getElementById("review-list");
    const summary = document.getElementById("reviews-summary");
    const empty = document.getElementById("review-empty");
    const errorBox = document.getElementById("review-error");
    let rows = [];
    const esc = value => String(value ?? "").replace(/[&<>"']/g, ch => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[ch]));
    const date = value => value ? new Date(value).toLocaleDateString("en-GB", { timeZone: "Asia/Amman", day: "numeric", month: "short", year: "numeric" }) : "Date not set";

    const projects = document.getElementById("review-project");
    const tabs = document.querySelectorAll("[data-reviewed]");
    let ratedOnly = false;
    projects.onchange = render;
    tabs.forEach(tab => tab.onclick = () => {
        ratedOnly = tab.dataset.reviewed === "rated";
        tabs.forEach(button => button.setAttribute("aria-pressed",String(button === tab)));
        render();
    });
    function render() {
        list.replaceChildren();
        list.setAttribute("aria-busy", "false");
        empty.hidden = rows.length > 0;
        const visible = rows.filter(item => (!ratedOnly || item.review) && (!projects.value || String(item.projectId) === projects.value));
        summary.textContent = !visible.length && rows.length ? "No reviews submitted for this selection yet." : "";
        list.closest("table").hidden = !visible.length;
        visible.forEach(item => {
            const id = Number(item.projectId);
            const row = list.insertRow();
            const complete = item.projectStatus === "Completed";
            const rating = item.review?.rating;
            row.innerHTML = `
                <td><div class="review-identity"><strong><bdi>${esc(item.projectName)}</bdi></strong><small>#${esc(item.projectId)}</small></div></td>
                <td><div class="review-identity"><bdi>${esc(item.providerName || "Provider")}</bdi>${item.service && item.service !== item.providerName ? `<small>${esc(item.service)}</small>` : ""}</div></td>
                <td><i class="fa fa-calendar-o" aria-hidden="true"></i> ${esc(date(item.eventDate))}</td>
                <td><span class="contract-state ${complete ? "signed" : "waiting"}"><i class="fa ${complete ? "fa-check" : "fa-clock-o"}" aria-hidden="true"></i> ${complete ? "Completed" : "In progress"}</span></td>
                <td>${rating ? `<span class="review-result"><i class="fa fa-star" aria-hidden="true"></i> ${esc(rating)} / 5</span>` : "Not rated"}</td>
                <td><button type="button" class="record-open" aria-haspopup="dialog" aria-controls="review-dialog">${complete && !item.review ? "Write review" : "View Details"}</button>
                <button type="button" class="review-more" aria-label="More actions for project #${id}" popovertarget="review-links-${row.rowIndex}"><i class="fa fa-ellipsis-h"></i></button>
                <div class="review-links" popover id="review-links-${row.rowIndex}">
                    <a href="/Client/Tracking/Index?projectId=${id}">Request tracking</a>
                    <a href="/Client/ContractTracking/Index?projectId=${id}">Contracts &amp; signatures</a>
                </div></td>`;
            const more = row.querySelector(".review-more");
            const links = row.querySelector(".review-links");
            links.addEventListener("toggle", () => {
                if (!links.matches(":popover-open")) return;
                const box = more.getBoundingClientRect();
                links.style.left = Math.max(4, box.right - links.offsetWidth) + "px";
                links.style.top = (box.bottom + links.offsetHeight < innerHeight ? box.bottom : box.top - links.offsetHeight) + "px";
            });
            row.querySelector("button").onclick = () => showReview(item);
        });
    }

    const dialog = document.getElementById("review-dialog");
    const dialogError = dialog.querySelector("[role=alert]");
    dialog.querySelector(".record-close").onclick = () => dialog.close();
    function showReview(item) {
        const complete = item.projectStatus === "Completed";
        dialogError.hidden = true;
        document.getElementById("review-title").textContent = item.providerName || "Provider";
        dialog.querySelector(".record-body").innerHTML = `
            <p class="review-context"><bdi>${esc(item.projectName)}</bdi> #${esc(item.projectId)} &middot; <bdi>${esc(item.service)}</bdi> &middot; ${esc(date(item.eventDate))}</p>
                ${item.review ? `<div class="review-saved"><div class="review-saved-stars" aria-label="${item.review.rating} out of 5 stars">${"★".repeat(item.review.rating)}${"☆".repeat(5 - item.review.rating)}</div><p dir="auto">${esc(item.review.comment)}</p></div>` : complete ? `
                    <form class="review-form" data-project-id="${item.projectId}" data-provider-id="${item.providerProfileId}">
                        <h4>How was your experience?</h4>
                        <div class="review-fields">
                            <fieldset class="review-score">
                                <legend>Rating</legend>
                                <div class="review-stars">
                                    ${["Poor", "Fair", "Good", "Very good", "Excellent"].map((description, index) => `
                                        <label title="${description}">
                                            <input required type="radio" name="rating" value="${index + 1}" aria-label="${index + 1} out of 5 — ${description}">
                                            <span aria-hidden="true">★</span>
                                        </label>`).join("")}
                                </div>
                            </fieldset>
                            <label class="review-comment">Your review<textarea dir="auto" name="comment" maxlength="1200" required placeholder="Tell us about your experience…"></textarea></label>
                        </div>
                        <div class="review-form-actions"><button class="review-submit" type="submit">Submit review</button></div>
                    </form>` : `<div class="review-card-complete">When the service is finished, mark this project complete to leave your review.</div><button class="review-action" type="button" data-complete-project="${item.projectId}"><i class="fa fa-check" aria-hidden="true"></i> Mark project complete</button>`}
            `;
        dialog.showModal();
    }

    function showError(message) {
        const target = dialog.open ? dialogError : errorBox;
        target.textContent = message;
        target.hidden = false;
    }

    async function loadSidebar() {
        try {
            const response = await fetch("../sidebar_client/sidbar.html", { credentials: "same-origin", cache: "no-store" });
            if (!response.ok) throw new Error("Could not load the client navigation.");
            document.getElementById("sidebar-container").innerHTML = await response.text();
            const script = document.createElement("script");
            script.src = "../sidebar_client/sidbar.js";
            document.body.append(script);
        } catch (error) { console.error(error); }
    }

    async function load() {
        errorBox.hidden = true;
        list.setAttribute("aria-busy", "true");
        try {
            rows = await window.TEAMLY.request("/api/reviews/me");
            const previous = projects.value;
            const names = new Map(rows.map(item => [String(item.projectId),item.projectName]));
            projects.replaceChildren(new Option("All Projects",""));
            names.forEach((name,id) => projects.add(new Option(name + " · #" + id,id)));
            if (names.has(previous)) projects.value = previous;
            render();
        }
        catch (error) { list.setAttribute("aria-busy", "false"); summary.textContent = "We could not load your projects."; showError(error.message || "Reviews could not be loaded."); }
    }

    dialog.addEventListener("click", async event => {
        const button = event.target.closest("[data-complete-project]");
        if (!button) return;
        button.disabled = true;
        try { await window.TEAMLY.request(`/api/projects/${button.dataset.completeProject}/complete`, { method: "POST", body: {} }); dialog.close(); await load(); }
        catch (error) { button.disabled = false; showError(error.message || "The project could not be marked complete."); }
    });

    dialog.addEventListener("submit", async event => {
        const form = event.target.closest(".review-form");
        if (!form) return;
        event.preventDefault();
        const button = form.querySelector("button[type=submit]");
        const formData = new FormData(form);
        button.disabled = true;
        errorBox.hidden = true;
        try {
            await window.TEAMLY.request("/api/reviews", { method: "POST", body: {
                projectId: Number(form.dataset.projectId), providerProfileId: Number(form.dataset.providerId),
                rating: Number(formData.get("rating")), comment: String(formData.get("comment") || "").trim()
            } });
            dialog.close(); await load();
        } catch (error) { button.disabled = false; showError(error.message || "Your review could not be submitted."); }
    });

    loadSidebar();
    window.TEAMLY.me().then(user => {
        if (!user.roles?.includes("Client")) { location.replace("/Client/Account/Login"); return; }
        load();
    }).catch(() => location.replace("/Client/Account/Login"));
})();
