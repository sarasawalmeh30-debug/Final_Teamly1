document.addEventListener("DOMContentLoaded", () => {
const supportBack = document.getElementById("supportBack");
if (supportBack && document.referrer) {
    const previous = new URL(document.referrer);
    if (previous.origin === location.origin && /^\/client\/(?!help\/)[a-z]+\/index\/?$/i.test(previous.pathname)) {
        supportBack.href = previous.href;
    }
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

// The server checks and saves the request.
const form = document.getElementById("support-form");
form.addEventListener("submit", () => {
    const button = form.querySelector('button[type="submit"]');
    button.disabled = true;
    button.innerHTML = '<i class="fa fa-spinner fa-spin"></i> Sending…';
});
const formMessage = document.getElementById("form-message");
if (formMessage.textContent.trim()) formMessage.scrollIntoView({ block: "center" });

});
