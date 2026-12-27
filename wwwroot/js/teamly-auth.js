(() => {
    "use strict";

    const showMessage = (node, text, isError = false) => {
        if (!node) return;
        node.textContent = text;
        node.dataset.state = isError ? "error" : "success";
    };
    // A form that is on its way cannot be sent twice.
    const sending = (form, message, text) => {
        showMessage(message, text);
        form.querySelector('[type="submit"]').disabled = true;
    };

    const login = document.querySelector("#loginForm");
    if (login) login.addEventListener("submit", () => sending(login, document.querySelector("#loginMessage"), "Signing in…"));

    // ---- Popup that confirms a new client's email
    const codeDialog = document.getElementById("codeDialog");
    if (codeDialog) {
        const status = codeDialog.querySelector('[role="status"]');
        const buttons = codeDialog.querySelectorAll("button");
        const busy = value => buttons.forEach(button => button.disabled = value);
        const tell = (text, isError = false) => { status.dataset.error = String(isError); status.textContent = text; };
        // The popup is already on screen while the email is on its way.
        async function sendCode() {
            tell("Sending your code. Check your inbox shortly.");
            busy(true);
            try {
                const { delivery } = await window.TEAMLY.request("/Client/Account/SendCode", { method: "POST", body: new FormData(document.getElementById("resendCode")) });
                tell(delivery === "failed" ? "The code could not be sent. Your account is saved. Try again in one minute."
                    : delivery === "recent" ? "Use the last code you received, or resend it in one minute."
                    : "We sent a code that is valid for 10 minutes. Check your inbox or spam folder.", delivery === "failed");
            } catch (error) { tell(error.message, true); }
            finally { busy(false); codeDialog.querySelector("input[name=code]").focus(); }
        }
        document.getElementById("resendCode").addEventListener("submit", event => { event.preventDefault(); void sendCode(); });
        codeDialog.querySelector("form").addEventListener("submit", () => setTimeout(() => busy(true), 0));
        codeDialog.addEventListener("cancel", event => { event.preventDefault(); if (!buttons[0].disabled) location.assign("/Client/Account/Login"); });
        window.addEventListener("pageshow", () => busy(false));
        codeDialog.showModal();
        if (codeDialog.dataset.delivery === "pending") void sendCode();
    }

    const client = document.querySelector("#clientRegisterForm");
    if (client) {
        const fields = {};
        for (const input of client.elements) if (input.id) fields[input.id] = input;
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
            const field = fields[name];
            document.getElementById(name + "Error").textContent = message;
            field.setAttribute("aria-invalid", String(Boolean(message)));
            field.classList.toggle("input-invalid", Boolean(message));
        }
        for (const name of Object.keys(rules)) {
            const field = fields[name];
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
        client.addEventListener("submit", event => {
            const message = document.querySelector("#formMessage");
            showMessage(message, "");
            for (const name of Object.keys(rules)) {
                touched.add(name);
                showField(name, rules[name]());
            }
            const invalid = client.querySelector('[aria-invalid="true"]');
            if (invalid) { event.preventDefault(); invalid.focus(); return; }
            sending(client, message, "Creating your account…");
        });
        window.addEventListener("pageshow", () => client.querySelector('[type="submit"]').disabled = false);
        client.querySelector('[aria-invalid="true"]')?.focus();
    }

    function wireProviderRegistration(form, role, companyMode) {
        if (!form) return;
        const termsEditor = form.querySelector("[data-service-terms]") || document.createElement("div");
        if (!termsEditor.parentNode) form.querySelector('[type="submit"]').before(termsEditor);
        const script = document.createElement("script");
        script.src = "/js/terms.js?v=registration-10";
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

            if (form.wizard?.includes(companyMode ? "companyPricingStep" : "pricingStep") && termsEditor.checkPrices) {
                try { termsEditor.checkPrices(); }
                catch (error) {
                    form.wizard.reveal(companyMode ? "companyPricingStep" : "pricingStep");
                    showMessage(message, error.message, true);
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
                const data = new FormData();
                const answers = { Company: companyMode, Name: name, Email: email, Password: password, Phone: phoneNumber, Location: locationValue,
                    Representative: companyMode ? value("companyRepresentative") : "",
                    Description: value(companyMode ? "companyDescription" : "providerDescription"),
                    Terms: JSON.stringify(termsEditor.readTerms()) };
                for (const [key, answer] of Object.entries(answers)) data.append(key, answer);
                services.forEach(service => data.append("Services", service));
                for (const id of companyMode ? ["companyPortfolioPhotos", "companyPortfolioVideo"] : ["photos", "videoFile"])
                    for (const file of form.querySelector(`#${id}`)?.files || []) data.append("Files", file, file.name);
                // Sent without leaving the page, so a refused form keeps its photos.
                const result = await window.TEAMLY.request("/Provider/Registration/Index", { method: "POST", body: data });
                showMessage(message, "Your account and portfolio have been saved.");
                location.assign(result.next);
            } catch (error) {
                if (submit) submit.disabled = false;
                const controls = companyMode
                    ? { Name: "companyName", Representative: "companyRepresentative", Email: "companyEmail", Password: "companyPassword", Phone: "companyPhone",
                        Location: "companyLocation", Description: "companyDescription" }
                    : { Name: "fullName", Email: "email", Password: "password", Phone: "providerPhone", Location: "providerLocation", Services: "service", Description: "providerDescription" };
                const refused = Object.entries(error.errors || {}).map(([key, texts]) => [form.querySelector(`#${controls[key]}`), texts[0]]).filter(([input]) => input);
                if (!refused.length) return showMessage(message, error.message || "Provider registration failed. Please try again.", true);
                form.wizard?.reveal(refused[0][0].id);
                for (const [input, text] of refused) {
                    const errorNode = form.querySelector(`#${input.id}Error`);
                    if (errorNode) errorNode.textContent = text;
                    input.classList.add("input-invalid");
                    input.setAttribute("aria-invalid", "true");
                }
                showMessage(message, "Please correct the highlighted field.", true);
                refused[0][0].focus();
            }
        }, true);
    }

    wireProviderRegistration(document.querySelector("#providerRegisterForm"), "IndividualProvider", false);
    wireProviderRegistration(document.querySelector("#companyRegistration"), "CompanyProvider", true);
})();
