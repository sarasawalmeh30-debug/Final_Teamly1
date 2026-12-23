(() => {
    const list = document.querySelector(".provider-jobs");
    const search = list.querySelector("#job-search");
    function filter() {
        const query = search.value.trim().toLowerCase();
        let matches = 0;
        for (const row of list.querySelectorAll("tbody tr")) {
            row.hidden = !row.textContent.toLowerCase().includes(query);
            if (!row.hidden) matches++;
        }
        list.querySelector(".jobs-empty").hidden = matches > 0;
        list.querySelector("h2 span").textContent = matches;
    }
    search.addEventListener("input", filter);
    new MutationObserver(filter).observe(list.querySelector("tbody"), { childList:true });
    list.addEventListener("click", event => {
        const button = event.target.closest("[data-request]");
        if (button) document.getElementById("request-" + button.dataset.request).showModal();
    });
})();
