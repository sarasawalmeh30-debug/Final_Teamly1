// The server chooses the first section and changes the password. This moves between sections without a reload.
(() => {
    // Opens or closes every section of a policy at once.
    document.querySelectorAll("[data-policy-toggle]").forEach(button => {
        const sections = [...button.parentElement.querySelectorAll("details")];
        const label = () => { button.textContent = sections.every(section => section.open) ? "Hide all" : "Show all"; };
        button.addEventListener("click", () => {
            const open = !sections.every(section => section.open);
            sections.forEach(section => { section.open = open; });
        });
        sections.forEach(section => section.addEventListener("toggle", label));
    });

    if (document.body.classList.contains("public-policy")) return;
    const views = {
        home: document.getElementById("settingsHome"),
        password: document.getElementById("passwordView"),
        email: document.getElementById("emailView"),
        terms: document.getElementById("termsView"),
        privacy: document.getElementById("privacyView")
    };
    const params = new URLSearchParams(location.search);
    const alertBox = document.getElementById("settingsAlert");
    const passwordForm = document.getElementById("passwordForm");
    const emailForm = document.getElementById("emailForm");
    const emailInput = document.getElementById("newEmail");
    const emailError = document.getElementById("emailError");
    const currentEmail = emailInput.defaultValue;

    const role = document.body.dataset.role;
    const workspaceBack = document.getElementById("workspaceBack");
    if (params.get("from") === "register") workspaceBack.href = "/Client/Account/Register";
    else if (params.get("from") === "provider-register") workspaceBack.href = "/Provider/Registration/Index";
    else {
        workspaceBack.href = { client: "/Client/AiChat/Index", provider: "/Provider/Dashboard/Index", admin: "/Admin/Dashboard/Index" }[role] || "/";
        const previous = document.referrer ? new URL(document.referrer) : null;
        if (previous?.origin === location.origin) {
            const path = previous.pathname.toLowerCase();
            const inWorkspace = role === "provider"
                ? /^\/(provider\/(dashboard|requests|terms|calendar|profile|notifications|subscription)|company\/team|bookings)\/index\/?$/.test(path)
                    || (path === "/client/conversation/index" && previous.searchParams.get("role") === "provider")
                : role === "client" && /^\/client\/(aichat|marketplace|tracking|contracttracking|deliverytracking|payment|reviews|notifications|conversation|paymenthistory|profile)\/index\/?$/.test(path);
            if (inWorkspace) workspaceBack.href = previous.href;
        }
    }

    function clearErrors(form) {
        form.querySelectorAll(".field-error").forEach(error => { error.textContent = ""; });
        form.querySelectorAll("[aria-invalid]").forEach(input => input.setAttribute("aria-invalid", "false"));
    }
    function showView(name) {
        Object.entries(views).forEach(([key, node]) => { node.hidden = key !== name; });
        alertBox.hidden = true;
        if (name === "email") { emailInput.value = currentEmail; clearErrors(emailForm); }
        const target = name === "home" ? document.getElementById("settingsOptionsTitle") : views[name].querySelector("h2");
        target?.setAttribute("tabindex", "-1");
        target?.focus({ preventScroll: true });
    }
    function navigateToView(name) {
        if (!views[name]) return;
        const nextUrl = new URL(window.location.href);
        if (name === "home") nextUrl.searchParams.delete("view");
        else nextUrl.searchParams.set("view", name);
        if (name === "home" && history.state?.fromSettingsHome) { history.back(); return; }
        if (name === "home") history.replaceState(null, "", nextUrl);
        else history.pushState({ fromSettingsHome: !views.home.hidden }, "", nextUrl);
        showView(name);
    }

    Object.entries(views).forEach(([name, view]) => {
        if (name === "home") return;
        const closeButton = document.createElement("button");
        closeButton.type = "button";
        closeButton.className = "settings-close";
        closeButton.setAttribute("aria-label", "Close section and return to settings");
        closeButton.title = "Back to Settings";
        closeButton.innerHTML = '<i class="fa fa-times" aria-hidden="true"></i>';
        closeButton.addEventListener("click", () => navigateToView("home"));
        view.prepend(closeButton);
    });
    document.querySelectorAll("[data-open-view]").forEach(button => button.addEventListener("click", () => navigateToView(button.dataset.openView)));
    document.querySelectorAll("[data-back]").forEach(button => button.addEventListener("click", () => navigateToView("home")));
    window.addEventListener("popstate", () => {
        const view = new URLSearchParams(window.location.search).get("view");
        showView(view && views[view] ? view : "home");
    });

    document.getElementById("cancelPassword").addEventListener("click", () => {
        passwordForm.reset(); clearErrors(passwordForm); navigateToView("home");
    });
    emailForm.addEventListener("submit", event => {
        event.preventDefault();
        const nextEmail = emailInput.value.trim().toLowerCase();
        alertBox.hidden = true;
        emailError.textContent = !emailInput.validity.valid || !nextEmail ? "Enter a valid email address."
            : nextEmail === currentEmail.toLowerCase() ? "This is already your current email address."
            : "Email changes require a verification flow, which is not configured yet. No change was made.";
        emailInput.setAttribute("aria-invalid", "true");
        emailInput.focus();
    });
    document.getElementById("cancelEmail").addEventListener("click", () => {
        emailForm.reset(); clearErrors(emailForm); navigateToView("home");
    });

    const invalid = passwordForm.querySelector('[aria-invalid="true"]');
    if (invalid) invalid.focus();
    else if (!alertBox.hidden) alertBox.focus();
})();
