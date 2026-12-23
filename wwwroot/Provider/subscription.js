(() => {
    "use strict";

    const planNames = { free: "Free", professional: "Professional", business: "Business" };
    const feedback = document.getElementById("subscription-feedback");
    const onboarding = new URLSearchParams(window.location.search).get("onboarding") === "1";
    const portfolioUploadFailed = new URLSearchParams(window.location.search).get("portfolioUpload") === "failed";
    let currentPlan = null;
    let busy = false;

    if (onboarding) document.body.classList.add("provider-onboarding");

    function showFeedback(message, isError = false) {
        feedback.textContent = message;
        feedback.classList.toggle("is-error", isError);
        feedback.hidden = false;
    }

    if (portfolioUploadFailed) {
        showFeedback("Your account is ready, but the registration photos or video did not finish uploading. Open My Profile → Edit profile to upload them again. Images can be up to 10 MB each; videos up to 50 MB.", true);
    }

    function paintPrices(isCompany) {
        window.TEAMLY_PROVIDER_ACCOUNT_TYPE = isCompany ? "company" : "individual";
        window.TEAMLY_PROVIDER_PLANS = window.TEAMLY_PROVIDER_PLAN_OPTIONS[window.TEAMLY_PROVIDER_ACCOUNT_TYPE];
        document.querySelectorAll("[data-plan-price]").forEach(element => {
            const plan = window.TEAMLY_PROVIDER_PLANS[element.dataset.planPrice];
            element.textContent = new Intl.NumberFormat(undefined, {
                style: "currency", currency: plan.currency,
                minimumFractionDigits: plan.price % 1 ? 2 : 0
            }).format(plan.price);
        });
        if (isCompany) {
            document.querySelector(".subscription-eyebrow").textContent = "COMPANY MEMBERSHIP";
            document.querySelector(".subscription-heading h1").textContent = "Plans for your company team";
            document.querySelector(".plan-card[data-plan-card='professional'] .plan-description").textContent = "More visibility and reach for your service team.";
            document.querySelector(".plan-card[data-plan-card='business'] .plan-description").textContent = "Maximum exposure and priority for your company.";
        }
    }

    function updateButtons() {
        document.querySelectorAll("[data-select-plan]").forEach(button => {
            const plan = button.dataset.selectPlan;
            const isCurrent = currentPlan === plan;
            button.disabled = busy || (isCurrent && plan !== "free");
            button.textContent = isCurrent
                ? (plan === "free" ? "Open Provider Dashboard" : "Current plan")
                : `Choose ${planNames[plan]}`;
            button.setAttribute("aria-pressed", String(isCurrent));
            button.closest(".plan-card").classList.toggle("is-current-plan", isCurrent);
        });
        document.getElementById("current-plan-label").textContent = currentPlan
            ? `Current plan: ${planNames[currentPlan]}` : "Choose a plan to continue";
        const badge = currentPlan && document.querySelector(`[data-current-badge="${currentPlan}"]`);
        if (badge) badge.hidden = false;
    }

    async function choosePlan(plan, button) {
        if (busy || !planNames[plan]) return;
        if (currentPlan === plan) {
            if (plan === "free") window.location.assign("/Provider/Dashboard/Index");
            return;
        }
        if (plan !== "free") {
            const onboardingQuery = onboarding ? "&onboarding=1" : "";
            window.location.assign(`/Provider/Payment/Index?plan=${encodeURIComponent(plan)}${onboardingQuery}`);
            return;
        }
        busy = true;
        updateButtons();
        showFeedback("Saving your plan…");
        try {
            await window.TEAMLY.request("/api/subscriptions", { method: "POST", body: { plan } });
            currentPlan = plan;
            busy = false;
            updateButtons();
            showFeedback(`${planNames[plan]} plan saved. Opening your provider dashboard…`);
            window.location.assign("/Provider/Dashboard/Index");
        } catch (error) {
            busy = false;
            updateButtons();
            showFeedback(error.message || "Could not save your plan. Please try again.", true);
            button.focus();
        }
    }

    document.querySelectorAll("[data-select-plan]").forEach(button => {
        button.addEventListener("click", () => choosePlan(button.dataset.selectPlan, button));
    });

    async function initialize() {
        try {
            const [provider, subscriptions] = await Promise.all([
                window.TEAMLY.request("/api/providers/me"),
                window.TEAMLY.request("/api/subscriptions")
            ]);
            if (!provider) throw new Error("Provider profile not found.");
            const isCompany = provider.providerType === "Company";
            paintPrices(isCompany);
            const active = (subscriptions || []).find(item => item.status === "Active");
            currentPlan = active ? String(active.planName).toLowerCase() : null;
            document.getElementById("free-request-count").textContent = "Select a membership plan for your provider account.";
            document.getElementById("free-request-explanation").textContent = "Choose a plan to finish registration and open your provider workspace.";
            updateButtons();
        } catch (error) {
            showFeedback(error.message || "Sign in with your provider account to choose a plan.", true);
            document.querySelectorAll("[data-select-plan]").forEach(button => { button.disabled = true; });
        }
    }

    initialize();
})();
