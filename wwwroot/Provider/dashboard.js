// The server renders the dashboard. This runs the search box over the requests on the page.
(() => {
    "use strict";
    const search = document.getElementById("request-search");
    const rows = [...document.querySelectorAll("#recentRequests .recent-row")];
    if (!rows.length) return;
    search.addEventListener("input", () => {
        const words = search.value.trim().toLowerCase();
        let shown = 0;
        rows.forEach((row, index) => {
            row.hidden = words ? !row.dataset.search.includes(words) : index > 4;
            if (!row.hidden) shown++;
        });
        document.getElementById("recentNone").hidden = shown > 0;
        document.querySelector(".provider-home").classList.toggle("searching", Boolean(words));
        document.querySelector(".recent-panel h2").textContent = words ? "Search results" : "Recent requests";
    });
})();
