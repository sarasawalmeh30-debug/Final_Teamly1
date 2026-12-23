(() => {
    const tools = document.querySelector(".contract-tools");
    const body = document.querySelector(".agreement-list tbody");
    if (!tools || !body) return;

    const buttons = tools.querySelectorAll("[data-filter]");
    const search = tools.querySelector("input");
    const empty = document.querySelector(".contracts-no-results");
    let filter = "all";
    const matches = (row, key) => key === "all" || row.dataset.status === key ||
        (key === "review" && row.dataset.review === "yes");

    function update() {
        const query = search.value.trim().toLowerCase();
        const rows = [...body.rows];
        for (const button of buttons) {
            const key = button.dataset.filter;
            button.setAttribute("aria-pressed", String(key === filter));
            button.querySelector("span").textContent = rows.filter(row => matches(row, key)).length;
        }
        for (const row of rows) {
            const text = row.cells[0].textContent + " " + row.cells[1].textContent;
            row.hidden = !matches(row, filter) || !text.toLowerCase().includes(query);
        }
        empty.hidden = rows.some(row => !row.hidden);
    }

    buttons.forEach(button => button.addEventListener("click", () => {
        filter = button.dataset.filter;
        update();
    }));
    search.addEventListener("input", update);
    // The booking dialog replaces the updated row after signing.
    new MutationObserver(update).observe(body, { childList: true });
    tools.hidden = false;
    update();
})();
