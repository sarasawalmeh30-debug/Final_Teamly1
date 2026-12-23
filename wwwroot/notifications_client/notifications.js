(() => {
    const list = document.getElementById("notification-list");
    const summary = document.getElementById("notification-summary");
    const empty = document.getElementById("notification-empty");
    const error = document.getElementById("notification-error");
    const markAllButton = document.getElementById("mark-all-read");
    const pager = document.querySelector(".notice-pages");
    let notifications = [], page = 1, pages = 1, total = 0, unreadCount = 0, pageSize = 15;
    let loading = false, revision = 0;

    function renderPages() {
        pager.hidden = pages <= 1;
        const first = (page - 1) * pageSize + 1;
        pager.querySelector("span").textContent = first + "–" + (first + notifications.length - 1) + " of " + total;
        const links = pager.querySelector("div");
        links.replaceChildren();
        function button(label, target, active = false) {
            const btn = document.createElement("button");
            btn.type = "button";
            btn.textContent = label;
            btn.disabled = target < 1 || target > pages;
            if (active) btn.setAttribute("aria-current", "page");
            btn.onclick = () => {
                if (target !== page) load(false, target);
            };
            links.append(btn);
        }
        button("Previous", page - 1);
        let last = 0;
        const start = Math.max(1, Math.min(page - 1, pages - 2));
        for (const n of new Set([1, start, start + 1, start + 2, pages])) {
            if (n > pages) continue;
            if (n > last + 1) links.append("…");
            button(n, n, n === page);
            last = n;
        }
        button("Next", page + 1);
    }

    const conversationUrl = projectId => {
        const url = new URL("/Client/Conversation/Index", window.location.origin);
        if (projectId && /^\d+$/.test(String(projectId))) url.searchParams.set("projectId", projectId);
        return url.pathname + url.search;
    };

    const actionFor = item => {
        if (item.link?.startsWith("/") && !item.link.startsWith("//")) return { label: "View details", href: item.link };
        if (item.kind === "booking-conflict") return { label: "Choose another time", href: "/Client/Marketplace/Index" };
        if (item.kind === "request-response") {
            const projectId = item.body?.match(/project\s*#?\s*(\d+)/i)?.[1];
            return /accepted/i.test(item.title) ? { label: "Open project chat", href: conversationUrl(projectId) }
                : { label: "View project tracking", href: "/Client/Tracking/Index" };
        }
        if (item.kind === "request-expired") return { label: "Choose another provider", href: "/Client/Marketplace/Index" };
        if (item.kind === "message") {
            const projectId = item.body?.match(/about\s+(\d+)/i)?.[1];
            return { label: "Open messages", href: conversationUrl(projectId) };
        }
        if (item.kind === "demo-payment") return { label: "View payment", href: "/Client/Payment/Index" };
        return { label: "View project tracking", href: "/Client/Tracking/Index" };
    };

    const iconFor = kind => kind === "request-response" ? "fa-check-circle"
        : kind === "request-expired" ? "fa-clock-o"
        : kind === "message" ? "fa-comment-o"
        : kind === "demo-payment" ? "fa-credit-card"
        : "fa-bell-o";

    const dialog = document.getElementById("notice-details");
    const markButton = dialog.querySelector(".mark-all-button");
    const timestamp = new Intl.DateTimeFormat("en-US", {
        timeZone: "Asia/Amman", year:"numeric", month:"short", day:"numeric", hour:"numeric", minute:"2-digit", hour12:true
    });
    dialog.querySelector(".record-close").onclick = () => dialog.close();

    function showNotice(item) {
        const action = actionFor(item);
        dialog.querySelector(".notice-symbol").className = "notice-symbol fa " + iconFor(item.kind);
        const badge = dialog.querySelector(".contract-state");
        badge.textContent = item.readAt ? "Read" : "Unread";
        badge.className = "contract-state " + (item.readAt ? "signed" : "waiting");
        const link = dialog.querySelector("a");
        dialog.querySelector("h2").textContent = item.title || "TEAMLY update";
        dialog.querySelector("p").textContent = item.body || "There is a new update on your account.";
        dialog.querySelector("time").textContent = timestamp.format(new Date(item.createdAt)) + " Amman";
        dialog.querySelector("[role=alert]").textContent = "";
        link.href = action.href;
        link.textContent = action.label;
        link.onclick = async event => {
            if (item.readAt) return;
            event.preventDefault();
            let navigated = false;
            const navigate = () => {
                if (!navigated && dialog.open) window.location.assign(action.href);
                navigated = true;
            };
            const fallback = window.setTimeout(navigate, 900);
            try { await markRead(item.id); }
            catch (reason) { showError(reason); }
            finally { window.clearTimeout(fallback); if (dialog.open) navigate(); }
        };
        markButton.hidden = !!item.readAt;
        markButton.onclick = async () => {
            markButton.disabled = true;
            try { await markRead(item.id); dialog.close(); }
            catch (reason) { dialog.querySelector("[role=alert]").textContent = reason.message || "Please try again."; }
            finally { markButton.disabled = false; }
        };
        dialog.showModal();
    }

    function render() {
        renderPages();
        summary.textContent = total + (total === 1 ? " update" : " updates") + (unreadCount ? " · " + unreadCount + " unread" : "");
        markAllButton.disabled = unreadCount === 0;
        document.querySelector(".heading-mark").classList.toggle("has-unread",unreadCount > 0);
        list.replaceChildren();
        empty.hidden = notifications.length !== 0;
        list.closest("table").hidden = !notifications.length;
        notifications.forEach(item => {
            const row = list.insertRow();
            row.classList.toggle("unread", !item.readAt);
            const cell = label => {
                const td = row.insertCell();
                td.dataset.label = label;
                return td;
            };
            const title = cell("Notification");
            const icon = document.createElement("i");
            icon.className = "fa " + iconFor(item.kind);
            icon.setAttribute("aria-hidden", "true");
            const text = document.createElement("bdi");
            text.textContent = item.title || "TEAMLY update";
            const preview = document.createElement("small");
            preview.dir = "auto";
            preview.textContent = item.body || "";
            title.append(icon, text, preview);
            cell("Date (Amman)").textContent = timestamp.format(new Date(item.createdAt));
            const badge = document.createElement("span");
            badge.className = item.readAt ? "contract-state signed" : "contract-state waiting";
            badge.textContent = item.readAt ? "Read" : "Unread";
            cell("Status").append(badge);
            const button = document.createElement("button");
            button.type = "button";
            button.className = "record-open";
            button.setAttribute("aria-haspopup", "dialog");
            button.textContent = "Details";
            button.onclick = () => showNotice(item);
            cell("Actions").append(button);
        });
        list.setAttribute("aria-busy", "false");
        window.dispatchEvent(new CustomEvent("teamly:notifications-changed"));
    }

    function showError(reason) {
        error.textContent = reason?.message || "Could not update notifications. Please try again.";
        error.hidden = false;
    }

    async function load(silent = false, target = page) {
        if (loading || (silent && dialog.open)) return;
        loading = true;
        const version = revision;
        try {
            const data = await window.TEAMLY.request("/api/notifications?page=" + target);
            if (version !== revision) return;
            if (silent && error.hidden && data.total === total && data.unread === unreadCount &&
                JSON.stringify(data.items) === JSON.stringify(notifications)) return;
            const changed = data.page !== page;
            ({items:notifications, page, pages, total, unread:unreadCount, pageSize} = data);
            error.hidden = true;
            render();
            if (changed) {
                const region = list.closest(".records-scroll");
                region.focus({preventScroll:true});
            }
        } catch (reason) {
            if (!silent) showError(reason);
        } finally { loading = false; }
    }

    async function markRead(id) {
        await window.TEAMLY.request(`/api/notifications/${id}/read`, { method: "POST", body: {} });
        const item = notifications.find(row => row.id === id);
        revision++;
        if (item && !item.readAt) {
            item.readAt = new Date().toISOString();
            unreadCount = Math.max(0,unreadCount - 1);
        }
        error.hidden = true;
        render();
    }

    markAllButton.addEventListener("click", async () => {
        markAllButton.disabled = true;
        try {
            await window.TEAMLY.request("/api/notifications/read-all", { method: "POST" });
            revision++;
            unreadCount = 0;
            const now = new Date().toISOString();
            notifications.forEach(item => { item.readAt ||= now; });
            error.hidden = true;
            render();
        } catch (reason) {
            showError(reason);
            markAllButton.disabled = false;
        }
    });

    async function mountSidebar() {
        try {
            const response = await fetch("../sidebar_client/sidbar.html", { credentials: "same-origin", cache: "no-store" });
            if (!response.ok) throw new Error("Could not load navigation.");
            document.getElementById("sidebar-container").innerHTML = await response.text();
            const script = document.createElement("script");
            script.src = "../sidebar_client/sidbar.js";
            document.body.appendChild(script);
        } catch (reason) { showError(reason); }
    }

    mountSidebar();
    load();
    window.setInterval(() => load(true), 15000);
})();
