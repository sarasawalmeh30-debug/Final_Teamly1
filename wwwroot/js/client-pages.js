// Shared by the client, provider and company pages: side menu, server-rendered popups and quiet refresh.
(() => {
    "use strict";

    async function mountSidebar() {
        const host = document.getElementById("sidebar-container");
        if (!host || host.dataset.guest === "true" || host.querySelector("#sidebar")) return;
        try {
            const response = await fetch("/sidebar_client/sidbar.html", { credentials: "same-origin", cache: "no-cache" });
            if (!response.ok) throw new Error(`Sidebar request failed (${response.status}).`);
            host.innerHTML = await response.text();
            host.hidden = false;
            if (window.initializeSidebar) window.initializeSidebar();
            else if (!document.querySelector('script[src*="sidebar_client/sidbar.js"]')) {
                const script = document.createElement("script");
                script.src = "/sidebar_client/sidbar.js";
                document.body.append(script);
            }
        } catch (error) { console.error(error); }
    }

    document.addEventListener("click", event => {
        const opener = event.target.closest("[data-open-dialog]");
        if (opener) document.getElementById(opener.dataset.openDialog)?.showModal();
        if (event.target.closest("[data-close-dialog]")) event.target.closest("dialog").close();
    });
    // A form that was refused comes back with its popup already filled in.
    document.querySelectorAll('dialog[data-open="true"]').forEach(dialog => dialog.showModal());

    // One press sends a form once.
    document.addEventListener("submit", event => {
        if (event.defaultPrevented || event.target.method === "dialog") return;
        const form = event.target;
        if (form.dataset.sending) { event.preventDefault(); return; }
        form.dataset.sending = "true";
    });
    window.addEventListener("pageshow", () => document.querySelectorAll("form[data-sending]").forEach(form => delete form.dataset.sending));

    // Loads the same page again and swaps one part of it when the server has something new.
    async function refresh(selector, url = location.href) {
        const response = await fetch(url, { credentials: "same-origin", cache: "no-store" });
        if (!response.ok || response.redirected) return false;
        const fresh = new DOMParser().parseFromString(await response.text(), "text/html").querySelector(selector);
        const current = document.querySelector(selector);
        if (!fresh || !current || fresh.dataset.version !== undefined && fresh.dataset.version === current.dataset.version) return false;
        current.replaceWith(document.adoptNode(fresh));
        return true;
    }

    window.TeamlyPage = Object.freeze({ mountSidebar, refresh });
    mountSidebar();
})();
