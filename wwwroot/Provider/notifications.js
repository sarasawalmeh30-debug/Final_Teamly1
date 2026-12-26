// The server renders the notifications. This marks one as read when it is opened and shows new ones.
(() => {
    "use strict";
    const error = () => document.getElementById("notifications-error");
    const changed = () => window.dispatchEvent(new CustomEvent("teamly:notifications-changed"));
    let saving = 0;

    async function markRead(dialog) {
        const form = dialog.querySelector("[data-read]");
        if (!form) return;
        saving++;
        try {
            await window.TEAMLY.request(form.getAttribute("action"), { method: "POST", body: new FormData(form), headers: { Accept: "application/json" } });
            form.remove();
            const row = document.querySelector(`[data-open-dialog="${dialog.id}"]`).closest("tr");
            row.classList.remove("unread");
            for (const status of [row.querySelector(".notice-status"), dialog.querySelector(".notice-status")]) {
                status.classList.add("read");
                status.textContent = "Read";
            }
            error().hidden = true;
            changed();
        } catch (reason) {
            error().textContent = reason.message || "Could not mark notifications as read.";
            error().hidden = false;
        } finally { saving--; }
    }
    async function update() {
        if (document.hidden || saving || document.querySelector("dialog[open], form[data-sending]")) return;
        if (await window.TeamlyPage.refresh("#notices").catch(() => false)) changed();
    }
    document.addEventListener("click", event => {
        const opener = event.target.closest("[data-open-dialog]");
        if (opener) markRead(document.getElementById(opener.dataset.openDialog));
    });
    // The counts catch up as soon as the last opened notification is closed.
    document.addEventListener("close", () => setTimeout(update, 0), true);
    window.setInterval(update, 15000);
})();
