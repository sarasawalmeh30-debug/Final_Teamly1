(() => {
    const dialog = document.getElementById("inbox-details");
    const content = dialog.querySelector(".client-detail-content");
    let request;
    dialog.addEventListener("close", () => {
        request?.abort();
        content.replaceChildren();
    });
    content.addEventListener("submit", event => {
        const button = event.target.querySelector("button[type=submit]");
        button.disabled = true;
        button.querySelector("span").textContent = "Sending";
    });
    for (const card of document.querySelectorAll(".inbox-card")) {
        const input = card.querySelector("input");
        const projects = input.id === "chatSearch";
        const rows = [...card.querySelectorAll("tbody tr")];
        const count = card.querySelector(".clients-count");
        const empty = card.querySelector(".clients-empty");
        let timer, search;
        function filter(ids = new Set()) {
            const q = input.value.trim().toLowerCase();
            let visible = 0;
            for (const row of rows) {
                const text = row.textContent + " " + (row.querySelector("template")?.content.textContent || "");
                row.hidden = !text.toLowerCase().includes(q) && !ids.has(Number(row.dataset.project));
                if (!row.hidden) visible++;
            }
            count.textContent = "Matched " + visible + " of " + rows.length + (projects ? " projects" : " submissions");
            empty.hidden = visible > 0;
            empty.textContent = rows.length ? "No matching records." : projects ? "No project messages yet." : "No contact requests yet.";
        }
        input.addEventListener("input", () => {
            clearTimeout(timer);
            search?.abort();
            filter();
            const q = input.value.trim();
            if (!projects || !q || !rows.length) return;
            const {signal} = search = new AbortController();
            count.textContent = "Searching conversations…";
            empty.hidden = true;
            timer = setTimeout(async () => {
                try {
                    const result = await fetch("/Admin/Messages/Search?q=" + encodeURIComponent(q), {signal});
                    if (!result.ok) throw new Error();
                    const matches = await result.json();
                    if (!signal.aborted) filter(new Set(matches));
                } catch {
                    if (!signal.aborted) count.textContent = "Message search unavailable. Showing project matches only.";
                }
            }, 250);
        });
        filter();
        card.addEventListener("click", async event => {
            const button = event.target.closest("button[data-title]");
            if (!button) return;
            const id = button.closest("tr").dataset.project;
            dialog.querySelector(".eyebrow").textContent = projects ? "PROJECT #" + id + " · AMMAN TIME" : "CONTACT & SUPPORT";
            dialog.querySelector("h2").textContent = button.dataset.title || "Contact request";
            content.textContent = "Loading conversations…";
            dialog.showModal();
            dialog.scrollTop = 0;
            if (!projects) {
                content.replaceChildren(button.closest("tr").querySelector("template").content.cloneNode(true));
                if ("reply" in button.dataset) content.querySelector("textarea").focus();
                return;
            }
            const {signal} = request = new AbortController();
            try {
                const result = await fetch(button.dataset.url, {signal, cache:"no-store"});
                if (!result.ok || result.redirected) throw new Error();
                const html = await result.text();
                if (!signal.aborted) content.innerHTML = html;
            } catch {
                if (!signal.aborted) content.textContent = "Could not load this conversation. Close and try again.";
            }
        });
    }
    // A reply that was not sent opens again with its text.
    document.querySelector("tr[data-unsent='true'] button[data-reply]")?.click();
})();