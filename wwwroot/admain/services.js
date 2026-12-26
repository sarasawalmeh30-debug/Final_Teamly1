/* Services page: photo preview and the delete confirmation. Saving is done by the page's own forms. */
(() => {
    "use strict";
    const form = document.getElementById("addServiceForm");
    const message = document.getElementById("serviceFormMessage");
    const image = form.elements.image, preview = form.querySelector(".service-photo img");
    image.addEventListener("change", () => {
        if (preview.src) URL.revokeObjectURL(preview.src);
        preview.removeAttribute("src");
        preview.hidden = true;
        const file = image.files[0];
        const invalid = file && (file.size > 5 * 1024 * 1024 || !["image/jpeg", "image/png", "image/webp"].includes(file.type));
        message.textContent = invalid ? "Use a JPG, PNG or WEBP up to 5 MB." : "";
        message.classList.toggle("is-error", Boolean(invalid));
        if (invalid) image.value = "";
        else if (file) { preview.src = URL.createObjectURL(file); preview.hidden = false; }
    });
    form.addEventListener("submit", () => { form.querySelector("[type=submit]").disabled = true; message.textContent = "Adding service…"; });

    const modal = document.getElementById("deleteServiceModal"), confirm = document.getElementById("confirmDeleteService");
    let pending = null;
    function close() {
        modal.hidden = true;
        document.body.classList.remove("service-modal-open");
        pending?.querySelector("button").focus();
        pending = null;
    }
    document.addEventListener("submit", event => {
        if (!event.target.matches("[data-confirm-delete]")) return;
        event.preventDefault();
        pending = event.target;
        document.getElementById("deleteServiceName").textContent = pending.dataset.confirmDelete;
        modal.hidden = false;
        document.body.classList.add("service-modal-open");
        confirm.focus();
    });
    confirm.addEventListener("click", () => { confirm.disabled = true; pending.submit(); });
    modal.addEventListener("click", event => { if (event.target === modal || event.target.closest("[data-modal-cancel]")) close(); });
    document.addEventListener("keydown", event => { if (event.key === "Escape" && !modal.hidden) close(); });
})();
