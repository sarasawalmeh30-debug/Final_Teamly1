(() => {
    const table = document.querySelector(".delivery-list");
    table.addEventListener("click", event => {
        const trigger = event.target.closest(".record-open");
        if (trigger?.tagName === "BUTTON") {
            const dialog = trigger.closest("tr").querySelector("dialog.record-popup");
            if (dialog && !dialog.open) dialog.showModal();
        }
        event.target.closest(".record-close")?.closest("dialog")?.close();
    });
    const filters = document.querySelectorAll(".dispatch-tabs button");
    let filter = "all";
    function render() {
        let count = 0;
        for (const row of table.tBodies[0].rows) {
            row.hidden = filter !== "all" && row.dataset.status !== filter;
            if (!row.hidden) count++;
        }
        table.parentElement.hidden = count === 0;
        document.querySelector(".dispatch-none").hidden = count > 0;
        document.querySelector("#trip-count").textContent = count + (count === 1 ? " booking" : " bookings");
    }

    filters.forEach(button => button.addEventListener("click", () => {
        filters.forEach(option => option.setAttribute("aria-pressed", String(option === button)));
        filter = button.dataset.filter;
        render();
    }));
    window.addEventListener("hashchange", () => filters[0].click());
    new MutationObserver(render).observe(table.tBodies[0], {childList:true});
    render();
})();
