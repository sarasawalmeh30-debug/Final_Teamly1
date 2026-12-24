
fetch("../navbar/nav.html")
    .then(response => {
        if (!response.ok) throw new Error("Navbar HTML could not be loaded.");
        return response.text();
    })
    .then(data => {
        const container = document.getElementById("navbar-container");
        if (!container) return;
        container.innerHTML = data;
        initializeNavbar();
    })
    .catch(error => console.error("Error loading navbar:", error));

function initializeNavbar() {
const navbar = document.getElementById("navbar");
const menuToggle = document.getElementById("menuToggle");
const navLinks = document.getElementById("navLinks");
const navItems = document.querySelectorAll(".nav-link");
if (!navbar || !menuToggle || !navLinks) return;

const navLogo = navbar.querySelector(".nav-logo");
if (navLogo) {
    const replayLogoConfetti = () => {
        if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
        navLogo.classList.remove("is-confettiing");
        void navLogo.offsetWidth;
        navLogo.classList.add("is-confettiing");
    };

    navLogo.addEventListener("pointerenter", replayLogoConfetti);
    navLogo.addEventListener("focus", replayLogoConfetti);
}

// Resolve account actions from the Identity cookie; the browser stores no login flag.
const accountActions = navbar.querySelectorAll(".nav-login");
const signupActions = navbar.querySelectorAll(".nav-signup");
const homeUrl = new URL("/", window.location.origin).href;
const loginUrl = new URL("/Client/Account/Login", window.location.origin).href;
const signupUrl = new URL("/Client/Account/ChooseAccount", window.location.origin).href;
function workspaceUrlFor(user, lastWorkspacePage = null) {
    const roles = (user?.roles || []).map(role => String(role).toLowerCase());
    if (typeof lastWorkspacePage === "string") {
        try {
            const lastUrl = new URL(lastWorkspacePage, window.location.origin);
            const allowedRoots = roles.includes("admin") ? ["/admin/", "/admain/", "/bookings", "/client/settings/", "/settings/", "/needhelp/"]
                : roles.some(role => ["individualprovider", "companyprovider"].includes(role))
                    ? ["/provider/", "/company/", "/bookings", "/client/conversation/", "/client/settings/", "/chat_butween_them/", "/settings/", "/zoom/"]
                    : roles.includes("client")
                        ? ["/client/", "/select_provider/", "/show_profie_from_client/", "/account_profile/", "/tracking/", "/chat_butween_them/", "/payment_client/", "/ai_chat/", "/settings/", "/needhelp/", "/zoom/"]
                        : [];
            const lastPath = lastUrl.pathname.toLowerCase();
            const resumable = !/^\/(client\/(help|account)|needhelp)\//.test(lastPath) && lastPath !== window.location.pathname.toLowerCase();
            if (resumable && lastUrl.origin === window.location.origin && allowedRoots.some(root => lastPath.startsWith(root))) {
                return lastUrl.href;
            }
        } catch { /* Fall back to the role's workspace landing page. */ }
    }
    if (roles.includes("admin")) return new URL("/Admin/Dashboard/Index", window.location.origin).href;
    if (roles.some(role => ["individualprovider", "companyprovider"].includes(role))) {
        return new URL("/Provider/Dashboard/Index", window.location.origin).href;
    }
    if (roles.includes("client")) return new URL("/Client/AiChat/Index", window.location.origin).href;
    // Company employees reply from their email invitation and have no workspace.
    return homeUrl;
}
const syncAccountActions = () => window.TEAMLY.me().then(user => ({ user, signedIn: true })).catch(() => ({ user: null, signedIn: false }));
Promise.all([
    syncAccountActions(),
    window.TEAMLY.session.lastWorkspacePage().catch(() => null)
]).then(([{ user, signedIn }, lastWorkspacePage]) => {
    accountActions.forEach(action => {
        action.textContent = signedIn ? "Log Out" : "Log In";
        action.classList.toggle("is-signed-in", signedIn);
        action.href = signedIn ? homeUrl : loginUrl;
        action.setAttribute("aria-label", signedIn ? `Log out ${user.displayName}` : "Log in");
    });
    signupActions.forEach(action => {
        if (!signedIn) {
            action.classList.remove("nav-account");
            action.href = signupUrl;
            action.textContent = "Get Started";
            action.removeAttribute("aria-label");
            return;
        }

        const displayName = String(user.displayName || user.email || "My Account").trim();
        const initial = [...displayName][0]?.toLocaleUpperCase() || "U";
        action.classList.add("nav-account");
        action.href = workspaceUrlFor(user, lastWorkspacePage);
        action.setAttribute("aria-label", `Open ${displayName}'s account`);
        const avatar = document.createElement("span");
        avatar.className = "nav-account-avatar";
        avatar.setAttribute("aria-hidden", "true");
        avatar.textContent = initial;
        const name = document.createElement("span");
        name.className = "nav-account-name";
        name.textContent = displayName;
        action.replaceChildren(avatar, name);
    });
    window.dispatchEvent(new CustomEvent("teamly:auth-state", { detail: { user: signedIn ? user : null } }));
});
signupActions.forEach(action => action.addEventListener("click", async event => {
    if (!action.classList.contains("nav-account")) return;
    event.preventDefault();
    try {
        const user = await window.TEAMLY.me();
            const lastWorkspacePage = await window.TEAMLY.session.lastWorkspacePage().catch(() => null);
        window.location.assign(workspaceUrlFor(user, lastWorkspacePage));
    } catch {
        window.location.assign(loginUrl);
    }
}));
accountActions.forEach(action => action.addEventListener("click", async event => {
    const { signedIn } = await syncAccountActions();
    if (!signedIn) return;
    event.preventDefault();
    try { await window.TEAMLY.signOut(); } finally {
        window.location.assign(homeUrl);
    }
}));

// Mark the section/page this shared navigation points to when the page opens.
const currentUrl = new URL(window.location.href);
const isHomePage = currentUrl.pathname === "/";
const isAboutPage = currentUrl.pathname.toLowerCase() === "/about/index";
navItems.forEach((link) => {
    const targetUrl = new URL(link.href, window.location.href);
    const samePage = targetUrl.pathname.toLowerCase() === currentUrl.pathname.toLowerCase();
    const isCurrent = isAboutPage
        ? samePage && targetUrl.hash === "#about"
        : samePage && (currentUrl.hash ? targetUrl.hash === currentUrl.hash : (isHomePage && targetUrl.hash === "#home"));
    link.classList.toggle("active", isCurrent);
    if (isCurrent) link.setAttribute("aria-current", "page");
    else link.removeAttribute("aria-current");
});

// Navbar scroll effect
function handleScroll() {
    navbar.classList.toggle("scrolled", window.scrollY > 30);
}

window.addEventListener("scroll", handleScroll);

handleScroll();

// Open and close mobile menu
menuToggle.addEventListener("click", () => {
    const isOpen = navLinks.classList.toggle("show");

    menuToggle.classList.toggle("active", isOpen);
    menuToggle.setAttribute("aria-expanded", isOpen);
});

// Close menu when clicking a navigation link
navItems.forEach((link) => {
    link.addEventListener("click", () => {
        navItems.forEach((item) => {
            item.classList.remove("active");
            item.removeAttribute("aria-current");
        });

        link.classList.add("active");
        link.setAttribute("aria-current", "page");

        navLinks.classList.remove("show");
        menuToggle.classList.remove("active");
        menuToggle.setAttribute("aria-expanded", "false");
    });
});

// Close menu when clicking outside
document.addEventListener("click", (event) => {
    if (
        !navbar.contains(event.target) &&
        navLinks.classList.contains("show")
    ) {
        navLinks.classList.remove("show");
        menuToggle.classList.remove("active");
        menuToggle.setAttribute("aria-expanded", "false");
    }
});

// Close menu when pressing Escape
document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") {
        navLinks.classList.remove("show");
        menuToggle.classList.remove("active");
        menuToggle.setAttribute("aria-expanded", "false");
    }
});
}

