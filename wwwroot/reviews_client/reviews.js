// The server renders the list and its popups. This runs the project filter and the "more" menus.
(() => {
    "use strict";
    const project = document.getElementById("review-project");
    // The pressed tab stays on when the project changes.
    project.onchange = () => project.form.requestSubmit(document.querySelector('.review-tabs [aria-pressed="true"]'));

    document.querySelectorAll(".review-links").forEach(links => links.addEventListener("toggle", () => {
        if (!links.matches(":popover-open")) return;
        const box = document.querySelector(`[popovertarget="${links.id}"]`).getBoundingClientRect();
        links.style.left = Math.max(4, box.right - links.offsetWidth) + "px";
        links.style.top = (box.bottom + links.offsetHeight < innerHeight ? box.bottom : box.top - links.offsetHeight) + "px";
    }));
})();
