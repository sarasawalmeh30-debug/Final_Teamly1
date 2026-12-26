// The server renders the team and saves every change. This fills the task popup and shows new replies.
(() => {
    "use strict";
    const dialog = document.getElementById("direct-task");
    const form = dialog.querySelector("form");
    document.getElementById("employee-list").addEventListener("click", event => {
        const button = event.target.closest("[data-task-email]");
        if (!button) return;
        for (const field of ["Project", "Note"]) form.elements[field].value = "";
        form.elements.Id.value = button.dataset.taskEmail;
        form.elements.Role.value = button.dataset.position;
        form.querySelector("[data-recipient]").textContent = button.dataset.name + " · " + button.dataset.email;
        form.querySelector("[role=status]").textContent = "";
        dialog.showModal();
    });
    form.addEventListener("submit", () => { form.querySelector("[role=status]").textContent = "Sending…"; });

    const feedback = document.getElementById("team-feedback");
    document.querySelectorAll("[data-assign]").forEach(form => form.addEventListener("submit", event => {
        if (form.querySelector("input[type=checkbox]:checked")) return;
        event.preventDefault();
        feedback.textContent = "Select at least one employee for this request.";
        feedback.classList.add("is-error");
        feedback.hidden = false;
        feedback.scrollIntoView({ block: "center" });
    }));

    const focus = document.querySelector("main").dataset.focus;
    if (focus && feedback.hidden) document.getElementById("request-" + focus)?.scrollIntoView({ behavior: "smooth", block: "center" });

    // Only the replies are refreshed, so nothing typed on the page is lost.
    const update = () => { if (!document.hidden) window.TeamlyPage.refresh("#task-replies").catch(console.error); };
    window.setInterval(update, 30000);
    document.addEventListener("visibilitychange", update);
})();
