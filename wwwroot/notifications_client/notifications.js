// The server renders the notifications. This shows new ones without a manual refresh.
(() => {
    async function update() {
        if (document.hidden || document.querySelector("dialog[open]") || document.querySelector("form[data-sending]")) return;
        if (await window.TeamlyPage.refresh(".notifications-main").catch(() => false))
            window.dispatchEvent(new CustomEvent("teamly:notifications-changed"));
    }
    window.setInterval(update, 15000);
})();
