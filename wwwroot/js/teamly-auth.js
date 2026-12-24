(() => {
    "use strict";

    const safeReturnTargets = [
        "/Client/Marketplace/Index",
        "/Client/ProviderProfile/Index?resumeSelection=1",
        "/Client/Notifications/Index",
        "/Client/AiChat/Index", "/Admin/Dashboard/Index", "/Admin/Clients/Index",
        "/Admin/Providers/Index", "/Admin/Requests/Index", "/Admin/Projects/Index",
        "/Admin/Financial/Index", "/Admin/Notifications/Index", "/Admin/Services/Index",
        "/Provider/Dashboard/Index", "/Provider/Requests/Index", "/Provider/Profile/Index", "/Provider/Notifications/Index"
    ];

    const post = (path, body) => window.TEAMLY.request(path, { method: "POST", body });
    const showMessage = (node, text, isError = false) => {
        if (!node) return;
        node.textContent = text;
        node.dataset.state = isError ? "error" : "success";
    };

    const login = document.querySelector("#loginForm");
    if (login) login.addEventListener("submit", async event => {
        event.preventDefault(); event.stopImmediatePropagation();
        const message = document.querySelector("#loginMessage");
        const submit = login.querySelector('[type="submit"]');
        if (submit) submit.disabled = true;
        showMessage(message, "Signing in…");
        try {
            const result = await post("/api/auth/login", {
                email: login.querySelector("#email").value.trim(),
                password: login.querySelector("#password").value,
                rememberMe: !!login.querySelector("#rememberMe")?.checked
            });
            showMessage(message, "Signed in successfully.");
            if (result.nextPage) return location.assign(result.nextPage);
            const roles = result.roles || [];
            const destinations = {
                Admin: "/Admin/Dashboard/Index",
                IndividualProvider: "/Provider/Dashboard/Index",
                CompanyProvider: "/Provider/Dashboard/Index",
                Client: "/Client/AiChat/Index"
            };
            const requested = new URLSearchParams(location.search).get("returnTo") || "";
            // Return only to a local page that this account can open.
            const allowed = roles.includes("Admin") ? /^\/(admin|bookings)\//i
                : roles.includes("Client") ? /^\/(client\/(?!account\/)|bookings\/)/i
                : /^\/(provider|company|bookings)\/|^\/client\/(conversation|settings|meeting)\//i;
            const canReturn = allowed.test(requested) && !requested.includes("\\");
            const destination = canReturn ? requested : roles.includes("Admin")
                ? destinations.Admin
                : (safeReturnTargets.includes(requested) ? requested : (roles.map(role => destinations[role]).find(Boolean) || "/"));
            location.assign(destination);
        } catch (error) {
            showMessage(message, error.message || "Sign in failed. Check your email and password.", true);
            if (submit) submit.disabled = false;
        }
    }, true);

    const client = document.querySelector("#clientRegisterForm");
    if (client) {
        const fields = client.elements;
        const passwordRule = "Use at least 10 characters, including an uppercase letter, a lowercase letter, a number and a symbol.";
        const rules = {
            fullName: () => fields.fullName.value.trim().length >= 2 && fields.fullName.value.trim().length <= 120 ? "" : "Enter your full name (2–120 characters).",
            location: () => fields.location.value.trim() ? "" : "Enter your city and country.",
            email: () => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(fields.email.value.trim()) && fields.email.value.trim().length <= 256 ? "" : "Enter a valid email address.",
            confirmEmail: () => fields.confirmEmail.value.trim() && fields.confirmEmail.value.trim().toLowerCase() === fields.email.value.trim().toLowerCase() ? "" : "Re-enter the same email address.",
            password: () => {
                const value = fields.password.value;
                return value.length >= 10 && /[A-Z]/.test(value) && /[a-z]/.test(value) &&
                    /[0-9]/.test(value) && /[^A-Za-z0-9\s]/.test(value) ? "" : passwordRule;
            },
            confirmPassword: () => fields.confirmPassword.value && fields.confirmPassword.value === fields.password.value ? "" : "Re-enter the same password.",
            terms: () => fields.terms.checked ? "" : "Please agree to the Terms & Conditions and Privacy Policy."
        };
        const touched = new Set();
        function showField(name, message) {
            const field = fields.namedItem(name);
            document.getElementById(name + "Error").textContent = message;
            field.setAttribute("aria-invalid", String(Boolean(message)));
            field.classList.toggle("input-invalid", Boolean(message));
        }
        for (const name of Object.keys(rules)) {
            const field = fields.namedItem(name);
            field.setAttribute("aria-describedby", name + "Error");
            field.addEventListener("blur", () => {
                touched.add(name);
                showField(name, rules[name]());
            });
            field.addEventListener("input", () => {
                if (touched.has(name)) showField(name, rules[name]());
                const confirmation = { email: "confirmEmail", password: "confirmPassword" }[name];
                if (touched.has(confirmation)) showField(confirmation, rules[confirmation]());
            });
        }
        client.addEventListener("submit", async event => {
            event.preventDefault();
            const button = client.querySelector('[type="submit"]');
            if (button.disabled) return;
            const message = document.querySelector("#formMessage");
            showMessage(message, "");
            for (const name of Object.keys(rules)) {
                touched.add(name);
                showField(name, rules[name]());
            }
            const invalid = client.querySelector('[aria-invalid="true"]');
            if (invalid) { invalid.focus(); return; }
            button.disabled = true;
            showMessage(message, "Creating your account…");
            try {
                await post("/api/auth/register", { displayName: fields.fullName.value.trim(), email: fields.email.value.trim(),
                    password: fields.password.value, role: "Client", location: fields.location.value.trim() });
                const requested = new URLSearchParams(location.search).get("returnTo");
                location.assign(safeReturnTargets.includes(requested) ? requested : "/Client/AiChat/Index");
            } catch (error) {
                showMessage(message, "");
                const names = {displayname:"fullName", email:"email", location:"location", password:"password"};
                const errors = error.field ? { [error.field]: error.message } : error.errors || {};
                for (const [key, value] of Object.entries(errors)) {
                    const name = names[key.split(".").pop().toLowerCase()];
                    if (name) showField(name, Array.isArray(value) ? value.join(" ") : String(value));
                }
                const field = client.querySelector('[aria-invalid="true"]');
                if (field) field.focus();
                else showMessage(message, error.message, true);
                button.disabled = false;
            }
        });
    }
    async function uploadRegistrationMedia(form, companyMode) {
        const ids = companyMode ? ["companyPortfolioPhotos", "companyPortfolioVideo"] : ["photos", "videoFile"];
        const files = ids.flatMap(id => Array.from(form.querySelector(`#${id}`)?.files || []));
        if (!files.length) return;
        const payload = new FormData();
        files.forEach(file => payload.append("files", file, file.name));
        await window.TEAMLY.request("/api/providers/me/portfolio/upload", { method: "POST", body: payload });
    }

    function wireProviderRegistration(form, role, companyMode) {
        if (!form) return;
        const termsEditor = form.querySelector("[data-service-terms]") || document.createElement("div");
        if (!termsEditor.parentNode) form.querySelector('[type="submit"]').before(termsEditor);
        const script = document.createElement("script");
        script.src = "/js/terms.js?v=registration-4";
        script.onload = () => window.setupTerms(form, termsEditor, companyMode);
        document.head.append(script);
        form.addEventListener("submit", async event => {
            event.preventDefault(); event.stopImmediatePropagation();
            const value = id => form.querySelector(`#${id}`)?.value?.trim() || "";
            const name = value(companyMode ? "companyName" : "fullName");
            const email = value(companyMode ? "companyEmail" : "email");
            const password = value(companyMode ? "companyPassword" : "password");
            const confirm = value(companyMode ? "companyConfirmPassword" : "confirmPassword");
            const locationValue = value(companyMode ? "companyLocation" : "providerLocation");
            const phoneNumber = value(companyMode ? "companyPhone" : "providerPhone");
            const services = companyMode
                ? [...form.querySelectorAll('[name="companyServices"]:checked')].map(input => input.value)
                : [value("service")].filter(Boolean);
            const startingPrice = value(companyMode ? "companyStartingPrice" : "startingPrice");
            const message = form.querySelector(companyMode ? "#companyFormMessage" : "#formMessage");
            const submit = form.querySelector('[type="submit"]');
            if (companyMode) {
                const phoneDigits = phoneNumber.replace(/\D/g, "");
                const selectedPhotos = Array.from(form.querySelector("#companyPortfolioPhotos")?.files || []);
                const selectedVideo = form.querySelector("#companyPortfolioVideo")?.files?.[0];
                const passwordIsStrong = password.length >= 8 && /[a-z]/.test(password) && /[A-Z]/.test(password)
                    && /\d/.test(password) && /[^A-Za-z0-9]/.test(password);
                const serviceText = services.join(", ");
                const inlineErrors = [
                    { valid: name.length >= 2 && name.length <= 120, control: "companyName", error: "companyNameError", text: "Enter a company name between 2 and 120 characters." },
                    { valid: value("companyRepresentative").length >= 2, control: "companyRepresentative", error: "companyRepresentativeError", text: "Enter the authorized representative's name." },
                    { valid: /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email), control: "companyEmail", error: "companyEmailError", text: "Enter a valid business email address." },
                    { valid: phoneDigits.length >= 7 && phoneDigits.length <= 15, control: "companyPhone", error: "companyPhoneError", text: "Enter a phone number with 7 to 15 digits." },
                    { valid: passwordIsStrong, control: "companyPassword", error: "companyPasswordError", text: "Password must be at least 8 characters and include uppercase, lowercase, number, and symbol." },
                    { valid: Boolean(confirm) && password === confirm, control: "companyConfirmPassword", error: "companyConfirmPasswordError", text: "The password fields do not match." },
                    { valid: locationValue.length >= 2 && locationValue.length <= 160, control: "companyLocation", error: "companyLocationError", text: "Enter service locations (up to 160 characters)." },
                    { valid: Boolean(startingPrice) && Number.isFinite(Number(startingPrice)) && Number(startingPrice) >= 0, control: "companyStartingPrice", error: "companyStartingPriceError", text: "Enter a valid starting price of 0 JOD or more." },
                    { valid: Boolean(value("companyPricingUnit")), control: "companyPricingUnit", error: "companyPricingUnitError", text: "Choose what your price covers." },
                    { valid: /^\d+$/.test(value("companyPricingQuantity")) && Number(value("companyPricingQuantity")) >= 1, control: "companyPricingQuantity", error: "companyPricingQuantityError", text: "Enter a whole quantity of at least 1." },
                    { valid: Boolean(services.length), control: "companyServiceTrigger", error: "companyServiceHint", text: "Choose at least one service." },
                    { valid: serviceText.length <= 600, control: "companyServiceTrigger", error: "companyServiceHint", text: "The selected service list is too long. Remove a service and try again." },
                    { valid: value("companyDescription").length <= 2000, control: "companyDescription", error: "companyDescriptionError", text: "Company description must be 2,000 characters or fewer." },
                    { valid: selectedPhotos.length >= 1 && selectedPhotos.length + (selectedVideo ? 1 : 0) <= 12, control: "companyPhotoDropZone", error: "companyPhotosError", fileInput: "companyPortfolioPhotos", text: "Choose at least one photo and no more than 12 total portfolio files." },
                    { valid: selectedPhotos.every(file => file.size > 0 && file.size <= 10 * 1024 * 1024), control: "companyPhotoDropZone", error: "companyPhotosError", fileInput: "companyPortfolioPhotos", text: "Each portfolio photo must be 10 MB or smaller." },
                    { valid: !selectedVideo || selectedVideo.size <= 50 * 1024 * 1024, control: "companyVideoDropZone", error: "companyVideoError", fileInput: "companyPortfolioVideo", text: "The portfolio video must be 50 MB or smaller." },
                    { valid: [...selectedPhotos, ...(selectedVideo ? [selectedVideo] : [])].reduce((total, file) => total + file.size, 0) <= 70 * 1024 * 1024, control: "companyPhotoDropZone", error: "companyPhotosError", fileInput: "companyPortfolioPhotos", text: "All portfolio files together must be 70 MB or smaller." }
                ].filter(item => !form.wizard || form.wizard.includes(item.control));
                const serviceHint = form.querySelector("#companyServiceHint");
                serviceHint.classList.remove("field-error");
                serviceHint.textContent = "Choose one or more services.";
                for (const fieldError of inlineErrors) {
                    const errorNode = form.querySelector(`#${fieldError.error}`);
                    if (fieldError.error !== "companyServiceHint" && errorNode) errorNode.textContent = "";
                    const control = form.querySelector(`#${fieldError.control}`);
                    if (control && fieldError.control !== "companyPhotoDropZone" && fieldError.control !== "companyVideoDropZone") {
                        control.classList.remove("input-invalid");
                        control.removeAttribute("aria-invalid");
                    }
                    if (fieldError.fileInput) form.querySelector(`#${fieldError.fileInput}`).removeAttribute("aria-invalid");
                }
                const invalidFields = inlineErrors.filter(item => !item.valid);
                invalidFields.forEach(item => {
                    const control = form.querySelector(`#${item.control}`);
                    const errorNode = form.querySelector(`#${item.error}`);
                    if (errorNode) errorNode.textContent = item.text;
                    if (item.error === "companyServiceHint") {
                        errorNode.classList.add("field-error");
                        control.classList.add("input-invalid");
                        control.setAttribute("aria-invalid", "true");
                    } else if (item.fileInput) {
                        form.querySelector(`#${item.fileInput}`).setAttribute("aria-invalid", "true");
                    } else {
                        control.classList.add("input-invalid");
                        control.setAttribute("aria-invalid", "true");
                    }
                });
                if (invalidFields.length) {
                    showMessage(message, "Please correct the highlighted fields.", true);
                    const first = invalidFields[0];
                    form.wizard?.reveal(first.control);
                    if (first.fileInput) form.querySelector(`#${first.control}`).focus();
                    else form.querySelector(`#${first.control}`).focus();
                    if (first.control === "companyServiceTrigger") {
                        form.querySelector("#companyServiceMenu").hidden = false;
                        form.querySelector("#companyServiceTrigger").setAttribute("aria-expanded", "true");
                    }
                    return;
                }
            } else {
                const phoneDigits = phoneNumber.replace(/\D/g, "");
                const selectedPhotos = Array.from(form.querySelector("#photos")?.files || []);
                const selectedVideo = form.querySelector("#videoFile")?.files?.[0];
                const passwordIsStrong = password.length >= 8 && /[a-z]/.test(password) && /[A-Z]/.test(password)
                    && /\d/.test(password) && /[^A-Za-z0-9]/.test(password);
                const inlineErrors = [
                    { valid: name.length >= 2 && name.length <= 120, control: "fullName", error: "fullNameError", text: "Enter your full name." },
                    { valid: /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email), control: "email", error: "emailError", text: "Enter a valid email address." },
                    { valid: phoneDigits.length >= 7 && phoneDigits.length <= 15, control: "providerPhone", error: "providerPhoneError", text: "Enter a phone number with 7 to 15 digits." },
                    { valid: passwordIsStrong, control: "password", error: "passwordError", text: "Password must be at least 8 characters and include uppercase, lowercase, number, and symbol." },
                    { valid: Boolean(confirm) && password === confirm, control: "confirmPassword", error: "confirmPasswordError", text: "The password fields do not match." },
                    { valid: Boolean(value("pricingUnit")), control: "pricingUnit", error: "pricingUnitError", text: "Choose what your price covers." },
                    { valid: /^\d+$/.test(value("pricingQuantity")) && Number(value("pricingQuantity")) >= 1, control: "pricingQuantity", error: "pricingQuantityError", text: "Enter a whole quantity of at least 1." },
                    { valid: Boolean(startingPrice) && Number.isFinite(Number(startingPrice)) && Number(startingPrice) >= 0, control: "startingPrice", error: "startingPriceError", text: "Enter a valid starting price of 0 JOD or more." },
                    { valid: locationValue.length >= 2 && locationValue.length <= 160, control: "providerLocation", error: "providerLocationError", text: "Enter at least one service location." },
                    { valid: services.length > 0, control: "service", error: "serviceError", text: "Choose the service you offer." },
                    { valid: value("providerDescription").length <= 2000, control: "providerDescription", error: "providerDescriptionError", text: "Description must be 2,000 characters or fewer." },
                    { valid: selectedPhotos.length >= 1 && selectedPhotos.length + (selectedVideo ? 1 : 0) <= 12, control: "dropZone", error: "photosError", fileInput: "photos", text: "Add at least one photo and no more than 12 portfolio files." },
                    { valid: selectedPhotos.every(file => file.size > 0 && file.size <= 10 * 1024 * 1024), control: "dropZone", error: "photosError", fileInput: "photos", text: "Each portfolio photo must be 10 MB or smaller." },
                    { valid: !selectedVideo || selectedVideo.size <= 50 * 1024 * 1024, control: "videoDropZone", error: "videoFileError", fileInput: "videoFile", text: "The portfolio video must be 50 MB or smaller." },
                    { valid: [...selectedPhotos, ...(selectedVideo ? [selectedVideo] : [])].reduce((total, file) => total + file.size, 0) <= 70 * 1024 * 1024, control: "dropZone", error: "photosError", fileInput: "photos", text: "All portfolio files together must be 70 MB or smaller." }
                ].filter(item => !form.wizard || form.wizard.includes(item.control));
                inlineErrors.slice().reverse().forEach(item => {
                    const control = form.querySelector(`#${item.control}`);
                    const errorNode = form.querySelector(`#${item.error}`);
                    if (errorNode) errorNode.textContent = item.valid ? "" : item.text;
                    if (control && !item.fileInput) {
                        control.classList.toggle("input-invalid", !item.valid);
                        control.setAttribute("aria-invalid", String(!item.valid));
                    }
                    if (item.fileInput) form.querySelector(`#${item.fileInput}`).setAttribute("aria-invalid", String(!item.valid));
                });
                const invalidFields = inlineErrors.filter(item => !item.valid);
                if (invalidFields.length) {
                    showMessage(message, "Please correct the highlighted fields.", true);
                    const first = invalidFields[0];
                    form.wizard?.reveal(first.control);
                    form.querySelector(`#${first.control}`).focus();
                    return;
                }
            }

            if (form.wizard?.advance()) return;
            if (!termsEditor.readTerms) {
                showMessage(message, "Service terms are still loading. Please try again.", true);
                return;
            }
            showMessage(message, "Creating your provider account…");
            if (submit) submit.disabled = true;
            try {
                await post("/api/auth/register", {
                    displayName: name, email, password, role, location: locationValue, phoneNumber,
                    terms: termsEditor.readTerms(), serviceCategory: services.join(", "),
                    description: value(companyMode ? "companyDescription" : "providerDescription"),
                    startingPrice: startingPrice ? Number(startingPrice) : null,
                    pricingUnit: value(companyMode ? "companyPricingUnit" : "pricingUnit"),
                    pricingQuantity: Number(value(companyMode ? "companyPricingQuantity" : "pricingQuantity"))
                });
                try {
                    await uploadRegistrationMedia(form, companyMode);
                    showMessage(message, "Your account and portfolio have been saved.");
                } catch (uploadError) {
                    const reason = uploadError?.message || "the server could not save the files";
                    showMessage(message, `Your account was created, but the portfolio was not saved: ${reason}. You can upload it later from My Profile.`, true);
                    window.setTimeout(() => location.assign("/Provider/Terms/Index?portfolioUpload=failed"), 2500);
                    return;
                }
                // The onboarding query flag carries only the current navigation step.
                location.assign("/Provider/Terms/Index");
            } catch (error) {
                const failure = error.message || "Provider registration failed. Please try again.";
                const fieldId = error.field === "phoneNumber" || (!companyMode && failure.toLowerCase().includes("phone number"))
                    ? (companyMode ? "companyPhone" : "providerPhone")
                    : error.field === "email" || failure.toLowerCase().includes("email already exists")
                        ? (companyMode ? "companyEmail" : "email") : null;
                if (fieldId) {
                    const input = form.querySelector(`#${fieldId}`);
                    const errorNode = form.querySelector(`#${fieldId}Error`);
                    if (input && errorNode) {
                        form.wizard?.reveal(fieldId);
                        errorNode.textContent = failure;
                        input.classList.add("input-invalid");
                        input.setAttribute("aria-invalid", "true");
                        showMessage(message, "Please correct the highlighted field.", true);
                        input.focus();
                    } else showMessage(message, failure, true);
                } else {
                    showMessage(message, failure, true);
                }
                if (submit) submit.disabled = false;
            }
        }, true);
    }

    async function loadRegistrationServices() {
        const individualSelect = document.querySelector("#service");
        const companyMenu = document.querySelector("#companyServiceMenu");
        if (!individualSelect || !companyMenu || !window.TEAMLY?.request) return;
        try {
            const categories = await window.TEAMLY.request("/api/services");
            if (!Array.isArray(categories) || categories.length === 0) throw new Error("No services are currently available.");
            individualSelect.replaceChildren(new Option("Choose your service", ""));
            companyMenu.replaceChildren();
            categories.forEach(category => {
                const name = String(category.name || "").trim();
                if (!name) return;
                const option = new Option(name, name);
                const photo = document.createElement("img");
                if (category.imageUrl) {
                    photo.src = category.imageUrl;
                    photo.alt = "";
                    photo.className = "service-thumb";
                    if (CSS.supports("appearance", "base-select")) option.prepend(photo.cloneNode());
                }
                individualSelect.add(option);
                const label = document.createElement("label");
                const checkbox = document.createElement("input");
                checkbox.type = "checkbox"; checkbox.name = "companyServices"; checkbox.value = name;
                label.append(checkbox);
                if (category.imageUrl) label.append(photo);
                label.append(document.createTextNode(" " + name));
                companyMenu.appendChild(label);
            });
            individualSelect.dataset.servicesLoaded = "true";
            document.dispatchEvent(new CustomEvent("teamly:services-loaded", { detail: categories }));
        } catch (error) {
            console.error("Provider service categories could not be loaded", error);
            individualSelect.replaceChildren(new Option("Services could not be loaded", ""));
            const companyHint = document.querySelector("#companyServiceHint");
            if (companyHint) { companyHint.textContent = "Services could not be loaded. Refresh the page and try again."; companyHint.classList.add("field-error"); }
        }
    }
    loadRegistrationServices();

    wireProviderRegistration(document.querySelector("#providerRegisterForm"), "IndividualProvider", false);
    wireProviderRegistration(document.querySelector("#companyRegistration"), "CompanyProvider", true);
})();
