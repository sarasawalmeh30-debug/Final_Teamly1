const registrationReturnTo = new URLSearchParams(window.location.search).get("returnTo");
if (registrationReturnTo === "../select_provider/select_provider.html") {
    const loginLink = document.querySelector(".register-login a");
    if (loginLink) loginLink.href += `?returnTo=${encodeURIComponent(registrationReturnTo)}`;
}
