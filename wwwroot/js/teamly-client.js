(() => {
    let csrfTokenPromise;
    const token = (refresh = false) => {
        if (refresh) csrfTokenPromise = null;
        return csrfTokenPromise ??= fetch("/api/security/csrf", { credentials: "same-origin", cache: "no-store" })
        .then(async response => {
            if (!response.ok) throw new Error("Could not prepare a secure request.");
            return (await response.json()).requestToken;
        });
    };

    async function request(path, options = {}) {
        const method = (options.method || "GET").toUpperCase();
        const headers = new Headers(options.headers || {});
        if (method === "POST" && ["/api/auth/register", "/api/auth/login"].includes(path))
            headers.set("X-Teamly-Verification", "dialog");
        if (options.body !== undefined && !(options.body instanceof FormData)) headers.set("Content-Type", "application/json");
        if (["POST", "PUT", "PATCH", "DELETE"].includes(method)) headers.set("X-CSRF-TOKEN", await token());
        const makeBody = () => options.body !== undefined && !(options.body instanceof FormData) && typeof options.body !== "string"
            ? JSON.stringify(options.body) : options.body;
        let response = await fetch(path, { ...options, method, headers, credentials: "same-origin", cache: "no-store", body: makeBody() });
        let body = response.status === 204 ? null : await response.clone().json().catch(() => null);
        if (response.status === 400 && ["POST", "PUT", "PATCH", "DELETE"].includes(method)
            && String(body?.error || body?.title || "").toLowerCase().includes("anti-forgery")) {
            headers.set("X-CSRF-TOKEN", await token(true));
            response = await fetch(path, { ...options, method, headers, credentials: "same-origin", cache: "no-store", body: makeBody() });
            body = response.status === 204 ? null : await response.clone().json().catch(() => null);
        }
        if (!response.ok) {
            const details = body?.error || body?.title || Object.values(body?.errors || {}).flat().join(" ");
            const error = new Error(details || `Request failed (${response.status}).`);
            error.field = body?.field || null;
            error.errors = body?.errors || null;
            throw error;
        }
        if (body?.verificationRequired && ["/api/auth/register", "/api/auth/login"].includes(path))
            return verifyFirstLogin(body, options.body.email);
        return response.status === 204 ? null : body;
    }

    function verifyFirstLogin(challenge, email) {
        const dialog = document.createElement("dialog");
        dialog.className = "teamly-code-dialog";
        dialog.setAttribute("aria-labelledby", "verification-heading");
        dialog.innerHTML = `<form>
            <button type="button" data-close aria-label="Close">×</button>
            <span class="code-envelope" aria-hidden="true">✉</span>
            <h2 id="verification-heading">Confirm your email</h2>
            <p class="code-recipient">Enter the 6-digit confirmation code sent to<br><bdi dir="ltr"></bdi></p>
            <label for="teamly-verification-code">Confirmation code</label>
            <input id="teamly-verification-code" name="code" type="text" dir="ltr" inputmode="numeric"
                autocomplete="one-time-code" maxlength="6" pattern="[0-9٠-٩]{6}" required autofocus>
            <p role="status" aria-live="polite"></p>
            <button type="submit">Confirm and sign in</button>
            <button type="button" data-resend>Resend code</button></form>`;
        if (!document.getElementById("teamly-code-style")) {
            const css = document.createElement("link");
            css.id = "teamly-code-style"; css.rel = "stylesheet"; css.href = "/js/email-verification.css?v=2";
            document.head.append(css);
        }
        document.body.append(dialog);
        dialog.querySelector("bdi").textContent = email;
        const form = dialog.querySelector("form"), input = form.elements.code;
        const status = dialog.querySelector('[role="status"]');
        const deliveryStatus = result => {
            status.dataset.error = String(result.delivery === "failed");
            status.textContent = ["pending", "sending"].includes(result.delivery) ? "Sending your code. Check your inbox shortly." : result.delivery === "failed"
                ? "The code could not be sent. Your account is saved. Try again in one minute."
                : result.delivery === "recent" ? "Use the last code you received, or resend it in one minute."
                : "We sent a code that is valid for 10 minutes. Check your inbox or spam folder.";
        };
        deliveryStatus(challenge);
        dialog.showModal();
        return new Promise((resolve, reject) => {
            const busy = value => form.querySelectorAll("button").forEach(button => button.disabled = value);
            const failed = error => { status.dataset.error = "true"; status.textContent = error.message; };
            dialog.oncancel = event => { if (form.querySelector("button").disabled) event.preventDefault(); };
            dialog.onclose = () => { dialog.remove(); reject(new Error("Email confirmation is required. Sign in to continue.")); };
            dialog.querySelector("[data-close]").onclick = () => dialog.close();
            const sendCode = async () => {
                deliveryStatus({delivery:"sending"});
                busy(true);
                try { deliveryStatus(await request("/api/auth/resend-code", { method: "POST", body: {} })); }
                catch (error) { failed(error); }
                finally { busy(false); input.focus(); }
            };
            dialog.querySelector("[data-resend]").onclick = sendCode;
            if (challenge.delivery === "pending") void sendCode();
            form.onsubmit = async event => {
                event.preventDefault();
                busy(true);
                try {
                    const code = input.value.replace(/[٠-٩]/g, digit => String(digit.charCodeAt(0) - 1632));
                    const account = await request("/api/auth/verify-code", { method: "POST", body: { code } });
                    csrfTokenPromise = null;
                    dialog.onclose = null; dialog.close(); dialog.remove();
                    resolve(account);
                } catch (error) { failed(error); input.select(); }
                finally { busy(false); }
            };
        });
    }

    const workspaceRoots = ["/admin/", "/client/", "/provider/", "/company/",
        "/select_provider/", "/show_profie_from_client/", "/account_profile/", "/tracking/", "/chat_butween_them/",
        "/payment_client/", "/ai_chat/", "/provider/", "/admain/", "/settings/", "/needhelp/", "/zoom/", "/notifications_client/", "/reviews_client/"];
    async function rememberWorkspacePage() {
        const path = window.location.pathname.toLowerCase();
        const booking = path.startsWith("/bookings");
        if (!booking && !workspaceRoots.some(root => path.startsWith(root))) return;
        const route = window.location.pathname + window.location.search + window.location.hash;
        if (route.length > 2000) return;
        try {
            const viewer = await request("/api/auth/me");
            if ((viewer?.roles || [viewer?.role]).includes("Client") &&
                !path.startsWith("/client/account/") && !/^\/(admin|admain|provider|company)\//.test(path) &&
                !document.querySelector('script[src*="/assistant/workspace-assistant.js"]')) {
                const assistant = document.createElement("script");
                assistant.src = "/assistant/workspace-assistant.js?v=27";
                document.head.append(assistant);
            }
            // Support, sign-in and single-booking pages are not places to resume work from.
            if ((booking && (!/^\/bookings(\/index)?\/?$/.test(path) || viewer?.roles?.includes("Client"))) || /^\/(client\/(help|account)|needhelp)\//.test(path)) return;
            await window.TEAMLY.session.put("last-workspace-page", route);
        } catch { /* Guests and pages without a live Identity session are ignored. */ }
    }

    function showNotice(message, { confirm = false, link } = {}) {
        const ar = document.documentElement.lang.startsWith("ar");
        const dialog = document.createElement("dialog");
        dialog.className = "teamly-notice";
        dialog.setAttribute("aria-label", "TEAMLY");
        dialog.innerHTML = '<form method="dialog"><strong>TEAMLY</strong><p dir="auto"></p><div></div></form>';
        const description = dialog.querySelector("p");
        description.textContent = message;
        if (link) {
            const field = document.createElement("input");
            field.readOnly = true;
            field.dir = "ltr";
            field.value = link;
            field.setAttribute("aria-label", message);
            description.after(field);
        }
        function action(label, value) {
            const button = document.createElement("button");
            button.value = value;
            button.textContent = label;
            dialog.querySelector("div").append(button);
        }
        if (confirm) action(ar ? "إلغاء" : "Cancel", "cancel");
        action(confirm ? (ar ? "تجاهل التغييرات" : "Discard changes") : (ar ? "حسنًا" : "OK"), "confirm");
        document.body.append(dialog);
        return new Promise(resolve => {
            dialog.addEventListener("close", () => {
                dialog.remove();
                resolve(dialog.returnValue === "confirm");
            }, { once: true });
            dialog.showModal();
            dialog.querySelector("input")?.select();
        });
    }

    window.TEAMLY = Object.freeze({
        showNotice,
        request,
        // Older saved package selections only have quantity.
        packageCount(booking) {
            const count = Number(booking.packageCount ?? (booking.pricingUnit === "package" && booking.offerId ? booking.quantity : 1));
            if (!Number.isInteger(count) || count < 1 || count > 500)
                throw new Error("Choose between 1 and 500 pricing units on the provider profile.");
            return count;
        },
        me: () => request("/api/auth/me"),
        signOut: () => request("/api/auth/logout", { method: "POST", body: {} }),
        session: Object.freeze({
            get: key => request(`/api/session/drafts/${encodeURIComponent(key)}`),
            put: (key, value) => request(`/api/session/drafts/${encodeURIComponent(key)}`, { method: "PUT", body: JSON.stringify(value) }),
            remove: key => request(`/api/session/drafts/${encodeURIComponent(key)}`, { method: "DELETE" }),
            lastWorkspacePage: async () => request("/api/session/drafts/last-workspace-page").catch(() => null)
        })
    });
    window.addEventListener("pageshow", rememberWorkspacePage);
    rememberWorkspacePage();
})();

// Load the shared language switcher once, including pages rendered without a layout.
if (!document.querySelector('script[src="/js/language.js"]')) {
    const styles = document.createElement("link");
    styles.rel = "stylesheet";
    styles.href = "/css/language.css";
    const languageScript = document.createElement("script");
    languageScript.src = "/js/language.js";
    document.head.append(styles, languageScript);
}

if (!document.querySelector('link[href="/css/invitations.css"]')) {
    const invitations = document.createElement("link");
    invitations.rel = "stylesheet";
    invitations.href = "/css/invitations.css";
    document.head.append(invitations);
}
