(() => {
    let csrfTokenPromise;
    const token = (refresh = false) => {
        if (refresh) csrfTokenPromise = null;
        return csrfTokenPromise ??= fetch("/Client/Account/Token", { credentials: "same-origin", cache: "no-store" })
        .then(async response => {
            if (!response.ok) throw new Error("Could not prepare a secure request.");
            return (await response.json()).requestToken;
        });
    };

    async function request(path, options = {}) {
        const method = (options.method || "GET").toUpperCase();
        const headers = new Headers(options.headers || {});
        if (!headers.has("Accept")) headers.set("Accept", "application/json");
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
        return response.status === 204 ? null : body;
    }

    let account;
    // One request per page. A visitor has no account.
    const me = () => account ??= request("/Client/Account/Current").then(user => user || Promise.reject(new Error("Sign in to continue.")));

    const clientPages = ["/bookings", "/client/"];
    async function mountAssistant() {
        const path = window.location.pathname.toLowerCase();
        if (!clientPages.some(root => path.startsWith(root)) || path.startsWith("/client/account/")) return;
        try {
            if (!(await me()).roles.includes("Client") || document.querySelector('script[src*="/assistant/workspace-assistant.js"]')) return;
            const assistant = document.createElement("script");
            assistant.src = "/assistant/workspace-assistant.js?v=29";
            document.head.append(assistant);
        } catch { /* Visitors do not have the assistant. */ }
    }

    function showNotice(message, { confirm = false, link } = {}) {
        const ar = document.documentElement.lang.startsWith("ar");
        const dialog = document.createElement("dialog");
        dialog.className = confirm ? "teamly-notice is-question" : "teamly-notice";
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
        me,
        signOut: () => request("/Client/Account/Logout", { method: "POST" })
    });
    // A page brought back by the Back button may belong to another account by now.
    window.addEventListener("pageshow", event => { if (event.persisted) { account = null; csrfTokenPromise = null; } });
    mountAssistant();
})();

// A photo opens over the page instead of in a new tab, so there is always a way back.
document.addEventListener("click", event => {
    const link = event.target.closest?.('a[target="_blank"]');
    const photo = link?.querySelector("img");
    if (!photo || photo.src !== link.href || event.ctrlKey || event.metaKey || event.shiftKey) return;
    event.preventDefault();
    event.stopPropagation();
    const viewer = document.createElement("dialog");
    viewer.className = "portfolio-lightbox photo-viewer";
    viewer.setAttribute("aria-label", photo.alt);
    const close = document.createElement("button");
    close.type = "button";
    close.textContent = "×";
    close.setAttribute("aria-label", document.documentElement.lang.startsWith("ar") ? "إغلاق" : "Close");
    const image = document.createElement("img");
    image.src = photo.src;
    image.alt = photo.alt;
    viewer.append(close, image);
    // Anywhere outside the photo closes it too, as well as Esc.
    viewer.addEventListener("click", closing => { if (closing.target !== image) viewer.close(); });
    viewer.addEventListener("close", () => { viewer.remove(); link.focus(); });
    document.body.append(viewer);
    viewer.showModal();
}, true);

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
