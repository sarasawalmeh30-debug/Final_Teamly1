(() => {
    const form = document.getElementById("clientProfileForm");
    const status = document.getElementById("profileStatus");
    const saveButton = document.getElementById("saveProfile");
    const editButton = document.getElementById("editProfileButton");
    const cancelButton = document.getElementById("cancelProfileEdit");
    const profileActions = document.getElementById("profileActions");
    const profileCard = document.querySelector(".client-profile-card");
    const nameInput = document.getElementById("displayName");
    const locationInput = document.getElementById("location");
    const nameError = document.getElementById("displayNameError");
    const locationError = document.getElementById("locationError");
    let originalValues = null;

    function showIdentity() {
        const name = nameInput.value.trim();
        const words = name.split(/\s+/);
        const initials = words.length > 1 ? [words[0], words.at(-1)] : words;
        const title = document.getElementById("profileCardName");
        title.toggleAttribute("data-user-content", Boolean(name));
        title.textContent = name || "Your profile";
        document.getElementById("profileAvatar").textContent =
            initials.map(word => Array.from(word)[0]).join("").toUpperCase() || "?";
    }

    function showStatus(message, isError = false) {
        status.textContent = message;
        status.classList.toggle("is-error", isError);
        status.hidden = false;
        status.focus?.({ preventScroll: true });
    }

    function clearErrors() {
        nameError.textContent = "";
        locationError.textContent = "";
        [nameInput, locationInput].forEach(input => input.removeAttribute("aria-invalid"));
    }

    function setEditMode(enabled) {
        document.getElementById("displayNameValue").hidden = enabled;
        document.getElementById("locationValue").hidden = enabled;
        nameInput.hidden = !enabled;
        locationInput.hidden = !enabled;
        nameInput.readOnly = !enabled;
        locationInput.readOnly = !enabled;
        profileActions.hidden = !enabled;
        editButton.hidden = enabled;
        profileCard.classList.toggle("is-editing", enabled);
    }

    async function mountClientSidebar() {
        const response = await fetch("../sidebar_client/sidbar.html", { credentials: "same-origin", cache: "no-store" });
        if (!response.ok) throw new Error("Could not load the account navigation.");
        const host = document.getElementById("sidebar-container");
        host.innerHTML = await response.text();
        window.initializeSidebar?.();
    }

    async function loadProfile() {
        try {
            const user = await window.TEAMLY.me();
            if (!(user.roles || []).includes("Client")) {
                showStatus("This profile page is available to client accounts.", true);
                form.hidden = true;
                editButton.hidden = true;
                return;
            }

            await mountClientSidebar();
            const profile = await window.TEAMLY.request("/api/clients/me");
            nameInput.value = profile?.name || user.displayName || "";
            document.getElementById("displayNameValue").textContent = nameInput.value || "Not provided";
            showIdentity();
            document.getElementById("emailAddressValue").textContent = profile?.email || user.email || "Not provided";
            locationInput.value = profile?.location || "";
            document.getElementById("locationValue").textContent = locationInput.value || "Not added";
            if (!locationInput.value) {
                showStatus("Location was not added during registration. Select Edit Profile to add it before sending provider requests.");
            }
        } catch (error) {
            form.hidden = true;
            editButton.hidden = true;
            showStatus(error.message || "Sign in with a client account to update your profile.", true);
        }
    }

    editButton.addEventListener("click", () => {
        originalValues = { displayName: nameInput.value, location: locationInput.value };
        clearErrors();
        status.hidden = true;
        setEditMode(true);
        (locationInput.value ? nameInput : locationInput).focus();
    });

    cancelButton.addEventListener("click", () => {
        if (originalValues) {
            nameInput.value = originalValues.displayName;
            locationInput.value = originalValues.location;
        }
        clearErrors();
        setEditMode(false);
    });

    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (profileActions.hidden) return;
        clearErrors();
        status.hidden = true;

        const displayName = nameInput.value.trim();
        const location = locationInput.value.trim();
        let valid = true;
        if (!displayName) {
            nameError.textContent = "Enter your name.";
            nameInput.setAttribute("aria-invalid", "true");
            valid = false;
        }
        if (!location) {
            locationError.textContent = "Enter your city and country to send provider requests.";
            locationInput.setAttribute("aria-invalid", "true");
            valid = false;
        }
        if (!valid) {
            form.querySelector('[aria-invalid="true"]')?.focus();
            return;
        }

        saveButton.disabled = true;
        try {
            const saved = await window.TEAMLY.request("/api/clients/me", {
                method: "PUT",
                body: { displayName, location }
            });
            nameInput.value = saved.displayName || displayName;
            locationInput.value = saved.location || location;
            document.getElementById("displayNameValue").textContent = nameInput.value;
            showIdentity();
            document.getElementById("locationValue").textContent = locationInput.value;
            const sidebarName = document.querySelector("#sidebar-container .sidebar-profile-info h3");
            const sidebarAvatar = document.querySelector("#sidebar-container .sidebar-profile .avatar");
            if (sidebarName) sidebarName.textContent = nameInput.value;
            if (sidebarAvatar) sidebarAvatar.textContent = nameInput.value.trim().charAt(0).toUpperCase();
            originalValues = { displayName: nameInput.value, location: locationInput.value };
            setEditMode(false);
            showStatus("Your profile was saved. You can now continue with your provider request.");
        } catch (error) {
            showStatus(error.message || "Your profile could not be saved. Please try again.", true);
        } finally {
            saveButton.disabled = false;
        }
    });

    loadProfile();
})();
