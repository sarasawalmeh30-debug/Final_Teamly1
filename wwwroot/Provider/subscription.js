(() => {
    "use strict";

    const planNames = { free: "Free", professional: "Professional", business: "Business" };
    const feedback = document.getElementById("subscription-feedback");
    const onboarding = new URLSearchParams(window.location.search).get("onboarding") === "1";
    const portfolioUploadFailed = new URLSearchParams(window.location.search).get("portfolioUpload") === "failed";
    let currentPlan = null;
    let membership = null;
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
            const canRenew = isCurrent && Boolean(membership?.canRenew);
            // A paid plan runs to its end date, so nobody loses time already paid for.
            const lower = Boolean(membership?.endsAt) && !isCurrent && (plan === "free" || currentPlan === "business");
            button.disabled = busy || lower || (isCurrent && plan !== "free" && !canRenew);
            button.textContent = canRenew ? "Renew for one month"
                : lower ? "Available when your plan ends"
                : isCurrent ? (plan === "free" ? "Open Provider Dashboard" : "Current plan")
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
        if (currentPlan === plan && plan === "free") {
            window.location.assign("/Provider/Dashboard/Index");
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
            const [provider, plan] = await Promise.all([
                window.TEAMLY.request("/api/providers/me"),
                window.TEAMLY.request("/api/subscriptions/current")
            ]);
            if (!provider) throw new Error("Provider profile not found.");
            const isCompany = provider.providerType === "Company";
            paintPrices(isCompany);
            membership = plan;
            currentPlan = plan.chosen ? plan.plan.toLowerCase() : null;
            const usage = document.getElementById("free-request-count");
            const detail = document.getElementById("free-request-explanation");
            if (!plan.chosen) {
                usage.textContent = "Select a membership plan for your provider account.";
                detail.textContent = "Choose a plan to finish registration and open your provider workspace.";
            } else {
                usage.textContent = plan.limit == null ? "Unlimited accepted requests"
                    : plan.used >= plan.limit ? "You reached your plan limit for this month."
                    : `${plan.used} of ${plan.limit} accepted requests used this month`;
                detail.textContent = plan.endsAt
                    ? `Your ${plan.plan} plan ends on ${new Date(plan.endsAt).toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric", timeZone: "Asia/Amman" })}. After that your account returns to Free.`
                    : "Your monthly count starts again on the first day of each month.";
            }
            document.getElementById("current-plan-label").hidden = false;
            updateButtons();
        } catch (error) {
            showFeedback(error.message || "Sign in with your provider account to choose a plan.", true);
            document.querySelectorAll("[data-select-plan]").forEach(button => { button.disabled = true; });
        }
    }

    initialize();
})();
