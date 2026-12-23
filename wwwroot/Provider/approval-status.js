(() => {
    const dialog = document.querySelector("dialog.approval-status");
    dialog.showModal();
    let checking = false;
    async function check() {
        if (document.hidden || checking) return;
        checking = true;
        try {
            const review = await TEAMLY.request("/api/terms/review-status");
            if (!review || String(review.id) !== dialog.dataset.provider) return stop();
            if (review.approvalStatus === "Pending Approval") return;
            stop();
            dialog.close();
            const summary = document.querySelector("#review-summary");
            summary.querySelector(".pill").textContent = review.approvalStatus;
            summary.querySelectorAll("details").forEach(item => item.hidden = true);
            const form = document.querySelector("#revision");
            const hint = summary.querySelector("#review-hint");
            if (["Rejected", "Changes Requested"].includes(review.approvalStatus)) {
                hint.remove();
                const note = summary.querySelector(".revision-note");
                note.hidden = false;
                note.querySelector("strong").textContent = review.approvalStatus === "Rejected" ? "Reason for rejection" : "Requested changes";
                note.querySelector("p").textContent = review.reviewReason;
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
