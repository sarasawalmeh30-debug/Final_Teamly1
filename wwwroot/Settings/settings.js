(() => {
    const views = {
        home: document.getElementById("settingsHome"),
        password: document.getElementById("passwordView"),
        email: document.getElementById("emailView"),
        terms: document.getElementById("termsView"),
        privacy: document.getElementById("privacyView")
    };
    const params = new URLSearchParams(location.search);
    const policy = params.get("view");
    if (["terms", "privacy"].includes(policy) && (!params.has("role") || params.get("from") === "register")) {
        document.body.classList.add("public-policy");
        views.home.hidden = true;
        views[policy].hidden = false;
        document.title = views[policy].querySelector("h2").textContent + " | TEAMLY";
        return;
    }
    const alertBox = document.getElementById("settingsAlert");
    const form = document.getElementById("passwordForm");
    const emailForm = document.getElementById("emailForm");
    const emailInput = document.getElementById("newEmail");
    const emailError = document.getElementById("emailError");
    const fields = {
        current: document.getElementById("currentPassword"),
        next: document.getElementById("newPassword"),
        confirm: document.getElementById("confirmPassword")
    };
    const errorNodes = {
        current: document.getElementById("currentPasswordError"),
        next: document.getElementById("newPasswordError"),
        confirm: document.getElementById("confirmPasswordError")
    };

    const workspaceBack = document.getElementById("workspaceBack");
    const destinations = {
        client: "/Client/AiChat/Index",
        provider: "/Provider/Dashboard/Index",
        admin: "/Admin/Dashboard/Index"
    };
    function setBackLink(role) {
        if (params.get("from") === "register") {
            workspaceBack.href = "/Client/Account/Register";
        } else if (params.get("from") === "provider-register") {
            workspaceBack.href = "/Provider/Registration/Index";
        } else {
            workspaceBack.href = destinations[role] || "/";
            if (!document.referrer) return;
            const previous = new URL(document.referrer);
            if (previous.origin !== location.origin) return;
            const path = previous.pathname.toLowerCase();
            const inWorkspace = role === "provider"
                ? /^\/(provider\/(dashboard|requests|terms|calendar|profile|notifications|subscription)|company\/team|bookings)\/index\/?$/.test(path)
                    || (path === "/client/conversation/index" && previous.searchParams.get("role") === "provider")
                : role === "client" && /^\/client\/(aichat|marketplace|tracking|contracttracking|deliverytracking|payment|reviews|notifications|conversation|paymenthistory|profile)\/index\/?$/.test(path);
            if (inWorkspace) workspaceBack.href = previous.href;
        }
    }
    setBackLink(params.get("role"));
    let currentEmail = "";
    window.TEAMLY.me().then(user => {
        currentEmail = user.email || "";
        emailInput.value = currentEmail;
        const roles = user.roles || [];
        if (roles.includes("Admin")) setBackLink("admin");
        else if (roles.some(r => r === "IndividualProvider" || r === "CompanyProvider")) setBackLink("provider");
        else if (roles.includes("Client")) setBackLink("client");
    }).catch(() => { alertBox.textContent = "Sign in to update account settings."; alertBox.hidden = false; });

    function showView(name) {
        Object.entries(views).forEach(([key, node]) => { node.hidden = key !== name; });
        alertBox.hidden = true;
        if (name === "email") {
            emailInput.value = currentEmail;
            emailError.textContent = "";
            emailInput.removeAttribute("aria-invalid");
        }
        const target = name === "home" ? document.getElementById("settingsOptionsTitle") : views[name].querySelector("h2");
        if (target) {
            target.setAttribute("tabindex", "-1");
            target.focus({ preventScroll: true });
        }
    }

    function navigateToView(name) {
        if (!views[name]) return;
        const nextUrl = new URL(window.location.href);
        if (name === "home") nextUrl.searchParams.delete("view");
        else nextUrl.searchParams.set("view", name);
        if (name === "home" && history.state?.fromSettingsHome) {
            history.back();
            return;
        }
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
        const viewFromUrl = new URLSearchParams(window.location.search).get("view");
        showView(viewFromUrl && views[viewFromUrl] ? viewFromUrl : "home");
    });
    const requestedView = new URLSearchParams(window.location.search).get("view");
    if (requestedView && views[requestedView]) showView(requestedView);
    function setError(key, message) {
        errorNodes[key].textContent = message;
        fields[key].setAttribute("aria-invalid", message ? "true" : "false");
    }
    function clearErrors() { Object.keys(errorNodes).forEach(key => setError(key, "")); }

    form.addEventListener("submit", async event => {
        event.preventDefault();
        clearErrors();
        let valid = true;
        if (!fields.current.value) { setError("current", "Enter your current password."); valid = false; }
        if (!fields.next.value) { setError("next", "Enter a new password."); valid = false; }
        else if (fields.next.value.length < 8) { setError("next", "Use at least 8 characters."); valid = false; }
        if (!fields.confirm.value) { setError("confirm", "Confirm your new password."); valid = false; }
        else if (fields.confirm.value !== fields.next.value) { setError("confirm", "The passwords do not match."); valid = false; }
        if (fields.current.value && fields.next.value && fields.current.value === fields.next.value) {
            setError("next", "Choose a password different from your current one."); valid = false;
        }
        if (!valid) {
            const firstInvalid = form.querySelector('[aria-invalid="true"]');
            if (firstInvalid) firstInvalid.focus();
            return;
        }

        try {
            await window.TEAMLY.request("/api/auth/change-password", { method: "POST", body: {
                currentPassword: fields.current.value, newPassword: fields.next.value
            } });
            form.reset(); clearErrors();
            alertBox.textContent = "Your password was changed securely.";
            alertBox.hidden = false; alertBox.focus();
        } catch (error) {
            setError("current", error.message || "The password could not be changed.");
            fields.current.focus();
        }
    });

    document.getElementById("cancelPassword").addEventListener("click", () => {
        form.reset();
        clearErrors();
        navigateToView("home");
    });

    emailForm.addEventListener("submit", event => {
        event.preventDefault();
        const nextEmail = emailInput.value.trim().toLowerCase();
        emailError.textContent = "";
        emailInput.removeAttribute("aria-invalid");
        alertBox.hidden = true;

        if (!emailInput.validity.valid || !nextEmail) {
            emailError.textContent = "Enter a valid email address.";
            emailInput.setAttribute("aria-invalid", "true");
            emailInput.focus();
            return;
        }
        if (nextEmail === currentEmail.toLowerCase()) {
            emailError.textContent = "This is already your current email address.";
            emailInput.setAttribute("aria-invalid", "true");
            emailInput.focus();
            return;
        }

        emailError.textContent = "Email changes require a verification flow, which is not configured yet. No change was made.";
        emailInput.setAttribute("aria-invalid", "true"); emailInput.focus();
    });

    document.getElementById("cancelEmail").addEventListener("click", () => {
        emailForm.reset();
        emailError.textContent = "";
        emailInput.removeAttribute("aria-invalid");
        navigateToView("home");
    });
})();
