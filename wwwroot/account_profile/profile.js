// The server renders and saves the profile. This only opens and closes the edit fields.
(() => {
    const form = document.getElementById("clientProfileForm");
    const status = document.getElementById("profileStatus");
    const editButton = document.getElementById("editProfileButton");
    const fields = ["displayName", "location"].map(id => ({
        input: document.getElementById(id), value: document.getElementById(id + "Value"), error: document.getElementById(id + "Error")
    }));
    const saved = fields.map(({ value }, index) => index && value.textContent === "Not added" ? "" : value.textContent);

    function setEditMode(enabled) {
        fields.forEach(({ input, value, error }) => {
            input.hidden = !enabled; value.hidden = enabled;
            error.textContent = ""; input.removeAttribute("aria-invalid");
        });
        document.getElementById("profileActions").hidden = !enabled;
        editButton.hidden = enabled;
        document.querySelector(".client-profile-card").classList.toggle("is-editing", enabled);
    }

    editButton.addEventListener("click", () => {
        status.hidden = true;
        setEditMode(true);
        fields.find(({ input }) => !input.value)?.input.focus() ?? fields[0].input.focus();
    });
    document.getElementById("cancelProfileEdit").addEventListener("click", () => {
        fields.forEach(({ input }, index) => { input.value = saved[index]; });
        setEditMode(false);
    });
    (form.querySelector('[aria-invalid="true"]') || (status.hidden ? null : status))?.focus({ preventScroll: true });
})();
