const registrationReturnTo = new URLSearchParams(window.location.search).get("returnTo");
if (["/Client/Marketplace/Index", "/Client/ProviderProfile/Index?resumeSelection=1"].includes(registrationReturnTo)) {
    const loginLink = document.querySelector(".register-login a");
    if (loginLink) loginLink.href += `?returnTo=${encodeURIComponent(registrationReturnTo)}`;
}
