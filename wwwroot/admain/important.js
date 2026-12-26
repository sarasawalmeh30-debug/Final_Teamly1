(() => {
    const inbox = document.querySelector("#important-inbox");
    const search = inbox.querySelector("input[type=search]");
    const status = inbox.querySelector("select");
    function filter() {
        const term = search.value.trim().toLowerCase();
        const rows = inbox.querySelectorAll("tbody tr");
        let count = 0;
        for (const row of rows) {
            row.hidden = (status.value && status.value !== row.dataset.status) ||
                !row.textContent.toLowerCase().includes(term);
            if (!row.hidden) count++;
        }
        inbox.querySelector(".clients-empty").hidden = count > 0;
        inbox.querySelector(".clients-count").textContent =
            `Matched ${count} of ${rows.length} ${rows.length === 1 ? "report" : "reports"}`;
    }
    search.addEventListener("input",filter);
    status.addEventListener("change",filter);
    inbox.addEventListener("click",event=>{
        const button = event.target.closest("button[aria-controls]");
        if (button) document.getElementById(button.getAttribute("aria-controls")).showModal();
    });
    inbox.addEventListener("reports-updated",filter);
    filter();
    // Stop a double click from sending the same message twice.
    inbox.addEventListener("submit",event=>{
        if (event.target.matches("[data-report-form]")) event.target.querySelector("button").disabled = true;
    });
    // Return to the same report after a message is sent, and open the one linked from a notification.
    const open = new URLSearchParams(location.search).get("open");
    if (/^\d+$/.test(open || "")) {
        inbox.querySelector(`dialog[data-agreement="${open}"]`)?.showModal();
        history.replaceState(null,"",location.pathname);
    }
})();
