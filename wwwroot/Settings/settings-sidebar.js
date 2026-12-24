(() => {
    "use strict";

    const providerHost = document.getElementById("provider-sidebar-container");
    const clientHost = document.getElementById("sidebar-container");
    const adminHost = document.getElementById("admin-sidebar-container");
    const adminStyles = document.getElementById("adminSidebarStyles");
    const providerStyles = document.getElementById("providerSidebarStyles");
    const clientStyles = document.getElementById("clientSidebarStyles");

    function loadScript(src) {
        return new Promise((resolve, reject) => {
            const script = document.createElement("script");
            script.src = src;
            script.onload = resolve;
            script.onerror = () => reject(new Error(`Could not load ${src}.`));
            document.body.append(script);
        });
    }

    async function mountSidebar(host, markupUrl, stylesheet, scriptUrl, bodyClass) {
        const response = await fetch(markupUrl, { credentials: "same-origin", cache: "no-store" });
        if (!response.ok) throw new Error(`Sidebar request failed (${response.status}).`);
        host.innerHTML = await response.text();
        host.hidden = false;
        stylesheet.disabled = false;
        document.body.classList.add(bodyClass);
        await loadScript(scriptUrl);
    }

    async function mountForRole(roles) {
        if (roles.includes("Admin") || roles.includes("admin")) {
            await mountSidebar(adminHost, "../admain/admin-sidebar.html", adminStyles,
                "../admain/admin-sidebar.js", "admin-settings");
            return;
        }
        if (roles.some(role => ["IndividualProvider", "CompanyProvider"].includes(role)) || roles.includes("provider")) {
            const emailView = document.getElementById("emailView");
            const emailOption = document.querySelector('[data-open-view="email"]');
            emailOption.querySelector("strong").textContent = "Email address";
            emailOption.querySelector("small").textContent = "View your sign-in email. Changes are unavailable.";
            emailView.querySelector("h2").textContent = "Email address";
            emailView.querySelector(".detail-heading p").textContent = "Email changes are unavailable until verification is enabled.";
            emailView.querySelector("input").readOnly = true;
            emailView.querySelector(".settings-actions").hidden = true;
            document.querySelector('[data-open-view="privacy"] small').textContent = "See how TEAMLY handles your information.";
            await mountSidebar(providerHost, "../Provider/provider_sidebar.html", providerStyles,
                "../Provider/provider_sidebar.js", "provider-settings");
            return;
        }
        if (roles.includes("Client") || roles.includes("client")) {
            await mountSidebar(clientHost, "../sidebar_client/sidbar.html", clientStyles,
                "../sidebar_client/sidbar.js", "client-settings");
        }
    }

    if (document.body.classList.contains("public-policy")) {
        for (const [section, file] of [["navbar", "nav"], ["footer", "footer"]]) {
            const host = document.createElement("div");
            host.id = section + "-container";
            if (section === "navbar") document.body.prepend(host);
            else document.body.append(host);
            const stylesheet = document.createElement("link");
            stylesheet.rel = "stylesheet";
            stylesheet.href = "/" + section + "/" + file + ".css";
            document.head.append(stylesheet);
            loadScript("/" + section + "/" + file + ".js").catch(console.error);
        }
        return;
    }
    const roleHint = new URLSearchParams(window.location.search).get("role")?.toLowerCase();
    window.TEAMLY.me().then(user => {
        const userRoles = Array.isArray(user.roles) ? user.roles : [];
        const hasKnownRole = userRoles.some(role => ["IndividualProvider", "CompanyProvider", "Client", "Admin"].includes(role));
        // Settings links in both existing sidebars include this role hint. Use it when
        // an older API response omits roles, while still requiring an authenticated user.
        return mountForRole(hasKnownRole ? userRoles : (roleHint ? [roleHint] : userRoles));
    }).catch(() => {
        document.body.dataset.sidebarState = "authentication-required";
    });
})();
