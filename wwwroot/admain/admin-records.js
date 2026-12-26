/* Lists and popups for the admin pages. The controllers render every record; this file only filters, opens and submits them. */
(() => {
    "use strict";
    const $ = (selector, root = document) => root.querySelector(selector);
    window.TEAMLY_ADMIN_NAME = $("[data-admin-name]")?.dataset.adminName || "Admin";

    /* ---------- search and filters ---------- */
    const list = $("[data-records]");
    const rows = list ? [...list.querySelectorAll("[data-search]")] : [];
    const search = $("[data-record-search]");
    const filters = [...document.querySelectorAll("[data-record-filter]")];
    const count = $("[data-record-count]");
    const empty = list?.querySelector("[data-empty]");

    function filterRows() {
        const query = search?.value.trim().toLowerCase() || "";
        let shown = 0;
        for (const row of rows) {
            const visible = row.dataset.search.includes(query) && filters.every(filter => {
                const value = row.dataset[filter.dataset.recordFilter] || "";
                return filter.type === "checkbox" ? !filter.checked || value === "true" : filter.value === "all" || value.split(" ").includes(filter.value);
            });
            if (row.hidden === visible) row.hidden = !visible;
            if (visible) shown++;
        }
        if (empty) empty.hidden = shown > 0;
        if (count) count.textContent = count.dataset.recordCount.replace("{shown}", shown).replace("{total}", rows.length)
            .replace("{followed}", rows.filter(row => row.dataset.followed === "true").length);
    }
    search?.addEventListener("input", filterRows);
    filters.forEach(filter => filter.addEventListener("change", filterRows));
    if (list) filterRows();

    function showError(message) {
        const box = $("[data-record-error]");
        if (!box) return;
        box.textContent = message;
        box.hidden = !message;
    }

    /* ---------- popups: the server returns the details or the edit form ---------- */
    const modal = $("[data-record-modal]");
    const body = $("[data-modal-body]");
    let opener = null, visit = 0;

    function fill(html) {
        body.innerHTML = html;
        $("[data-modal-title]").textContent = $("[data-title]", body)?.dataset.title || "";
        modal.hidden = false;
        body.parentElement.scrollTop = 0;
        ($("input:not([type=hidden])", body) || $("[data-modal-close]", modal)).focus();
    }
    async function open(url) {
        const current = ++visit;
        try {
            const response = await fetch(url, { credentials: "same-origin", cache: "no-store" });
            if (response.redirected) return location.reload(); // The session ended.
            if (!response.ok) throw new Error();
            const html = await response.text();
            if (current === visit) fill(html);
        } catch {
            if (current !== visit) return;
            const note = document.createElement("p");
            note.setAttribute("role", "alert");
            note.textContent = "This record could not be loaded. Please try again.";
            body.replaceChildren(note);
            modal.hidden = false;
        }
    }
    function close() {
        visit++;
        modal.hidden = true;
        body.replaceChildren();
        if (opener?.isConnected) opener.focus();
    }
    if (modal) {
        modal.addEventListener("click", event => { if (event.target === modal || event.target.closest("[data-modal-close]")) close(); });
        document.addEventListener("keydown", event => { if (event.key === "Escape" && !modal.hidden) close(); });
        document.addEventListener("click", event => {
            const button = event.target.closest("[data-modal-url]");
            if (!button) return;
            if (!modal.contains(button)) opener = button;
            open(button.dataset.modalUrl);
        });
        // After a save the page reloads with fresh records and shows the saved one again.
        const saved = new URLSearchParams(location.search).get("open");
        if (saved) {
            history.replaceState(null, "", location.pathname);
            opener = [...document.querySelectorAll("[data-modal-url]")].find(button => button.dataset.modalUrl.endsWith("/Details/" + saved));
            opener?.click();
        }
    }

    /* ---------- forms ---------- */
    // Mark a saved change on the page, so the search, page and scroll position stay as they are.
    const saved = {
        read(form) {
            const item = form.closest(".notification-item"), label = document.createElement("span");
            item.classList.remove("is-unread");
            $(".unread-dot", item)?.remove();
            label.className = "read-label";
            label.textContent = "Read";
            form.replaceWith(label);
            const all = $("#markAllRead");
            if (all) all.disabled = !$(".notification-item.is-unread");
        },
        follow(form) {
            const id = form.dataset.key, row = rows.find(item => item.dataset.project === id);
            const following = row.dataset.followed !== "true";
            row.dataset.followed = following;
            document.querySelectorAll(`[data-quiet="follow"][data-key="${id}"] button`).forEach(button => {
                button.classList.toggle("is-following", following);
                button.classList.toggle("primary", !following && modal.contains(button));
                button.setAttribute("aria-pressed", following);
                $("i", button).className = "fa " + (following ? "fa-star" : "fa-star-o");
                $("span", button).textContent = following ? "Following" : button.form.dataset.off || "Follow";
            });
            $("[data-followed-count]").textContent = rows.filter(item => item.dataset.followed === "true").length;
            filterRows();
        }
    };
    document.addEventListener("submit", async event => {
        const form = event.target, quiet = form.dataset.quiet;
        if (!quiet && !form.matches("[data-modal-form]")) return;
        event.preventDefault();
        const button = $("[type=submit]", form);
        if (button.disabled) return;
        button.disabled = true;
        showError("");
        try {
            const response = await fetch(form.action, { method: "POST", body: new FormData(form), credentials: "same-origin", redirect: "manual" });
            if (response.type === "opaqueredirect") {
                if (quiet) { button.disabled = false; saved[quiet](form); }
                else location.assign(form.dataset.done);
                return;
            }
            if (quiet || !response.ok) throw new Error();
            fill(await response.text()); // The same form with its messages.
        } catch {
            button.disabled = false;
            const message = "Changes could not be saved. Refresh the page and try again.";
            const alert = $("[role=alert]", form);
            if (alert) alert.textContent = message; else showError(message);
        }
    });
})();
