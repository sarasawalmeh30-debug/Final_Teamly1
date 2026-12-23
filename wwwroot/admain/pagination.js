(() => {
    const size = 15;
    function pager(anchor, count, page, change) {
        let nav = anchor.nextElementSibling;
        if (!nav?.classList.contains("admin-pages")) {
            nav = document.createElement("nav");
            nav.className = "admin-pages";
            nav.setAttribute("aria-label", (anchor.closest("section")?.querySelector("h2")?.textContent || "Records") + " pages");
            anchor.after(nav);
        }
        nav.replaceChildren();
        nav.hidden = count <= size;
        if (nav.hidden) return;
        const last = Math.ceil(count / size);
        const range = document.createElement("span");
        range.setAttribute("aria-live", "polite");
        range.textContent = `Showing ${(page - 1) * size + 1}–${Math.min(page * size, count)} of ${count}`;
        const group = document.createElement("div");
        nav.append(range, group);
        function button(label, target, current = false) {
            const btn = document.createElement("button");
            btn.type = "button";
            btn.textContent = label;
            btn.disabled = target < 1 || target > last;
            if (current) btn.setAttribute("aria-current", "page");
            btn.onclick = () => {
                if (target === page) return;
                change(target);
                nav.querySelector("[aria-current]")?.focus({ preventScroll:true });
                if (anchor.getBoundingClientRect().top < 0) anchor.scrollIntoView({block:"start"});
            };
            group.append(btn);
        }
        button("Previous", page - 1);
        let prev = 0;
        for (const n of new Set([1, page - 1, page, page + 1, last])) {
            if (n < 1 || n > last) continue;
            if (n > prev + 1) group.append("…");
            button(n, n, n === page);
            prev = n;
        }
        button("Next", page + 1);
    }
    // Keep filter visibility independent from page visibility.
    function attach(list) {
        const table = list.closest("table");
        const anchor = table ? table.parentElement : list;
        let page = 1;
        function render(next) {
            const rows = [...list.children].filter(row => !row.hidden && row.matches("tr, article"));
            page = Math.max(1, Math.min(next, Math.ceil(rows.length / size)));
            const start = (page - 1) * size;
            rows.forEach((row, i) => row.classList.toggle("admin-page-away", i < start || i >= start + size));
            pager(anchor, rows.length, page, render);
        }
        function reset() { render(1); }
        const observer = new MutationObserver(changes => {
            if (changes.some(c => c.target === list || c.target.parentElement === list && c.type === "attributes")) reset();
        });
        observer.observe(list, {childList:true, subtree:true, attributeFilter:["hidden"]});
        reset();
    }
    window.AdminPagination = { size, pager };
    document.addEventListener("DOMContentLoaded", () => {
        document.querySelectorAll("table:is(.client-table,.requests-table,.provider-table,.project-table,.financial-table) > tbody, #serviceCards, #notificationList, #admin-review-list").forEach(attach);
    });
})();
