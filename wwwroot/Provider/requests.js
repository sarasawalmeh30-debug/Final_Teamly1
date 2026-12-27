// The server renders the requests and saves the answers. This switches tabs, searches and opens the rejection box.
(() => {
    "use strict";
    const tabs = [...document.querySelectorAll(".request-tab")];
    const rows = [...document.querySelectorAll("#request-list tbody tr")];
    const search = document.getElementById("inbox-search");
    const empty = document.getElementById("empty-state");
    const list = document.querySelector("#request-list table");

    function show() {
        const tab = tabs.find(item => item.classList.contains("is-active")).dataset.tab;
        const words = search.value.trim().toLowerCase();
        let shown = 0;
        for (const row of rows) {
            row.hidden = row.dataset.tab !== tab || !row.dataset.search.includes(words);
            if (!row.hidden) shown++;
        }
        list.hidden = !shown;
        empty.hidden = shown > 0;
        empty.querySelector("h3").textContent = words ? "No matching requests" : "No requests here yet";
        empty.querySelector("p").hidden = Boolean(words);
    }
    function activate(tab) {
        for (const item of tabs) {
            item.classList.toggle("is-active", item === tab);
            item.setAttribute("aria-selected", String(item === tab));
        }
        document.getElementById("list-title").textContent = tab.dataset.title;
        document.getElementById("requests-panel").setAttribute("aria-labelledby", tab.id);
        search.value = "";
        show();
    }
    search.addEventListener("input", show);
    tabs.forEach((tab, index) => {
        tab.addEventListener("click", () => activate(tab));
        tab.addEventListener("keydown", event => {
            const next = { Home: 0, End: tabs.length - 1, ArrowRight: (index + 1) % tabs.length, ArrowLeft: (index - 1 + tabs.length) % tabs.length }[event.key];
            if (next === undefined) return;
            event.preventDefault();
            tabs[next].focus();
            activate(tabs[next]);
        });
    });

    for (const dialog of document.querySelectorAll(".request-detail:not(.checkin-dialog)")) {
        const form = dialog.querySelector(".reject-form");
        // The address can point at one request. Closing it shows the plain list again on refresh.
        dialog.addEventListener("close", () => {
            const url = new URL(location.href);
            if (!url.searchParams.has("requestId")) return;
            url.searchParams.delete("requestId");
            history.replaceState(history.state, "", url);
        });
        if (!form) continue;
        const reason = form.querySelector("textarea");
        const error = form.querySelector(".reject-error");
        const ask = open => {
            form.hidden = !open;
            dialog.querySelector("footer").hidden = open;
            dialog.querySelector(".decision-error").hidden = open;
            (open ? reason : dialog.querySelector("[data-reject-open]")).focus();
        };
        dialog.querySelector("[data-reject-open]").addEventListener("click", () => ask(true));
        dialog.querySelector("[data-reject-back]").addEventListener("click", () => ask(false));
        const count = () => { form.querySelector(".reject-count").textContent = reason.value.length + " / 300"; };
        reason.addEventListener("input", () => { reason.removeAttribute("aria-invalid"); error.textContent = ""; count(); });
        form.addEventListener("submit", event => {
            if (reason.value.trim()) return;
            event.preventDefault();
            reason.value = "";
            reason.setAttribute("aria-invalid", "true");
            error.textContent = "Write the reason before rejecting this request.";
            count();
            reason.focus();
        });
    }

    // Each choice opens the same popup, and the server sends it to the TEAMLY team.
    const checkin = document.getElementById("checkin-dialog");
    const form = checkin.querySelector("form");
    const note = form.elements.Message;
    const problem = form.querySelector(".reject-error");
    document.querySelectorAll(".feedback-option").forEach(button => button.addEventListener("click", () => {
        form.elements.Mood.value = button.dataset.feedback;
        checkin.querySelector("header strong").textContent = button.querySelector("strong").textContent;
        note.placeholder = button.dataset.feedback === "going-well" ? "Anything you'd like to add? (optional)" : "What happened, and what do you need?";
        problem.textContent = "";
        note.removeAttribute("aria-invalid");
        checkin.showModal();
        note.focus();
    }));
    note.addEventListener("input", () => { problem.textContent = ""; note.removeAttribute("aria-invalid"); });
    form.addEventListener("submit", event => {
        if (form.elements.Mood.value === "going-well" || note.value.trim()) return;
        event.preventDefault();
        problem.textContent = "Write what happened so we can help.";
        note.setAttribute("aria-invalid", "true");
        note.focus();
    });
})();
