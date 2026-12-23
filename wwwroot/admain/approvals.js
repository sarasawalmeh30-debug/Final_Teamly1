(() => {
    const panel = document.getElementById("approvals");
    const search = panel.querySelector("input[type=search]");
    const type = panel.querySelector("#review-type");
    const state = panel.querySelector("#review-state");
    const rows = [...panel.querySelectorAll("tbody tr")];
    function filter() {
        let count = 0;
        const term = search.value.trim().toLowerCase();
        for (const row of rows) {
            const match = !state.value || (state.value === "terms" ? row.dataset.pending === "yes" : row.dataset.state === state.value);
            row.hidden = !match || (type.value && row.dataset.type !== type.value) || !row.textContent.toLowerCase().includes(term);
            if (!row.hidden) count++;
        }
        panel.querySelector("#match-count").textContent = count;
        panel.querySelector("#review-empty").hidden = count > 0;
    }
    search.addEventListener("input", filter);
    for (const select of [type,state]) select.addEventListener("change", filter);
    filter();
    panel.addEventListener("click", event => {
        const view = event.target.closest("button[aria-controls]");
        if (view) {
            const dialog = document.getElementById(view.getAttribute("aria-controls"));
            dialog.showModal();
            dialog.scrollTop = 0;
        }
        if (event.target.closest("[data-close]")) event.target.closest("dialog").close();
    });
    panel.addEventListener("close", event => {
        event.target.querySelectorAll("video").forEach(video => video.pause());
    }, true);
})();