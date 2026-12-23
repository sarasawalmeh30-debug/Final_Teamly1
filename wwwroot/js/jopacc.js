window.reviewCliqPayment = function ({ title, amount, endpoint, subscriptionId, onComplete }) {
    const dialog = document.createElement("dialog");
    dialog.className = "cliq-review";
    dialog.setAttribute("aria-labelledby", "cliq-title");
    dialog.innerHTML = `
        <header><span><i class="fa fa-bank" aria-hidden="true"></i> JoPACC · CliQ</span><small>Sandbox</small></header>
        <section>
            <h2 id="cliq-title">Review payment</h2>
            <p class="cliq-name" dir="auto"></p>
            <strong class="cliq-amount"></strong>
            <p class="cliq-note">This is a test payment. No money will leave your account.</p>
            <p role="status"></p>
            <button type="button" class="cliq-confirm">Confirm test payment</button>
            <button type="button" class="cliq-cancel">Cancel</button>
        </section>`;
    const confirm = dialog.querySelector(".cliq-confirm");
    const cancel = dialog.querySelector(".cliq-cancel");
    const status = dialog.querySelector("[role=status]");
    const heading = dialog.querySelector("h2");
    dialog.querySelector(".cliq-name").textContent = title;
    dialog.querySelector(".cliq-amount").textContent = amount.toFixed(2) + " JOD";
    dialog.addEventListener("cancel", event => {
        if (confirm.disabled) event.preventDefault();
    });
    dialog.addEventListener("close", () => dialog.remove());
    cancel.onclick = () => dialog.close();
    confirm.onclick = async () => {
        confirm.disabled = cancel.disabled = true;
        confirm.textContent = "Checking with JoPACC…";
        status.textContent = "";
        try {
            const result = await window.TEAMLY.request("/api/payments/jopacc/" + endpoint, {
                method: "POST", body: { amount, subscriptionId }
            });
            if (result.status === "SimulatedCompleted") {
                dialog.classList.add("cliq-success");
                heading.textContent = "Test payment complete";
                status.textContent = "Reference · " + result.reference;
                cancel.hidden = true;
                confirm.textContent = subscriptionId === undefined ? "View payment history" : "Open dashboard";
                confirm.onclick = () => window.location.assign(subscriptionId === undefined
                    ? "/Client/PaymentHistory/Index" : "/Provider/Dashboard/Index");
                onComplete();
            } else {
                status.textContent = "Awaiting confirmation from JoPACC.";
                confirm.textContent = "Check status";
            }
        } catch (error) {
            status.textContent = error.message;
            confirm.textContent = "Retry";
        } finally {
            confirm.disabled = cancel.disabled = false;
        }
    };
    document.body.append(dialog);
    dialog.showModal();
};
