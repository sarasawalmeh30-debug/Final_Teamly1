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
})();
