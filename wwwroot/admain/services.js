(() => {
    "use strict";
    const $ = selector => document.querySelector(selector);
    const esc = value => String(value == null ? "" : value).replace(/[&<>"']/g, char => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[char]));
    const countLabel = count => `${count} ${count === 1 ? "provider" : "providers"}`;
    const icons = { Photography: "fa-camera", Videography: "fa-video-camera", Decoration: "fa-magic", "Event Planning": "fa-calendar", Venues: "fa-university" };
    const cards = $("#serviceCards"), search = $("#servicesSearch"), form = $("#addServiceForm");
    const deleteModal = $("#deleteServiceModal"), deleteName = $("#deleteServiceName"), confirmDelete = $("#confirmDeleteService");
    let serviceGroups = [], providers = [];
    let modalResolver = null, modalReturnFocus = null;

    function askDeleteConfirmation(name) {
        deleteName.textContent = name;
        modalReturnFocus = document.activeElement;
        deleteModal.hidden = false;
        document.body.classList.add("service-modal-open");
        confirmDelete.focus();
        return new Promise(resolve => { modalResolver = resolve; });
    }

    function closeDeleteModal(confirmed) {
        if (deleteModal.hidden) return;
        deleteModal.hidden = true;
        document.body.classList.remove("service-modal-open");
        if (modalResolver) { const resolve = modalResolver; modalResolver = null; resolve(confirmed); }
        if (modalReturnFocus?.isConnected) modalReturnFocus.focus();
    }

    deleteModal.addEventListener("click", event => {
        if (event.target === deleteModal || event.target.closest("[data-modal-cancel]")) closeDeleteModal(false);
    });
    confirmDelete.addEventListener("click", () => closeDeleteModal(true));
    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && !deleteModal.hidden) closeDeleteModal(false);
    });

    function render() {
        const query = search.value.trim().toLowerCase();
        const shown = serviceGroups.filter(group => !query || group.name.toLowerCase().includes(query) || group.providers.some(provider => provider.name.toLowerCase().includes(query)));
        $("#directoryCount").textContent = `${shown.length} of ${serviceGroups.length} services`;
        if (!shown.length) { cards.innerHTML = '<p class="services-state">No services or providers match your search.</p>'; return; }
        cards.innerHTML = shown.map(group => {
            const icon = icons[group.name] || "fa-th-list";
            const providerRows = group.providers.length
                ? group.providers.map(provider => `<div class="service-provider"><span class="provider-initial">${esc((provider.name || "P").trim().charAt(0).toUpperCase())}</span><span class="service-provider-name">${esc(provider.name)}</span><span class="service-provider-type">${esc(provider.type === "company" ? "Company" : "Individual")}</span></div>`).join("")
                : '<p class="service-empty">No providers currently offer this service.</p>';
            const action = !group.managed ? "" : group.isActive
                ? `<button class="service-delete-button" type="button" data-action="deactivate" data-id="${group.id}" data-name="${esc(group.name)}"><i class="fa fa-trash-o" aria-hidden="true"></i> Delete</button>`
                : `<button class="service-restore-button" type="button" data-action="restore" data-id="${group.id}" data-name="${esc(group.name)}"><i class="fa fa-undo" aria-hidden="true"></i> Restore</button>`;
            const status = group.managed ? `<span class="service-status ${group.isActive ? "is-active" : ""}">${group.isActive ? "Available for registration" : "Inactive"}</span>` : "";
            return `<article class="service-card ${group.managed && !group.isActive ? "is-inactive" : ""}"><div class="service-card-head"><span class="service-card-icon">${group.imageUrl ? `<img src="${esc(group.imageUrl)}" alt="">` : `<i class="fa ${icon}" aria-hidden="true"></i>`}</span><div class="service-card-title"><h3>${esc(group.name)}</h3>${status}</div><span class="service-provider-count"><i class="fa fa-users" aria-hidden="true"></i>${countLabel(group.providers.length)}</span></div><div class="service-provider-list">${providerRows}</div>${action ? `<div class="service-card-actions">${action}</div>` : ""}</article>`;
        }).join("");
    }

    async function load() {
        const [data, categories] = await Promise.all([
            window.TEAMLY_ADMIN_DATA.load(),
            window.TEAMLY.request("/api/admin/services")
        ]);
        providers = Array.isArray(data.providers) ? data.providers : [];
        const categoryByName = new Map();
        (Array.isArray(categories) ? categories : []).forEach(category => categoryByName.set(String(category.name).toLowerCase(), {
            imageUrl: category.imageUrl, id: category.id, name: category.name, description: category.description || "", isActive: category.isActive, managed: true,
            providers: providers.filter(provider => (Array.isArray(provider.services) ? provider.services : provider.service ? [provider.service] : []).some(service => String(service).toLowerCase() === String(category.name).toLowerCase()))
        }));
        // Preserve the original directory behavior: show provider service names too,
        // including legacy values that do not yet have a matching category record.
        const allServiceNames = new Set(Array.isArray(data.services) ? data.services : []);
        providers.forEach(provider => (Array.isArray(provider.services) ? provider.services : provider.service ? [provider.service] : []).forEach(service => { if (service) allServiceNames.add(String(service)); }));
        allServiceNames.forEach(name => {
            const key = String(name).toLowerCase();
            if (!categoryByName.has(key)) categoryByName.set(key, {
                id: null, name: String(name), description: "", isActive: true, managed: false,
                providers: providers.filter(provider => (Array.isArray(provider.services) ? provider.services : provider.service ? [provider.service] : []).some(service => String(service).toLowerCase() === key))
            });
        });
        serviceGroups = Array.from(categoryByName.values()).sort((a, b) => a.name.localeCompare(b.name));
        const active = serviceGroups.filter(group => !group.managed || group.isActive);
        const providerCount = new Set(serviceGroups.flatMap(group => group.providers.map(provider => provider.id || provider.name))).size;
        $("#servicesStats").innerHTML = `<div class="service-stat"><span class="service-stat-icon"><i class="fa fa-th-list" aria-hidden="true"></i></span><span class="service-stat-copy"><strong>${serviceGroups.length}</strong><span>Services listed</span></span></div><div class="service-stat"><span class="service-stat-icon"><i class="fa fa-users" aria-hidden="true"></i></span><span class="service-stat-copy"><strong>${providerCount}</strong><span>Providers offering services</span></span></div><div class="service-stat"><span class="service-stat-icon"><i class="fa fa-link" aria-hidden="true"></i></span><span class="service-stat-copy"><strong>${active.reduce((total, group) => total + group.providers.length, 0)}</strong><span>Service provider listings</span></span></div>`;
        render();
    }

    function message(text, isError = false) {
        const node = $("#serviceFormMessage"); node.textContent = text; node.classList.toggle("is-error", isError); node.classList.toggle("is-success", !isError && Boolean(text));
    }

    const image = form.elements.image;
    const preview = form.querySelector(".service-photo img");
    function clearPhoto() {
        if (preview.src) URL.revokeObjectURL(preview.src);
        preview.removeAttribute("src");
        preview.hidden = true;
    }
    image.addEventListener("change", () => {
        clearPhoto();
        const file = image.files[0];
        if (!file) return;
        if (file.size > 5 * 1024 * 1024 || !["image/jpeg","image/png","image/webp"].includes(file.type)) {
            image.value = "";
            message("Use a JPG, PNG or WEBP up to 5 MB.", true);
            return;
        }
        message("");
        preview.src = URL.createObjectURL(file);
        preview.hidden = false;
    });
    search.addEventListener("input", render);
    form.addEventListener("submit", async event => {
        event.preventDefault();
        const submit = form.querySelector('[type="submit"]'); submit.disabled = true; message("Adding service…");
        try {
            const created = await window.TEAMLY.request("/api/admin/services", { method: "POST", body: new FormData(form) });
            form.reset(); clearPhoto(); await load();
            message(`${created.name} is now on the homepage and in provider registration.`);
        } catch (error) { message(error.message || "Could not add the service.", true); }
        finally { submit.disabled = false; }
    });

    cards.addEventListener("click", async event => {
        const button = event.target.closest("button[data-action]"); if (!button) return;
        const { action, id, name } = button.dataset;
        if (action === "deactivate" && !await askDeleteConfirmation(name)) return;
        button.disabled = true;
        try {
            if (action === "deactivate") await window.TEAMLY.request(`/api/admin/services/${id}`, { method: "DELETE", body: {} });
            else await window.TEAMLY.request("/api/admin/services", { method: "POST", body: { name, description: serviceGroups.find(group => String(group.id) === id)?.description || "" } });
            await load(); message(action === "deactivate" ? `${name} was removed from new registrations.` : `${name} is available again.`);
        } catch (error) { message(error.message || "Could not update this service.", true); button.disabled = false; }
    });

    if (!window.TEAMLY_ADMIN_DATA?.load || !window.TEAMLY?.request) {
        cards.innerHTML = ""; $("#servicesError").textContent = "Service information could not be loaded. Check that the API client is available."; $("#servicesError").hidden = false; return;
    }
    load().catch(error => { console.error(error); cards.innerHTML = ""; $("#servicesError").textContent = "Service information could not be loaded. Please refresh and try again."; $("#servicesError").hidden = false; });
})();
