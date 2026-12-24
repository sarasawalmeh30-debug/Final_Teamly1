document.addEventListener("DOMContentLoaded", () => {
const supportBack = document.getElementById("supportBack");
if (supportBack && document.referrer) {
    const previous = new URL(document.referrer);
    if (previous.origin === location.origin && /^\/client\/(?!help\/)[a-z]+\/index\/?$/i.test(previous.pathname)) {
        supportBack.href = previous.href;
    }
}

// Load the existing sidebar
async function loadSidebar() {
const container = document.getElementById("sidebar-container");

    if (!container) return;

    try {
        const response = await fetch("../sidebar_client/sidbar.html");

        if (!response.ok) {
            throw new Error("Sidebar HTML not found");
        }

        container.innerHTML = await response.text();

        if (!document.querySelector('link[data-teamly-sidebar-css]')) {
            const css = document.createElement("link");
            css.rel = "stylesheet";
            css.href = "../sidebar_client/sidbar.css";
            css.dataset.teamlySidebarCss = "true";
            document.head.appendChild(css);
        }

        if (!document.querySelector('script[data-teamly-sidebar-js]')) {
            const script = document.createElement("script");
            script.src = "../sidebar_client/sidbar.js";
            script.dataset.teamlySidebarJs = "true";
            script.onerror = () => {
                console.error("Sidebar JavaScript failed to load.");
            };
            document.body.appendChild(script);
        }
    } catch (error) {
        console.error("Sidebar error:", error);
        container.innerHTML = `
            <p style="padding:20px;color:#b00020;">
                Sidebar failed to load. Check the file paths.
            </p>`;
    }
}

loadSidebar();

// Allow project/provider details to be supplied through the page URL.
// Example: support.html?project=My%20Project&provider=Ahmad&service=Photography
const params = new URLSearchParams(window.location.search);

const projectName = params.get("project");
const providerName = params.get("provider");
const providerService = params.get("service");

if (projectName) {
    document.getElementById("project-name").textContent = projectName;
}

if (providerName) {
    document.getElementById("provider-name").textContent = providerName;
}

if (providerService) {
    document.getElementById("provider-service").textContent = providerService;
}

// Show the subject field only when Others is selected.
const issueType = document.getElementById("issue-type");
const contactEmail = document.getElementById("contact-email");
const otherSubjectGroup = document.getElementById("other-subject-group");
const otherSubject = document.getElementById("other-subject");

issueType.disabled = !contactEmail.validity.valid;
contactEmail.addEventListener("input", () => {
    const validEmail = contactEmail.validity.valid && contactEmail.value.trim() !== "";
    issueType.disabled = !validEmail;

    if (!validEmail) {
        issueType.value = "";
        otherSubjectGroup.classList.add("hidden");
        otherSubject.required = false;
        otherSubject.value = "";
    }
});

issueType.addEventListener("change", () => {
    const isOther = issueType.value === "Others";

    otherSubjectGroup.classList.toggle("hidden", !isOther);
    otherSubject.required = isOther;

    if (!isOther) {
        otherSubject.value = "";
    }
});

// Description character counter.
const description = document.getElementById("problem-description");
const descriptionCount = document.getElementById("description-count");

description.addEventListener("input", () => {
    descriptionCount.textContent = description.value.length;
});

// Submit support request.
const form = document.getElementById("support-form");
const formMessage = document.getElementById("form-message");
const submitButton = form.querySelector('button[type="submit"]');

form.addEventListener("submit", async (event) => {
    event.preventDefault();

    const selectedIssue = issueType.value;
    const email = contactEmail.value.trim();
    const subject = otherSubject.value.trim();
    const problemDescription = description.value.trim();

    if (!contactEmail.validity.valid || !email || !selectedIssue || !problemDescription || (selectedIssue === "Others" && !subject)) {
        formMessage.textContent = "Please complete all required fields.";
        formMessage.className = "form-message error";
        return;
    }

    const project = document.getElementById("project-name")?.textContent || params.get("project") || "";
    const provider = document.getElementById("provider-name")?.textContent || params.get("provider") || "";
    const context = [project && `Project: ${project}`, provider && `Provider: ${provider}`].filter(Boolean).join(" | ");
    const message = context ? `${problemDescription}\n\n${context}` : problemDescription;
    submitButton.disabled = true;
    submitButton.innerHTML = '<i class="fa fa-spinner fa-spin"></i> Sending…';
    try {
        await window.TEAMLY.request("/api/contact", { method: "POST", body: {
            name: email.split("@")[0], email,
            subject: selectedIssue === "Others" ? subject : selectedIssue,
            message, source: "Help Center"
        }});
        formMessage.textContent = "Your support request was sent. TEAMLY support can now review it.";
        formMessage.className = "form-message success";
        form.reset();
        issueType.disabled = true;
        otherSubjectGroup.classList.add("hidden");
        otherSubject.required = false;
        descriptionCount.textContent = "0";
    } catch (error) {
        formMessage.textContent = error.message || "Your message could not be sent. Please try again.";
        formMessage.className = "form-message error";
    } finally {
        submitButton.disabled = false;
        submitButton.innerHTML = '<i class="fa fa-paper-plane"></i> Submit Support Request';
    }
});

// The real support chat will need to be connected to a chat page/service.
document.getElementById("support-chat-btn").addEventListener("click", () => {
    window.TEAMLY.showNotice("Your support chat will be available once a Teamly support specialist connects with you.");
});

});
