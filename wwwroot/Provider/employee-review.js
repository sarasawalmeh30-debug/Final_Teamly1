(() => {
    "use strict";
    const token = new URLSearchParams(location.search).get("token") || "";
    const feedback = document.getElementById("review-feedback");
    const actions = document.getElementById("review-actions");
    const title = document.getElementById("review-title");
    function show(message, error = false) { feedback.textContent = message; feedback.hidden = false; feedback.classList.toggle("is-error", error); }
    const esc = value => String(value ?? "Not provided").replace(/[&<>"']/g, ch => ({ "&":"&amp;", "<":"&lt;", ">":"&gt;", '"':"&quot;", "'":"&#39;" })[ch]);
    async function load() {
        if (!token) { title.textContent = "Invitation link is missing"; show("Open the review button from the email invitation.", true); return; }
        try {
            const item = await window.TEAMLY.request(`/api/company/employee-review?token=${encodeURIComponent(token)}`);
            title.textContent = item.project;
            document.getElementById("review-intro").textContent = `Hello ${item.employee}. ${item.provider} invited you to review this client request.`;
            document.getElementById("review-details").innerHTML = [
                ["Client", item.client], ["Service", item.service], ["Location", item.location],
                ["Event date", item.eventDate ? new Date(item.eventDate).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true }) : "Not provided"],
                ["Requested time", item.scheduledFor ? new Date(item.scheduledFor).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true }) : "Not provided"],
                ["Budget", item.budget == null ? "Not specified" : `${item.budget} JOD`],
                ["Project details", item.description], ["Client message", item.message]
            ].map(([key, value]) => `<div><dt>${esc(key)}</dt><dd>${esc(value)}</dd></div>`).join("");
            document.getElementById("review-details").hidden = false;
            const note = document.getElementById("review-note");
            if (item.companyNote) { note.innerHTML = `<b>Note from your company:</b> ${esc(item.companyNote)}`; note.hidden = false; }
            document.getElementById("review-deadline").textContent = `Please respond by ${new Date(item.tokenExpiresAt).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true })}.`;
            if (item.status !== "Pending") show(`Your response has already been recorded: ${item.status}.`);
            else actions.hidden = false;
        } catch (error) { title.textContent = "Invitation unavailable"; show(error.message || "This invitation is invalid or has expired.", true); }
    }
    actions.addEventListener("click", async event => {
        const button = event.target.closest("[data-decision]"); if (!button) return;
        actions.querySelectorAll("button").forEach(item => { item.disabled = true; });
        try {
            const result = await window.TEAMLY.request("/api/company/employee-review", { method: "POST", body: { token, accept: button.dataset.decision === "true" } });
            actions.hidden = true;
            show(result.allApproved ? "Your approval is saved. Everyone on the selected team has approved; the company owner has been notified." : `Your response is saved as ${result.status}. The company owner has been notified.`);
        } catch (error) { show(error.message || "Could not save your response.", true); actions.querySelectorAll("button").forEach(item => { item.disabled = false; }); }
    });
    load();
})();
