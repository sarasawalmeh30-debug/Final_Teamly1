(() => {
    const form = document.querySelector(".block-editor form");
    const {date, fromHour, toHour, allDay} = form.elements;
    const days = document.getElementById("days");
    const blocks = new Map();
    for (const row of document.querySelectorAll(".busy li")) {
        const key = row.dataset.date;
        blocks.set(key, (blocks.get(key) || 0) + Number(row.dataset.hours));
    }
    const asMonth = value => new Date(value.slice(0,7) + "-01T00:00:00Z");
    let month = asMonth(date.value);
    const iso = day => day.toISOString().slice(0,10);
    function render() {
        const title = month.toLocaleDateString("en-US",{month:"long",year:"numeric",timeZone:"UTC"});
        document.getElementById("month-name").textContent = title;
        document.getElementById("prev").disabled = month <= asMonth(date.min);
        document.getElementById("next").disabled = month >= asMonth(date.max);
        days.replaceChildren();
        const cursor = new Date(month);
        while (cursor.getUTCMonth() === month.getUTCMonth()) {
            const key = iso(cursor);
            const button = document.createElement("button");
            button.type = "button";
            button.textContent = cursor.getUTCDate();
            if (!days.childElementCount) button.style.gridColumnStart = cursor.getUTCDay() + 1;
            button.disabled = key < date.min;
            button.dataset.day = key;
            const hours = blocks.get(key);
            if (hours) button.className = hours === 24 ? "full" : "partial";
            if (key === date.min) button.setAttribute("aria-current","date");
            button.setAttribute("aria-pressed",String(key === date.value));
            button.setAttribute("aria-label",cursor.toLocaleDateString("en-US",{dateStyle:"full",timeZone:"UTC"}) +
                (hours ? ", " + hours + (hours === 1 ? " hour blocked" : " hours blocked") : ""));
            days.append(button);
            cursor.setUTCDate(cursor.getUTCDate()+1);
        }
    }
    function choose(key) {
        date.value = key;
        month = asMonth(key);
        render();
    }
    days.onclick = e => {
        if (!e.target.dataset.day) return;
        choose(e.target.dataset.day);
        days.querySelector('[aria-pressed=true]').focus({preventScroll:true});
    };
    document.getElementById("prev").onclick = () => { month.setUTCMonth(month.getUTCMonth()-1); render(); };
    document.getElementById("next").onclick = () => { month.setUTCMonth(month.getUTCMonth()+1); render(); };
    document.getElementById("today").onclick = () => choose(date.min);
    date.onchange = () => { if (date.value && date.validity.valid) choose(date.value); };
    function updateTime() {
        fromHour.disabled = toHour.disabled = allDay.checked;
        const start = Number(fromHour.value);
        for (const option of toHour.options) option.disabled = Number(option.value) <= start;
        if (Number(toHour.value) <= start) toHour.value = String(start + 1);
        const hours = Number(toHour.value) - start;
        document.getElementById("duration").value = allDay.checked ? "Full day" : hours + (hours === 1 ? " hour" : " hours");
    }
    form.addEventListener("change", updateTime);
    render();
    updateTime();
    document.querySelector(".month").hidden = false;
})();
