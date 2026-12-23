(() => {
    const assistantScript = document.createElement("script");
    assistantScript.src = "/assistant/workspace-assistant.js?v=25";
    document.head.append(assistantScript);
    const container = document.getElementById("admin-sidebar-container");
    if (!container) return;
 
    fetch("/admain/admin-sidebar.html")
        .then(r => { if (!r.ok) throw new Error("Could not load admin sidebar (" + r.status + ")."); return r.text(); })
        .then(markup => { container.innerHTML = markup; init(container); document.dispatchEvent(new CustomEvent("admin-sidebar-ready")); })
        .catch(err => console.error("Admin sidebar failed to load:", err));
 
    function init(root) {
        const sidebar = root.querySelector("#adminSidebar");
        const openBtn = root.querySelector("#adminSidebarToggle");
        const closeBtn = root.querySelector("#adminSidebarClose");
        const scrim = root.querySelector("#adminSidebarScrim");
        if (!sidebar || !openBtn || !closeBtn || !scrim) return;

        const scrollArea = sidebar.querySelector(".admin-sidebar-scroll-content");
        const scrollTrack = sidebar.querySelector(".admin-sidebar-scroll-track");
        const scrollThumb = sidebar.querySelector(".admin-sidebar-scroll-thumb");
        if (scrollArea && scrollTrack && scrollThumb) {
            let dragOffset = 0;
            const syncScrollbar = () => {
                const trackHeight = scrollTrack.clientHeight;
                if (!trackHeight) return;
                const maxScroll = scrollArea.scrollHeight - scrollArea.clientHeight;
                const thumbHeight = Math.min(trackHeight, 32);
                const maxThumbTop = Math.max(0, trackHeight - thumbHeight);
                const progress = maxScroll > 0 ? scrollArea.scrollTop / maxScroll : 0;
                scrollThumb.style.height = `${thumbHeight}px`;
                scrollThumb.style.top = `${progress * maxThumbTop}px`;
                scrollTrack.classList.toggle("is-needed", maxScroll > 1);
                scrollThumb.setAttribute("aria-valuenow", String(Math.round(progress * 100)));
            };
            const setScrollFromPointer = clientY => {
                const rect = scrollTrack.getBoundingClientRect();
                const thumbHeight = scrollThumb.offsetHeight;
                const maxThumbTop = Math.max(0, rect.height - thumbHeight);
                const nextTop = Math.min(maxThumbTop, Math.max(0, clientY - rect.top - dragOffset));
                const maxScroll = scrollArea.scrollHeight - scrollArea.clientHeight;
                scrollArea.scrollTop = maxThumbTop ? nextTop / maxThumbTop * maxScroll : 0;
            };
            scrollThumb.addEventListener("pointerdown", event => {
                event.preventDefault(); dragOffset = event.clientY - scrollThumb.getBoundingClientRect().top;
                scrollThumb.setPointerCapture(event.pointerId); scrollThumb.classList.add("is-dragging"); scrollArea.style.scrollBehavior = "auto";
            });
            scrollThumb.addEventListener("pointermove", event => { if (scrollThumb.hasPointerCapture(event.pointerId)) setScrollFromPointer(event.clientY); });
            const stopDragging = () => { scrollThumb.classList.remove("is-dragging"); scrollArea.style.scrollBehavior = ""; };
            ["pointerup", "pointercancel", "lostpointercapture"].forEach(type => scrollThumb.addEventListener(type, stopDragging));
            scrollTrack.addEventListener("pointerdown", event => {
                if (event.target === scrollThumb || scrollThumb.contains(event.target)) return;
                dragOffset = scrollThumb.offsetHeight / 2; setScrollFromPointer(event.clientY);
            });
            scrollTrack.addEventListener("wheel", event => { scrollArea.scrollTop += event.deltaY; event.preventDefault(); }, { passive:false });
            scrollThumb.addEventListener("keydown", event => {
                const page = scrollArea.clientHeight * .8;
                if (event.key === "ArrowDown") scrollArea.scrollTop += 36;
                else if (event.key === "ArrowUp") scrollArea.scrollTop -= 36;
                else if (event.key === "PageDown") scrollArea.scrollTop += page;
                else if (event.key === "PageUp") scrollArea.scrollTop -= page;
                else if (event.key === "Home") scrollArea.scrollTop = 0;
                else if (event.key === "End") scrollArea.scrollTop = scrollArea.scrollHeight;
                else return;
                event.preventDefault();
            });
            scrollArea.addEventListener("scroll", syncScrollbar, { passive:true });
            window.addEventListener("resize", syncScrollbar);
            const observer = new ResizeObserver(syncScrollbar);
            observer.observe(scrollArea);
            Array.from(scrollArea.children).forEach(child => observer.observe(child));
            window.addEventListener("load", syncScrollbar, { once:true });
            syncScrollbar(); requestAnimationFrame(syncScrollbar);
        }
 
        const close = () => {
            sidebar.classList.remove("is-open"); scrim.classList.remove("is-visible");
            document.body.classList.remove("admin-drawer-open"); openBtn.setAttribute("aria-expanded", "false");
        };
        const open = () => {
            sidebar.classList.add("is-open"); scrim.classList.add("is-visible");
            document.body.classList.add("admin-drawer-open"); openBtn.setAttribute("aria-expanded", "true"); closeBtn.focus();
        };
        openBtn.addEventListener("click", open);
        closeBtn.addEventListener("click", () => { close(); openBtn.focus(); });
        scrim.addEventListener("click", close);
        document.addEventListener("keydown", e => {
            if (e.key === "Escape" && sidebar.classList.contains("is-open")) { close(); openBtn.focus(); }
        });
 
        // Active link follows the section id in the URL hash (default: overview).
        const links = [...sidebar.querySelectorAll("a[data-admin-nav]")];
        const setActive = key => links.forEach(a => {
            const on = a.dataset.adminNav === key;
            a.classList.toggle("is-active", on);
            if (on) a.setAttribute("aria-current", "page"); else a.removeAttribute("aria-current");
        });
        const normalizeKey = key => key === "signups" ? "clients" : key;
        const currentPath = location.pathname;
        const pageKey = /^\/Admin\/Approvals(?:\/|$)/i.test(currentPath) ? "approvals" : /^\/Admin\/Important(?:\/|$)/i.test(currentPath) ? "important" : /^\/Bookings(?:\/|$)/i.test(currentPath)
            ? (new URLSearchParams(location.search).get("claims")==="true" ? "claims" : "delivery")
            : /\/admin\/clients(?:\/index)?$/i.test(currentPath) || /\/clients\.html$/i.test(currentPath) ? "clients" : /\/admin\/providers(?:\/index)?$/i.test(currentPath) || /\/providers\.html$/i.test(currentPath) ? "providers" : /\/admin\/requests(?:\/index)?$/i.test(currentPath) || /\/requests\.html$/i.test(currentPath) ? "requests" : /\/admin\/projects(?:\/index)?$/i.test(currentPath) || /\/projects\.html$/i.test(currentPath) ? "projects" : /\/admin\/reviews(?:\/index)?$/i.test(currentPath) || /\/reviews\.html$/i.test(currentPath) ? "reviews" : /\/admin\/messages(?:\/index)?$/i.test(currentPath) || /\/messages\.html$/i.test(currentPath) ? "messages" : /\/admin\/financial(?:\/index)?$/i.test(currentPath) || /\/financial\.html$/i.test(currentPath) ? "payments" : /\/admin\/notifications(?:\/index)?$/i.test(currentPath) || /\/notifications\.html$/i.test(currentPath) ? "activity" : /\/admin\/services(?:\/index)?$/i.test(currentPath) || /\/services\.html$/i.test(currentPath) ? "services" : /\/settings\.html$/i.test(currentPath) ? "settings" : null;
        const fromHash = () => setActive(pageKey || normalizeKey((location.hash || "#overview").slice(1)));
        links.forEach(a => a.addEventListener("click", () => { close(); setActive(a.dataset.adminNav); }));
        window.addEventListener("hashchange", fromHash);
        fromHash();

        const badge = root.querySelector("#important-count");
        async function updateReports() {
            if (document.hidden || !badge) return;
            try {
                const response = await fetch("/Admin/Important/Count", {cache:"no-store"});
                if (!response.ok || response.redirected) return;
                const {unread, latest} = await response.json();
                badge.hidden = !unread;
                badge.textContent = unread || "";
                const inbox = document.getElementById("important-inbox");
                if (inbox && !inbox.querySelector("dialog[open]") && (latest > Number(inbox.dataset.latest) || unread !== Number(inbox.dataset.unread))) {
                    const page = await fetch("/Admin/Important/Index", {cache:"no-store"});
                    const next = new DOMParser().parseFromString(await page.text(),"text/html").getElementById("important-inbox");
                    if (next && !inbox.querySelector("dialog[open]")) {
                        const stats = next.ownerDocument.querySelector(".clients-stats");
                        if (stats) document.querySelector(".clients-stats")?.replaceWith(stats);
                        for (const selector of ["tbody", ".clients-empty"]) {
                            inbox.querySelector(selector).replaceWith(next.querySelector(selector));
                        }
                        Object.assign(inbox.dataset,next.dataset);
                        inbox.dispatchEvent(new Event("reports-updated"));
                    }
                }
            } catch { /* Retry on the next poll. */ }
        }
        updateReports();
        setInterval(updateReports, 10000);
        document.addEventListener("visibilitychange", updateReports);
 
        const name = (window.TEAMLY_ADMIN_NAME || "").trim();
        if (name) {
            root.querySelector("#adminSidebarName").textContent = name;
            root.querySelector("#adminSidebarAvatar").textContent = name.charAt(0).toUpperCase();
        }
        root.querySelector("#adminLogout").addEventListener("click", async event => {
            event.preventDefault();
            try { await window.TEAMLY.signOut(); } finally { window.location.href = "/Client/Account/Login"; }
        });
    }
})();
 
