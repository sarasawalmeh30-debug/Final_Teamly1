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
        if (roles.includes("admin")) {
            await mountSidebar(adminHost, "../admain/admin-sidebar.html", adminStyles,
                "../admain/admin-sidebar.js", "admin-settings");
            return;
        }
        if (roles.includes("provider")) {
            await mountSidebar(providerHost, "../Provider/provider_sidebar.html", providerStyles,
                "../Provider/provider_sidebar.js", "provider-settings");
            return;
        }
        if (roles.includes("client")) {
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
    // The server knows the role of the signed-in account.
    mountForRole([document.body.dataset.role]).catch(() => {
        document.body.dataset.sidebarState = "authentication-required";
    });
})();
