// The server prepares the plan and its price. The JoPACC sandbox API runs the test payment.
(() => {
    "use strict";
    const form = document.getElementById("payment-form");
    const button = document.getElementById("pay-subscribe-button");
    const feedback = document.getElementById("checkout-feedback");
    form.addEventListener("submit", event => {
        event.preventDefault();
        if (button.disabled) return;
        window.reviewCliqPayment({
            title: form.dataset.title + " · One month",
            amount: Number(form.dataset.amount),
            endpoint: "plans/" + form.dataset.plan,
            subscriptionId: Number(form.dataset.subscription),
            onComplete() {
                button.disabled = true;
                button.textContent = "Plan activated";
                feedback.classList.add("is-info");
                feedback.textContent = "Test payment accepted. Your plan is active.";
                feedback.hidden = false;
            }
        });
    });
})();
