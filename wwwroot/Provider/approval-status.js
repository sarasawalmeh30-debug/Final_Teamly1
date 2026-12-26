(() => {
    const dialog = document.querySelector("dialog.approval-status");
    dialog.showModal();
    const edit = document.querySelector(".review-edit");
    edit.addEventListener("click", () => {
        const form = document.querySelector("#revision");
        form.hidden = !form.hidden;
        edit.setAttribute("aria-expanded", String(!form.hidden));
        if (!form.hidden) form.focus();
    });
    let checking = false;
    async function check() {
        if (document.hidden || checking) return;
        checking = true;
        try {
            const review = await TEAMLY.request("/Provider/Terms/Status");
            if (!review || String(review.id) !== dialog.dataset.provider) return stop();
            if (review.approvalStatus === "Pending Approval") return;
            stop();
            dialog.close();
            const summary = document.querySelector("#review-summary");
            const pill = summary.querySelector(".pill");
            pill.textContent = pill.dataset.state = review.approvalStatus;
            summary.querySelectorAll("details").forEach(item => item.hidden = true);
            const form = document.querySelector("#revision");
            edit.remove();
            summary.querySelector(".review-steps").remove();
            delete summary.dataset.waiting;
            const hint = summary.querySelector("#review-hint");
            if (["Rejected", "Changes Requested"].includes(review.approvalStatus)) {
                hint.remove();
                const note = summary.querySelector(".revision-note");
                note.hidden = false;
                note.querySelector("strong").textContent = review.approvalStatus === "Rejected" ? "Reason for rejection" : "Requested changes";
                note.querySelector("p").textContent = review.reviewReason;
                form.hidden = false;
                form.dataset.status = review.approvalStatus;
                form.querySelector("h2").textContent = "Edit application";
                form.querySelector("#submit-revision").textContent = "Resubmit for review";
            } else {
                form.hidden = true;
                const link = document.createElement("a");
                link.href = "/Provider/Terms/Index";
                link.textContent = "View application";
                hint.replaceChildren(link);
            }
        } catch {
            // Retry on the next check.
        } finally { checking = false; }
    }
    const timer = setInterval(check, 15000);
    function stop() {
        clearInterval(timer);
        document.removeEventListener("visibilitychange", check);
    }
    document.addEventListener("visibilitychange", check);
})();
