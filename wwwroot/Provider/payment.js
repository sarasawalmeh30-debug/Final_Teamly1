(() => {
    "use strict";

    const form = document.getElementById("payment-form");
    const feedback = document.getElementById("checkout-feedback");
    const onboarding = new URLSearchParams(window.location.search).get("onboarding") === "1";
    const cancelLink = document.querySelector(".cancel-link");
    const backLink = document.querySelector(".back-to-plans");
    if (onboarding) {
        if (cancelLink) cancelLink.href = "/Provider/Subscription/Index?onboarding=1";
        if (backLink) backLink.href = "/Provider/Subscription/Index?onboarding=1";
    }
    const submitButtons = [...form.querySelectorAll('button[type="submit"]')];

    if (onboarding) {
        document.body.classList.add("provider-onboarding");
    }

    const selectedPlan = new URLSearchParams(window.location.search).get("plan") || "professional";
    let plan = null;
    let subscriptionId = 0;
    submitButtons.forEach(button => { button.disabled = true; });

    function paintSelectedPlan() {
        const price = new Intl.NumberFormat(undefined, {
            style: "currency",
            currency: plan.currency,
            minimumFractionDigits: plan.price % 1 ? 2 : 0
        }).format(plan.price);
        document.getElementById("selected-plan-price").textContent = price;
        document.getElementById("summary-total").textContent = price;
        document.getElementById("summary-plan").textContent = plan.name;
        document.getElementById("selected-plan-title").textContent = plan.name;
        const billing = plan.billing === "month" ? "Monthly" : plan.billing;
        document.getElementById("selected-plan-billing").textContent = billing;
        document.getElementById("summary-billing").textContent = billing;
        const isCompany = window.TEAMLY_PROVIDER_ACCOUNT_TYPE === "company";
        const description = isCompany
            ? (selectedPlan === "business" ? "Maximum exposure and priority for your company team." : "More visibility and reach for your service team.")
            : (selectedPlan === "business" ? "For providers who want maximum exposure and priority tools." : "Designed for active providers who want more opportunities.");
        document.querySelector(".checkout-heading .eyebrow").textContent = isCompany ? "COMPANY MEMBERSHIP" : "PROVIDER MEMBERSHIP";
        if (isCompany) document.querySelector(".checkout-heading h1").textContent = "Complete Your Company Subscription";
        document.getElementById("selected-plan-description").textContent = description;
        document.getElementById("checkout-subtitle").textContent = `Review your ${plan.name} subscription before testing CliQ in JOD.`;
    }

    function getCurrentPlan(subscriptions) {
        const active = (subscriptions || []).find(item => String(item.status).toLowerCase() === "active");
        const name = String(active?.planName || "").trim().toLowerCase();
        return name.startsWith("professional") ? "professional" : name.startsWith("business") ? "business" : name === "free" ? "free" : null;
    }

    async function loadBillingContext() {
        try {
            const [provider, subscriptions] = await Promise.all([
                window.TEAMLY.request("/api/providers/me"),
                window.TEAMLY.request("/api/subscriptions")
            ]);
            subscriptionId = Math.max(0, ...subscriptions.map(item => item.id));
            const isCompany = String(provider?.providerType || "").toLowerCase() === "company";
            window.TEAMLY_PROVIDER_ACCOUNT_TYPE = isCompany ? "company" : "individual";
            window.TEAMLY_PROVIDER_PLANS = window.TEAMLY_PROVIDER_PLAN_OPTIONS[window.TEAMLY_PROVIDER_ACCOUNT_TYPE];
            plan = ["professional", "business"].includes(selectedPlan) ? window.TEAMLY_PROVIDER_PLANS[selectedPlan] : null;
            if (!plan) {
                feedback.textContent = "Choose a valid plan from the subscription page.";
                feedback.hidden = false;
                return;
            }
            paintSelectedPlan();
            if (getCurrentPlan(subscriptions) === selectedPlan) {
                feedback.textContent = `The ${plan.name} plan is already active on this provider account. No payment is needed.`;
                feedback.classList.add("is-info");
                feedback.hidden = false;
                return;
            }
            submitButtons.forEach(button => { button.disabled = false; });
        } catch (error) {
            feedback.textContent = error.message || "Provider billing details could not be loaded from the server.";
            feedback.hidden = false;
        }
    }
    loadBillingContext();

    form.addEventListener("submit", event => {
        event.preventDefault();
        const button = submitButtons[0];
        if (!plan || button.disabled) return;
        window.reviewCliqPayment({
            title: plan.name + " · One month",
            amount: plan.price,
            endpoint: "plans/" + selectedPlan,
            subscriptionId,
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