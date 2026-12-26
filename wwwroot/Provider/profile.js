// The server renders and saves the profile. This opens the edit form and collects experience and portfolio changes.
(() => {
    "use strict";
    const form = document.getElementById("profileEditForm");
    const readView = document.getElementById("profileReadView");
    const editButton = document.getElementById("editProfileButton");
    const alertBox = document.getElementById("profileAlert");
    const experience = document.getElementById("experienceEditorList");
    const portfolio = document.getElementById("portfolioEditList");
    const fileInput = document.getElementById("portfolioFiles");
    const linkInput = document.getElementById("portfolioVideoUrl");
    let files = [], added = 0, dirty = false, timer;
    const markDirty = () => { dirty = true; };

    function say(message, isError = false) {
        clearTimeout(timer);
        alertBox.textContent = message;
        alertBox.classList.toggle("is-error", isError);
        alertBox.hidden = !message;
        if (message) {
            alertBox.scrollIntoView({ block: "nearest" });
            timer = setTimeout(() => { alertBox.hidden = true; }, 9000);
        }
    }

    editButton.addEventListener("click", () => {
        form.hidden = false; readView.hidden = true; editButton.hidden = true; alertBox.hidden = true;
        document.getElementById("editDisplayName").focus();
    });
    document.getElementById("cancelEditButton").addEventListener("click", async () => {
        const arabic = document.documentElement.lang.startsWith("ar");
        if (dirty && !await window.TEAMLY.showNotice(arabic ? "هل تريد تجاهل التغييرات غير المحفوظة في ملفك الشخصي؟" : "Discard your unsaved profile changes?", { confirm: true })) return;
        dirty = false;
        window.location.assign("/Provider/Profile/Index");
    });
    form.addEventListener("input", markDirty);
    window.addEventListener("beforeunload", event => { if (dirty) { event.preventDefault(); event.returnValue = ""; } });
    dirty = !form.hidden;

    // ---- Work experience
    const updateEmpty = () => { document.getElementById("experienceEditorEmpty").hidden = experience.children.length > 0; };
    document.getElementById("addExperienceButton").addEventListener("click", () => {
        const holder = document.createElement("div");
        holder.innerHTML = document.getElementById("experienceTemplate").innerHTML.replaceAll("NEW", "new" + added++);
        const row = holder.querySelector(".experience-editor-item");
        experience.append(row);
        row.querySelector("input[type=text]").focus();
        updateEmpty(); markDirty();
    });
    experience.addEventListener("click", event => {
        if (!event.target.closest(".remove-entry-button")) return;
        event.target.closest(".experience-editor-item").remove();
        updateEmpty(); markDirty();
    });

    // ---- Portfolio
    function hidden(name, value) {
        const input = document.createElement("input");
        input.type = "hidden"; input.name = name; input.value = value;
        return input;
    }
    function syncFiles() {
        const transfer = new DataTransfer();
        files.forEach(file => transfer.items.add(file));
        fileInput.files = transfer.files;
    }
    function addRow(title, preview, kind) {
        const row = document.createElement("div");
        row.className = "portfolio-edit-item";
        const thumb = document.createElement(preview ? "img" : "span");
        thumb.className = "portfolio-edit-thumb";
        if (preview) { thumb.src = preview; thumb.alt = ""; } else thumb.textContent = kind;
        const name = document.createElement("span");
        name.className = "portfolio-edit-name"; name.textContent = title;
        const remove = document.createElement("button");
        remove.type = "button"; remove.className = "remove-entry-button portfolio-remove-button"; remove.textContent = "Remove";
        row.append(thumb, name, remove);
        portfolio.append(row);
        markDirty();
        return row;
    }
    portfolio.addEventListener("click", event => {
        const row = event.target.closest(".portfolio-remove-button")?.closest(".portfolio-edit-item");
        if (!row) return;
        if (row.dataset.portfolio) portfolio.append(hidden("Removed", row.dataset.portfolio));
        if (row.file) { files = files.filter(file => file !== row.file); syncFiles(); }
        row.remove(); markDirty();
    });
    fileInput.addEventListener("change", () => {
        const chosen = [...fileInput.files];
        const megabyte = 1024 * 1024;
        const valid = file => /^image\/(jpeg|png|webp)$/.test(file.type) && file.size <= 10 * megabyte
            || /^video\/(mp4|quicktime|webm)$/.test(file.type) && file.size <= 50 * megabyte;
        const refused = chosen.find(file => !valid(file));
        if (refused) say(`Unsupported or oversized file: ${refused.name}. Use JPG, PNG, WEBP up to 10 MB or MP4, MOV, WEBM up to 50 MB.`, true);
        else for (const file of chosen) {
            files.push(file);
            addRow(file.name, file.type.startsWith("image/") ? URL.createObjectURL(file) : "", "Video").file = file;
        }
        syncFiles();
    });
    document.getElementById("addVideoLinkButton").addEventListener("click", () => {
        let url;
        try { url = new URL(linkInput.value.trim()); } catch { /* Shown below. */ }
        if (!url || !["http:", "https:"].includes(url.protocol)) {
            say("Enter a valid video link beginning with http:// or https://.", true);
            linkInput.focus();
            return;
        }
        addRow("Video link", "", "Link").append(hidden("Links", url.href));
        linkInput.value = "";
    });

    form.addEventListener("submit", event => {
        const field = id => document.getElementById(id);
        const price = field("editPrice"), quantity = field("editPricingQuantity");
        const problem = !field("editDisplayName").value.trim() ? ["editDisplayName", "Enter your full name or company name."]
            : !field("editLocation").value.trim() ? ["editLocation", "Enter your service location."]
            : !field("editService").value ? ["editService", "Choose a service."]
            : price && !price.validity.valid ? ["editPrice", "Enter a valid price of zero or more."]
            : price && !field("editPricingUnit").value ? ["editPricingUnit", "Choose what the price covers."]
            : quantity && (!quantity.value || !quantity.validity.valid) ? ["editPricingQuantity", "Enter a whole quantity of at least 1."] : null;
        if (problem) {
            event.preventDefault();
            say(problem[1], true);
            field(problem[0]).focus();
            return;
        }
        dirty = false;
    });

    // ---- Photo preview
    const lightbox = document.getElementById("portfolioLightbox");
    document.querySelectorAll("[data-photo]").forEach(button => button.addEventListener("click", () => {
        const image = document.createElement("img");
        image.src = button.dataset.photo;
        image.alt = button.querySelector("img").alt;
        document.getElementById("lightboxContent").replaceChildren(image);
        lightbox.showModal();
    }));
    document.getElementById("closeLightbox").addEventListener("click", () => lightbox.close());
    lightbox.addEventListener("click", event => { if (event.target === lightbox) lightbox.close(); });
})();
