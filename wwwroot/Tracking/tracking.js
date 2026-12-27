// The server renders the request. This runs the provider picker and shows new answers without a manual refresh.
(() => {
    "use strict";
    const picker = () => document.getElementById("requestPicker");
    document.addEventListener("click", event => {
        if (!picker().contains(event.target)) picker().open = false;
    });
    document.addEventListener("keydown", event => {
        if (event.key !== "Escape" || !picker().open) return;
        picker().open = false;
        picker().querySelector("summary").focus();
    });
    document.addEventListener("focusout", event => {
        if (event.relatedTarget && picker().contains(event.target) && !picker().contains(event.relatedTarget)) picker().open = false;
    });
    window.setInterval(() => {
        if (!document.hidden && !picker().open && !document.querySelector("form[data-sending]"))
            window.TeamlyPage.refresh("#tracking").catch(console.error);
    }, 60000);
})();
