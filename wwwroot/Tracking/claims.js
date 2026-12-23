(() => {
    const list = document.querySelector(".claims-list");
    list.addEventListener("click",event=>{
        const trigger=event.target.closest("button[aria-controls]");
        if(trigger) document.getElementById(trigger.getAttribute("aria-controls")).showModal();
    });
    const search = list.querySelector("input");
    const status = list.querySelector("select");
    const body = list.querySelector("tbody");
    function filter() {
        const term = search.value.trim().toLowerCase();
        let shown = 0;
        for (const row of body.rows) {
            row.hidden = (status.value && row.dataset.stage !== status.value) || !(row.textContent+" #"+(row.dataset.booking||"")).toLowerCase().includes(term);
            if (!row.hidden) shown++;
        }
        list.querySelector("#claims-empty").hidden = shown > 0;
        list.querySelector("#claim-count").textContent = list.classList.contains("dispute-list")
            ? `Matched ${shown} of ${body.rows.length} ${body.rows.length === 1 ? "case" : "cases"}`
            : shown + " of " + body.rows.length + (body.rows.length === 1 ? " booking" : " bookings");
    }
    search.addEventListener("input",filter);
    status.addEventListener("change",filter);
    new MutationObserver(() => {
        const selected = status.value;
        const stages = [...new Set(Array.from(body.rows,r=>r.dataset.stage))].sort();
        status.replaceChildren(new Option("All statuses",""), ...stages.map(stage=>new Option(stage,stage)));
        if (stages.includes(selected)) status.value = selected;
        filter();
    }).observe(body,{childList:true});
    filter();
})();