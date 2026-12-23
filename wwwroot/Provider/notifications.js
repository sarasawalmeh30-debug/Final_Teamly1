(() => {
    "use strict";
    document.getElementById("new-request-heading")?.closest("section").remove();
    const activityList = document.getElementById("recent-list");
    const emptyState = document.getElementById("empty-recent");
    const summary = document.getElementById("notification-summary");
    const errorBox = document.getElementById("notifications-error");
    const markAllButton = document.getElementById("mark-all-read");


    const actionFor = item => {
        if (item.link?.startsWith("/") && !item.link.startsWith("//") && new URL(item.link, location.origin).origin === location.origin) return { label: item.kind === "project-request" ? "View request" : "Open related page", href: item.link };
        if (item.kind === "message") {
            const projectId = item.body?.match(/about\s+(\d+)/i)?.[1];
            const chat = new URL("/Client/Conversation/Index", window.location.origin);
            chat.searchParams.set("role", "provider");
            if (projectId) chat.searchParams.set("projectId", projectId);
            return { label: "Open project chat", href: chat.pathname + chat.search };
        }
        if (item.kind === "demo-payment") return { label: "View subscription", href: "/Provider/Subscription/Index" };
        if (item.kind === "company-team-response" || item.kind === "company-team-ready") {
            const requestId = item.body?.match(/request\s+#?(\d+)/i)?.[1];
            return { label: "Review team approvals", href: `/Company/Team/Index${requestId ? `?requestId=${encodeURIComponent(requestId)}` : ""}` };
        }
        if (item.kind === "seed-welcome") return { label: "View your profile", href: "/Provider/Profile/Index" };
        return { label: "View requests", href: "/Provider/Requests/Index" };
    };

    const iconFor = kind => kind === "project-request" ? "fa-inbox"
        : kind === "message" ? "fa-comment-o"
        : kind === "demo-payment" ? "fa-credit-card"
        : kind === "company-team-response" || kind === "company-team-ready" ? "fa-users"
        : "fa-bell-o";

    const el = (tag, cls, text) => {
        const node = document.createElement(tag);
        node.className = cls;
        if (text != null) node.textContent = text;
        return node;
    };
    const table = el("table","notice-table");
    table.setAttribute("aria-labelledby","recent-heading");
    table.innerHTML = "<thead><tr><th>Notification</th><th>Date · Amman</th><th>Status</th><th>Actions</th></tr></thead><tbody></tbody>";
    activityList.append(table);
    const pager = el("nav","notice-pages");
    pager.setAttribute("aria-label","Notification pages");
    activityList.after(pager);
    const dialog = el("dialog","notice-dialog");
    dialog.setAttribute("aria-labelledby","notice-heading");
    dialog.innerHTML = '<header><strong id="notice-heading">Notification details</strong><button aria-label="Close" autofocus>×</button></header><section><div class="notice-meta"></div><h3 dir="auto"></h3><p dir="auto"></p></section><footer><a></a></footer>';
    document.body.append(dialog);
    dialog.querySelector("button").onclick = () => dialog.close();
    const dateFormat = new Intl.DateTimeFormat("en-US",{dateStyle:"medium",timeStyle:"short",timeZone:"Asia/Amman"});
    function timestamp(item) {
        const value = item.createdAt;
        const when = new Date(/(Z|[+-]\d\d:\d\d)$/i.test(value) ? value : value+"Z");
        return el("time","notice-time",dateFormat.format(when));
    }
    function status(item) {
        return el("span",item.readAt ? "notice-status read" : "notice-status",item.readAt ? "Read" : "Unread");
    }
    let current = 1, revision = 0, saving = 0;
    function details(item, row) {
        const link = actionFor(item);
        const meta = dialog.querySelector(".notice-meta");
        meta.replaceChildren(status(item),timestamp(item),"Amman");
        dialog.querySelector("h3").textContent = item.title || "TEAMLY update";
        dialog.querySelector("p").textContent = item.body || "There is a new update on your provider account.";
        const action = dialog.querySelector("a");
        action.href = link.href;
        action.textContent = link.label + " →";
        dialog.dataset.id = item.id;
        dialog.showModal();
        if (!item.readAt) updateRead(item,row);
    }
    function renderRow(item) {
        const row = el("tr",item.readAt ? "" : "unread");
        const main = row.insertCell();
        const copy = el("div","notice-copy");
        const icon = el("i","fa "+iconFor(item.kind));
        icon.setAttribute("aria-hidden","true");
        const title = el("strong","",item.title || "TEAMLY update");
        const body = el("span","",item.body);
        title.dir = body.dir = "auto";
        copy.append(icon,title,body,timestamp(item));
        main.append(copy);
        row.insertCell().append(timestamp(item));
        row.insertCell().append(status(item));
        const button = el("button","notice-open","Details →");
        button.setAttribute("aria-haspopup","dialog");
        button.setAttribute("aria-label","Details · "+title.textContent);
        button.onclick = () => details(item,row);
        row.insertCell().append(button);
        return row;
    }
    function pagination(pages) {
        pager.replaceChildren();
        pager.hidden = pages <= 1;
        if (pager.hidden) return;
        function add(label,page) {
            const button = el("button","",label);
            button.disabled = page < 1 || page > pages;
            if (page === current) button.setAttribute("aria-current","page");
            button.onclick = () => { if (page !== current) load(page,"navigate"); };
            pager.append(button);
        }
        add("Previous",current-1);
        const start = Math.max(1,Math.min(current-2,pages-4));
        for(let page=start;page<=Math.min(pages,start+4);page++) add(page,page);
        add("Next",current+1);
    }
    function counts(data) {
        summary.textContent = data.total + (data.total === 1 ? " update" : " updates") + " · " + data.unread + " unread";
        markAllButton.disabled = saving > 0 || !data.unread;
    }
    let result;
    async function load(page, mode) {
        const token = ++revision;
        if(mode !== "poll") activityList.setAttribute("aria-busy","true");
        try {
            const data = await TEAMLY.request("/api/notifications?page="+page);
            if(token !== revision || dialog.open) return;
            if (mode === "poll" && JSON.stringify(result) === JSON.stringify(data)) return;
            const focusIndex = [...table.querySelectorAll("button")].indexOf(document.activeElement);
            current = data.page;
            result = data;
            counts(data);
            table.tBodies[0].replaceChildren(...data.items.map(renderRow));
            table.hidden = !data.items.length;
            emptyState.hidden = !!data.items.length;
            pagination(data.pages);
            if(mode !== "poll") errorBox.hidden = true;
            if(mode === "navigate") {
                summary.tabIndex = -1;
                summary.focus({preventScroll:true});
                summary.closest("section").scrollIntoView({block:"start"});
            } else if (focusIndex >= 0) table.querySelectorAll("button")[focusIndex]?.focus({preventScroll:true});
        } catch (error) {
            if(token !== revision || mode === "poll") return;
            errorBox.textContent = error.message || "Unable to load notifications.";
            errorBox.hidden = false;
            if(!result) summary.textContent = "Notifications unavailable";
        } finally {
            if(token === revision) activityList.setAttribute("aria-busy","false");
        }
    }
    async function updateRead(item,row) {
        saving++;
        const pageData = result;
        ++revision;
        activityList.setAttribute("aria-busy","false");
        markAllButton.disabled = true;
        try {
            await TEAMLY.request(item ? "/api/notifications/"+item.id+"/read" : "/api/notifications/read-all",{method:"POST",body:{}});
            const now = new Date().toISOString();
            if (item) {
                item.readAt = now;
                pageData.unread = Math.max(0,pageData.unread-1);
                row.classList.remove("unread");
                row.cells[2].replaceChildren(status(item));
                if (dialog.dataset.id === String(item.id)) dialog.querySelector(".notice-status").replaceWith(status(item));
            } else {
                pageData.items.forEach(n => n.readAt ||= now);
                pageData.unread = 0;
                if (result === pageData) table.tBodies[0].replaceChildren(...pageData.items.map(renderRow));
            }
            errorBox.hidden = true;
            window.dispatchEvent(new CustomEvent("teamly:notifications-changed"));
        } catch (error) {
            errorBox.textContent = error.message || "Could not mark notifications as read.";
            errorBox.hidden = false;
        } finally {
            saving--;
            counts(result);
            if (!saving && result !== pageData) load(current,"poll");
        }
    }
    markAllButton.onclick = () => updateRead();
    load(1);
    setInterval(() => {
        if (!document.hidden && !dialog.open && !saving && activityList.getAttribute("aria-busy") !== "true") load(current,"poll");
    },15000);
})();
