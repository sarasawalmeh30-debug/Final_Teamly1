document.addEventListener("DOMContentLoaded", function () {
    const individualPanel = document.getElementById("individualRegistration");
    const companyPanel = document.getElementById("companyRegistration");
    const registrationTypeButtons = document.querySelectorAll("[data-registration-type]");
    const serviceSelect = document.getElementById("service");
    const serviceOrbitStage = document.getElementById("serviceOrbitStage");
    let serviceGlassCards = Array.from(document.querySelectorAll(".service-glass-card[data-service]"));
    let defaultCenterCard = serviceGlassCards.find(function (card) { return card.classList.contains("is-featured"); });
    const serviceIconRain = document.getElementById("serviceIconRain");
    const companyServicesCard = document.getElementById("companyServicesCard");
    const companyServicesCardList = document.getElementById("companyServicesCardList");
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
    let selectionVersion = 0;
    const serviceIcons = Object.assign(Object.create(null), {
        "Photography": "fa-camera",
        "Videography": "fa-video-camera",
        "Event Staff": "fa-users",
        "Event Planners": "fa-calendar-check-o",
        "Favors & Gifts": "fa-gift",
        "Decoration": "fa-pagelines",
        "Catering": "fa-birthday-cake",
        "Music & DJ": "fa-music",
        "Video Editing": "fa-film",
        "Venues & Halls": "fa-building",
        "Special Effects": "fa-magic",
        "cakes": "fa-birthday-cake"
    });
    function syncServiceCards() {
        const current = Array.from(serviceSelect.options).filter(option => option.value);
        serviceGlassCards.forEach(function (card) { card.remove(); });
        serviceGlassCards = current.map(function (item, index) {
            const name = item.value.trim();
            if (!name) return null;
            const card = document.createElement("div");
            card.className = "service-glass-card" + (index === 0 ? " is-featured" : "");
            card.dataset.service = name;
            const icon = document.createElement("i");
            icon.className = "fa " + (serviceIcons[name] || "fa-briefcase");
            icon.setAttribute("aria-hidden", "true");
            const label = document.createElement("span"); label.textContent = name;
            card.append(icon, label); serviceOrbitStage.insertBefore(card, companyServicesCard);
            serviceIcons[name] ||= "fa-briefcase";
            return card;
        }).filter(Boolean);
        activeCenter = null;
        defaultCenterCard = serviceGlassCards[0] || null;
        showServices([]);
    }

    function celebrateServiceCard(services) {
        serviceIconRain.replaceChildren();
        const validServices = services;
        validServices.forEach(function (service) { serviceIcons[service] ||= "fa-briefcase"; });
        if (!validServices.length) return;
        const isCompany = serviceOrbitStage.classList.contains("company-selection");
        const dropCount = isCompany ? Math.min(16, validServices.length * 2) : 10;
        for (let index = 0; index < dropCount; index += 1) {
            const serviceIndex = isCompany ? Math.floor(Math.random() * validServices.length) : 0;
            const piece = document.createElement("span");
            piece.className = "fa " + serviceIcons[validServices[serviceIndex]] + " service-icon-drop";
            piece.style.setProperty("--icon-x", (Math.random() * serviceOrbitStage.clientWidth * 0.96 - serviceOrbitStage.clientWidth * 0.48) + "px");
            piece.style.setProperty("--icon-top", (isCompany ? -52 + Math.random() * 44 : -24) + "px");
            piece.style.setProperty("--icon-drift", (Math.random() * 16 - 8) + "px");
            piece.style.setProperty("--icon-rotate", (Math.random() * 16 - 8) + "deg");
            piece.style.setProperty("--icon-delay", index * 300 + Math.random() * 180 + "ms");
            piece.style.setProperty("--icon-duration", 4200 + Math.random() * 1200 + "ms");
            piece.style.setProperty("--icon-color", index % 4 === 0 ? "#A88945" : "#527958");
            serviceIconRain.appendChild(piece);
        }
    }

    // Ten perimeter slots surround the two-row featured service.
    const capacity = 10;
    let perimeter = [], cursor = 0, activeCenter, pauseUntil = 0;
    const exchanges = new Map();

    function glide(card, from, entering) {
        const to = card.getBoundingClientRect();
        const dx = from.left + from.width/2 - to.left - to.width/2;
        const dy = from.top + from.height/2 - to.top - to.height/2;
        const distance = Math.hypot(dx,dy);
        if (distance < 2) return;
        // The opposite travel directions bend the paths to opposite sides.
        const arc = Math.min(distance * .34, serviceOrbitStage.clientWidth * .17);
        const scale = Math.min(from.width/to.width,from.height/to.height);
        const frame = (x,y,size) => 'translate(' + x + 'px,' + y + 'px) scale(' + size + ')';
        const animation = card.animate([
            {transform:frame(dx,dy,scale),opacity:1,zIndex:6},
            {transform:frame(dx/2-dy*arc/distance,dy/2+dx*arc/distance,.72),opacity:.94,zIndex:6,offset:.5},
            {transform:'none',opacity:entering ? 1 : .72,zIndex:6}
        ],{duration:680,easing:'cubic-bezier(.38,0,.18,1)'});
        exchanges.set(card,animation);
        animation.onfinish = () => exchanges.delete(card);
    }
    function showServices(names, company = false) {
        const version = ++selectionVersion;
        serviceIconRain.replaceChildren();
        const selected = new Set(names);
        const group = company && selected.size > 1;
        const center = group ? null : serviceGlassCards.find(card => selected.has(card.dataset.service)) || defaultCenterCard;
        const previous = activeCenter;
        const swap = previous && center && previous !== center && perimeter.includes(center);
        const animateSwap = swap && !reducedMotion.matches && serviceOrbitStage.offsetWidth;
        const origin = animateSwap && previous.getBoundingClientRect();
        const destination = animateSwap && !center.hidden && center.getBoundingClientRect();
        for (const animation of exchanges.values()) animation.cancel();
        exchanges.clear();
        activeCenter = center;
        companyServicesCard.hidden = !group;
        companyServicesCardList.replaceChildren();
        if (group) {
            const items = names.length > 3 ? [...names.slice(0,2), "+" + (names.length-2) + " more"] : names;
            for (const name of items) {
                const label = document.createElement("span");
                label.textContent = name;
                label.dir = "auto";
                companyServicesCardList.appendChild(label);
            }
        }
        serviceOrbitStage.classList.toggle("company-selection",company);
        serviceOrbitStage.classList.toggle("has-selection",selected.size > 0);
        if (swap) {
            const index = perimeter.indexOf(center);
            const slot = index < capacity ? index : cursor % capacity;
            if (slot !== index) perimeter[index] = perimeter[slot];
            perimeter[slot] = previous;
            pauseUntil = performance.now() + 1100;
        } else if (previous !== center || group) {
            perimeter = serviceGlassCards.filter(card => card !== center && !selected.has(card.dataset.service));
            cursor = 0;
        }
        for (const card of serviceGlassCards) {
            card.classList.toggle("is-featured",card === center);
            card.classList.toggle("is-winner",card === center && selected.size > 0);
            card.hidden = card !== center;
        }
        perimeter.slice(0,capacity).forEach((card,index) => {
            card.style.order = index;
            card.hidden = false;
        });
        if (animateSwap) {
            glide(center,destination || previous.getBoundingClientRect(),true);
            glide(previous,origin,false);
        }
        if (names.length && !reducedMotion.matches) {
            setTimeout(() => {
                if (version === selectionVersion) celebrateServiceCard(names);
            }, 650);
        }
    }
    document.addEventListener("teamly:services-loaded", syncServiceCards);
    if (serviceSelect.dataset.servicesLoaded) syncServiceCards();
    else showServices([]);
    // Swap only the contents of one slot so the other cards never cross paths.
    setInterval(() => {
        if (performance.now() < pauseUntil || document.hidden || reducedMotion.matches || !serviceOrbitStage.offsetWidth || perimeter.length <= capacity) return;
        const slot = cursor % capacity;
        const next = capacity + cursor % (perimeter.length - capacity);
        const outgoing = perimeter[slot], incoming = perimeter[next];
        outgoing.hidden = true;
        incoming.style.order = slot;
        incoming.hidden = false;
        perimeter[slot] = incoming;
        perimeter[next] = outgoing;
        cursor++;
    }, 4500);

    function highlightProvidedService(service) {
        showServices(service ? [service] : []);
    }
    function highlightCompanyServices(services) {
        showServices(services,true);
    }

    serviceSelect.addEventListener("change", function () {
        highlightProvidedService(serviceSelect.value);
    });

    registrationTypeButtons.forEach(function (button) {
        button.addEventListener("click", function () {
            const showIndividual = button.dataset.registrationType === "individual";
            individualPanel.hidden = !showIndividual;
            companyPanel.hidden = showIndividual;
            if (showIndividual) {
                highlightProvidedService(serviceSelect.value);
            } else {
                const selectedCompanyServices = Array.from(document.querySelectorAll("input[name='companyServices']:checked"))
                    .map(function (checkbox) { return checkbox.value; });
                highlightCompanyServices(selectedCompanyServices);
            }
            registrationTypeButtons.forEach(function (typeButton) {
                const isActive = typeButton === button;
                typeButton.classList.toggle("is-active", isActive);
                typeButton.setAttribute("aria-pressed", String(isActive));
            });
        });
    });

    const companyServiceDropdown = document.getElementById("companyServiceDropdown");
    const companyServiceTrigger = document.getElementById("companyServiceTrigger");
    const companyServiceMenu = document.getElementById("companyServiceMenu");
    const companyServiceSelection = document.getElementById("companyServiceSelection");
    const companyServiceHint = document.getElementById("companyServiceHint");
    const companyServiceCheckboxes = function () { return Array.from(companyServiceMenu.querySelectorAll("input[type='checkbox']")); };

    function closeCompanyServiceMenu() {
        companyServiceMenu.hidden = true;
        companyServiceTrigger.setAttribute("aria-expanded", "false");
    }

    companyServiceTrigger.addEventListener("click", function () {
        const isOpening = companyServiceMenu.hidden;
        companyServiceMenu.hidden = !isOpening;
        companyServiceTrigger.setAttribute("aria-expanded", String(isOpening));
    });
    companyServiceMenu.addEventListener("change", function (event) {
        if (!event.target.matches("input[type='checkbox']")) return;
            const selected = companyServiceCheckboxes()
                .filter(function (item) { return item.checked; })
                .map(function (item) { return item.value; });
            companyServiceSelection.textContent = selected.length ? selected.join(", ") : "Choose your services";
            if (selected.length) {
                companyServiceTrigger.classList.remove("input-invalid");
                companyServiceTrigger.setAttribute("aria-invalid", "false");
                companyServiceHint.classList.remove("field-error");
                companyServiceHint.textContent = "Choose one or more services.";
                companyFormMessage.textContent = "";
            }
            highlightCompanyServices(selected);
    });
    document.addEventListener("click", function (event) {
        if (!companyServiceDropdown.contains(event.target)) closeCompanyServiceMenu();
    });
    companyServiceDropdown.addEventListener("keydown", function (event) {
        if (event.key === "Escape") {
            closeCompanyServiceMenu();
            companyServiceTrigger.focus();
        }
    });

    const form = document.getElementById("providerRegisterForm");
    const companyForm = companyPanel;
    const companyFormMessage = document.getElementById("companyFormMessage");
    const companyFields = {
        name: document.getElementById("companyName"),
        representative: document.getElementById("companyRepresentative"),
        email: document.getElementById("companyEmail"),
        password: document.getElementById("companyPassword"),
        confirmPassword: document.getElementById("companyConfirmPassword"),
        phone: document.getElementById("companyPhone"),
        startingPrice: document.getElementById("companyStartingPrice"),
        pricingUnit: document.getElementById("companyPricingUnit"),
        pricingQuantity: document.getElementById("companyPricingQuantity"),
        location: document.getElementById("companyLocation")
    };
    const fields = {
        fullName: document.getElementById("fullName"),
        email: document.getElementById("email"),
        password: document.getElementById("password"),
        confirmPassword: document.getElementById("confirmPassword"),
        phone: document.getElementById("providerPhone"),
        service: document.getElementById("service"),
        startingPrice: document.getElementById("startingPrice"),
        pricingUnit: document.getElementById("pricingUnit"),
        pricingQuantity: document.getElementById("pricingQuantity"),
        location: document.getElementById("providerLocation")
    };
    const photosInput = document.getElementById("photos");
    const previewGrid = document.getElementById("photoPreviews");
    const dropZone = document.getElementById("dropZone");
    const photoUploadFrame = dropZone.closest(".media-upload-frame");
    const videoInput = document.getElementById("videoFile");
    const videoDropZone = document.getElementById("videoDropZone");
    const videoUploadFrame = videoDropZone.closest(".media-upload-frame");
    const selectedVideo = document.getElementById("selectedVideo");
    const selectedVideoName = document.getElementById("selectedVideoName");
    const removeVideo = document.getElementById("removeVideo");
    const companyPhotosInput = document.getElementById("companyPortfolioPhotos");
    const companyPhotoPreviews = document.getElementById("companyPhotoPreviews");
    const companyPhotoDropZone = document.getElementById("companyPhotoDropZone");
    const companyPhotosError = document.getElementById("companyPhotosError");
    const companyVideoInput = document.getElementById("companyPortfolioVideo");
    const companyVideoDropZone = document.getElementById("companyVideoDropZone");
    const companyVideoFrame = companyVideoDropZone.closest(".media-upload-frame");
    const companySelectedVideo = document.getElementById("companySelectedVideo");
    const companySelectedVideoName = document.getElementById("companySelectedVideoName");
    const companyVideoError = document.getElementById("companyVideoError");
    const companyRemoveVideo = document.getElementById("companyRemoveVideo");
    const formMessage = document.getElementById("formMessage");
    const allowedTypes = new Set(["image/jpeg", "image/png", "image/webp"]);
    let selectedFiles = [];
    let previewUrls = [];
    let companySelectedFiles = [];
    let companyPreviewUrls = [];

    function setError(id, message, control) {
        document.getElementById(id + "Error").textContent = message;
        if (control) {
            control.classList.toggle("input-invalid", Boolean(message));
            control.setAttribute("aria-invalid", String(Boolean(message)));
        }
    }

    function normalizePhone(value) {
        return String(value || "").replace(/\D/g, "");
    }

    Object.values(fields).forEach(function (field) {
        field.addEventListener("input", function () {
            field.classList.remove("input-invalid");
            field.removeAttribute("aria-invalid");
            const error = document.getElementById(field.id + "Error");
            if (error) error.textContent = "";
            formMessage.textContent = "";
        });
        field.addEventListener("change", function () {
            field.classList.remove("input-invalid");
            field.removeAttribute("aria-invalid");
            const error = document.getElementById(field.id + "Error");
            if (error) error.textContent = "";
            formMessage.textContent = "";
        });
    });

    function syncInputFiles() {
        const transfer = new DataTransfer();
        selectedFiles.forEach(function (file) { transfer.items.add(file); });
        photosInput.files = transfer.files;
    }

    function renderPreviews() {
        previewUrls.forEach(URL.revokeObjectURL);
        previewUrls = [];
        previewGrid.replaceChildren();
        selectedFiles.forEach(function (file, index) {
            const url = URL.createObjectURL(file);
            previewUrls.push(url);
            const item = document.createElement("div");
            item.className = "preview-item";
            const image = document.createElement("img");
            image.src = url;
            image.alt = file.name;
            const remove = document.createElement("button");
            remove.type = "button";
            remove.className = "remove-photo";
            remove.setAttribute("aria-label", "Remove " + file.name);
            remove.innerHTML = '<i class="fa fa-times" aria-hidden="true"></i>';
            remove.addEventListener("click", function () {
                selectedFiles.splice(index, 1);
                syncInputFiles();
                renderPreviews();
            });
            item.append(image, remove);
            previewGrid.append(item);
        });
        document.getElementById("photosError").textContent = "";
    }

    function addFiles(fileList) {
        const incoming = Array.from(fileList);
        const invalid = incoming.some(function (file) { return !allowedTypes.has(file.type); });
        if (invalid) {
            setError("photos", "Choose JPG, JPEG, PNG, or WEBP images only.", photosInput);
            return;
        }
        incoming.forEach(function (file) {
            if (!selectedFiles.some(function (existing) {
                return existing.name === file.name && existing.size === file.size && existing.lastModified === file.lastModified;
            })) selectedFiles.push(file);
        });
        syncInputFiles();
        renderPreviews();
        formMessage.textContent = "";
    }

    photosInput.addEventListener("change", function () { addFiles(photosInput.files); });

    function syncCompanyPhotoFiles() {
        const transfer = new DataTransfer();
        companySelectedFiles.forEach(function (file) { transfer.items.add(file); });
        companyPhotosInput.files = transfer.files;
    }

    function renderCompanyPhotoPreviews() {
        companyPreviewUrls.forEach(URL.revokeObjectURL);
        companyPreviewUrls = [];
        companyPhotoPreviews.replaceChildren();
        companySelectedFiles.forEach(function (file, index) {
            const url = URL.createObjectURL(file);
            companyPreviewUrls.push(url);
            const item = document.createElement("div");
            item.className = "preview-item";
            const image = document.createElement("img");
            image.src = url;
            image.alt = file.name;
            const remove = document.createElement("button");
            remove.type = "button";
            remove.className = "remove-photo";
            remove.setAttribute("aria-label", "Remove " + file.name);
            remove.innerHTML = '<i class="fa fa-times" aria-hidden="true"></i>';
            remove.addEventListener("click", function () {
                companySelectedFiles.splice(index, 1);
                syncCompanyPhotoFiles();
                renderCompanyPhotoPreviews();
            });
            item.append(image, remove);
            companyPhotoPreviews.append(item);
        });
        companyPhotosError.textContent = "";
        companyPhotosInput.removeAttribute("aria-invalid");
    }

    function addCompanyPhotoFiles(fileList) {
        const incoming = Array.from(fileList);
        if (incoming.some(function (file) { return !allowedTypes.has(file.type); })) {
            companyPhotosError.textContent = "Choose JPG, JPEG, PNG, or WEBP images only.";
            companyPhotosInput.setAttribute("aria-invalid", "true");
            syncCompanyPhotoFiles();
            return;
        }
        incoming.forEach(function (file) {
            if (!companySelectedFiles.some(function (existing) {
                return existing.name === file.name && existing.size === file.size && existing.lastModified === file.lastModified;
            })) companySelectedFiles.push(file);
        });
        syncCompanyPhotoFiles();
        renderCompanyPhotoPreviews();
    }

    companyPhotosInput.addEventListener("change", function () { addCompanyPhotoFiles(companyPhotosInput.files); });
    companyPhotoDropZone.addEventListener("keydown", function (event) {
        if (event.key === "Enter" || event.key === " ") { event.preventDefault(); companyPhotosInput.click(); }
    });
    ["dragenter", "dragover"].forEach(function (name) {
        companyPhotoDropZone.addEventListener(name, function (event) {
            event.preventDefault();
            companyPhotoDropZone.closest(".media-upload-frame").classList.add("is-dragging");
        });
    });
    ["dragleave", "drop"].forEach(function (name) {
        companyPhotoDropZone.addEventListener(name, function (event) {
            event.preventDefault();
            companyPhotoDropZone.closest(".media-upload-frame").classList.remove("is-dragging");
        });
    });
    companyPhotoDropZone.addEventListener("drop", function (event) { addCompanyPhotoFiles(event.dataTransfer.files); });

    dropZone.addEventListener("keydown", function (event) {
        if (event.key === "Enter" || event.key === " ") { event.preventDefault(); photosInput.click(); }
    });
    ["dragenter", "dragover"].forEach(function (name) {
        dropZone.addEventListener(name, function (event) { event.preventDefault(); dropZone.classList.add("is-dragging"); photoUploadFrame.classList.add("is-dragging"); });
    });
    ["dragleave", "drop"].forEach(function (name) {
        dropZone.addEventListener(name, function (event) { event.preventDefault(); dropZone.classList.remove("is-dragging"); photoUploadFrame.classList.remove("is-dragging"); });
    });
    dropZone.addEventListener("drop", function (event) { addFiles(event.dataTransfer.files); });

    function clearVideoError() {
        document.getElementById("videoFileError").textContent = "";
        videoInput.removeAttribute("aria-invalid");
    }

    function acceptVideo(file) {
        const extensions = { mp4: "video/mp4", mov: "video/quicktime", webm: "video/webm" };
        const extension = file.name.split(".").pop().toLowerCase();
        const expectedType = extensions[extension];
        return Boolean(expectedType && (!file.type || file.type === expectedType));
    }

    function setVideo(file) {
        if (!file) return;
        if (!acceptVideo(file)) {
            videoInput.value = "";
            selectedVideo.hidden = true;
            document.getElementById("videoFileError").textContent = "Choose a video in MP4, MOV, or WEBM format.";
            videoInput.setAttribute("aria-invalid", "true");
            return;
        }
        clearVideoError();
        selectedVideoName.textContent = file.name;
        selectedVideo.hidden = false;
        formMessage.textContent = "";
    }

    videoInput.addEventListener("change", function () {
        setVideo(videoInput.files && videoInput.files[0]);
    });
    videoDropZone.addEventListener("keydown", function (event) {
        if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            videoInput.click();
        }
    });
    ["dragenter", "dragover"].forEach(function (name) {
        videoDropZone.addEventListener(name, function (event) {
            event.preventDefault();
            videoDropZone.classList.add("is-dragging");
            videoUploadFrame.classList.add("is-dragging");
        });
    });
    ["dragleave", "drop"].forEach(function (name) {
        videoDropZone.addEventListener(name, function (event) {
            event.preventDefault();
            videoDropZone.classList.remove("is-dragging");
            videoUploadFrame.classList.remove("is-dragging");
        });
    });
    videoDropZone.addEventListener("drop", function (event) {
        const file = event.dataTransfer.files && event.dataTransfer.files[0];
        if (!file) return;
        const transfer = new DataTransfer();
        transfer.items.add(file);
        videoInput.files = transfer.files;
        setVideo(file);
    });
    removeVideo.addEventListener("click", function () {
        videoInput.value = "";
        selectedVideo.hidden = true;
        selectedVideoName.textContent = "";
        clearVideoError();
    });

    function setCompanyVideo(file) {
        if (!file) return;
        if (!acceptVideo(file)) {
            companyVideoInput.value = "";
            companySelectedVideo.hidden = true;
            companyVideoError.textContent = "Choose a video in MP4, MOV, or WEBM format.";
            companyVideoInput.setAttribute("aria-invalid", "true");
            return;
        }
        companyVideoError.textContent = "";
        companyVideoInput.removeAttribute("aria-invalid");
        companySelectedVideoName.textContent = file.name;
        companySelectedVideo.hidden = false;
        formMessage.textContent = "";
    }

    companyVideoInput.addEventListener("change", function () {
        setCompanyVideo(companyVideoInput.files && companyVideoInput.files[0]);
    });
    companyVideoDropZone.addEventListener("keydown", function (event) {
        if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            companyVideoInput.click();
        }
    });
    ["dragenter", "dragover"].forEach(function (name) {
        companyVideoDropZone.addEventListener(name, function (event) {
            event.preventDefault();
            companyVideoFrame.classList.add("is-dragging");
        });
    });
    ["dragleave", "drop"].forEach(function (name) {
        companyVideoDropZone.addEventListener(name, function (event) {
            event.preventDefault();
            companyVideoFrame.classList.remove("is-dragging");
        });
    });
    companyVideoDropZone.addEventListener("drop", function (event) {
        const file = event.dataTransfer.files && event.dataTransfer.files[0];
        if (!file) return;
        const transfer = new DataTransfer();
        transfer.items.add(file);
        companyVideoInput.files = transfer.files;
        setCompanyVideo(file);
    });
    companyRemoveVideo.addEventListener("click", function () {
        companyVideoInput.value = "";
        companySelectedVideo.hidden = true;
        companySelectedVideoName.textContent = "";
        companyVideoError.textContent = "";
        companyVideoInput.removeAttribute("aria-invalid");
    });

    form.addEventListener("submit", function (event) {
        event.preventDefault();
        formMessage.textContent = "";
        let valid = true;
        function fail(id, message, control) { setError(id, message, control); valid = false; }

        if (fields.fullName.value.trim().length < 2) fail("fullName", "Enter your full name.", fields.fullName);
        else setError("fullName", "", fields.fullName);

        if (!fields.email.validity.valid || !fields.email.value.trim()) fail("email", "Enter a valid email address.", fields.email);
        else setError("email", "", fields.email);

        const phoneDigits = normalizePhone(fields.phone.value);
        if (phoneDigits.length < 7 || phoneDigits.length > 15) fail("providerPhone", "Enter a valid phone number with 7 to 15 digits.", fields.phone);
        else setError("providerPhone", "", fields.phone);

        if (fields.password.value.length < 8) fail("password", "Use at least 8 characters.", fields.password);
        else setError("password", "", fields.password);

        if (!fields.confirmPassword.value || fields.confirmPassword.value !== fields.password.value) fail("confirmPassword", "Passwords do not match.", fields.confirmPassword);
        else setError("confirmPassword", "", fields.confirmPassword);

        if (!fields.service.value) fail("service", "Choose the service you offer.", fields.service);
        else setError("service", "", fields.service);

        if (fields.startingPrice.value === "" || !fields.startingPrice.validity.valid || Number(fields.startingPrice.value) < 0) {
            fail("startingPrice", "Enter a valid starting price of 0 JOD or more.", fields.startingPrice);
        } else setError("startingPrice", "", fields.startingPrice);

        if (!fields.pricingUnit.value) fail("pricingUnit", "Choose what your price covers.", fields.pricingUnit);
        else setError("pricingUnit", "", fields.pricingUnit);
        if (!Number.isInteger(Number(fields.pricingQuantity.value)) || Number(fields.pricingQuantity.value) < 1) fail("pricingQuantity", "Enter a whole quantity of at least 1.", fields.pricingQuantity);
        else setError("pricingQuantity", "", fields.pricingQuantity);

        if (fields.location.value.trim().length < 2) fail("providerLocation", "Enter at least one service location.", fields.location);
        else setError("providerLocation", "", fields.location);

        if (!selectedFiles.length) {
            document.getElementById("photosError").textContent = "Add at least one photo to your portfolio.";
            photosInput.setAttribute("aria-invalid", "true");
            valid = false;
        } else {
            document.getElementById("photosError").textContent = "";
            photosInput.removeAttribute("aria-invalid");
        }

        if (!valid) {
            formMessage.textContent = "Please review the highlighted fields.";
            const firstInvalid = form.querySelector("[aria-invalid='true']");
            if (firstInvalid) {
                if (firstInvalid === photosInput) dropZone.focus();
                else firstInvalid.focus();
            }
            return;
        }

        formMessage.textContent = "Please submit this form through the TEAMLY registration API.";
    });

    Object.values(companyFields).forEach(function (field) {
        ["input", "change"].forEach(function (eventName) {
            field.addEventListener(eventName, function () {
                field.classList.remove("input-invalid");
                field.removeAttribute("aria-invalid");
                const error = document.getElementById(field.id + "Error");
                if (error) error.textContent = "";
                companyFormMessage.textContent = "";
            });
        });
    });

    companyForm.addEventListener("submit", function (event) {
        event.preventDefault();
        companyFormMessage.textContent = "";
        const invalidControls = [];

        function validateCompanyField(field, isValid, message) {
            field.classList.toggle("input-invalid", !isValid);
            field.setAttribute("aria-invalid", String(!isValid));
            const error = document.getElementById(field.id + "Error");
            if (error) error.textContent = isValid ? "" : message;
            if (!isValid) invalidControls.push({ control: field, message: message });
        }

        validateCompanyField(companyFields.name, companyFields.name.value.trim().length >= 2, "Enter your company name.");
        validateCompanyField(companyFields.representative, companyFields.representative.value.trim().length >= 2, "Enter the authorized representative's name.");
        validateCompanyField(companyFields.email, Boolean(companyFields.email.value.trim()) && companyFields.email.validity.valid, "Enter a valid business email address.");
        const companyPhoneDigits = normalizePhone(companyFields.phone.value);
        validateCompanyField(companyFields.phone, companyPhoneDigits.length >= 7 && companyPhoneDigits.length <= 15, "Enter a valid phone number with 7 to 15 digits.");
        validateCompanyField(companyFields.password, companyFields.password.value.length >= 8, "Use at least 8 characters for the password.");
        validateCompanyField(companyFields.confirmPassword, Boolean(companyFields.confirmPassword.value) && companyFields.confirmPassword.value === companyFields.password.value, "Passwords do not match.");
        validateCompanyField(companyFields.startingPrice, companyFields.startingPrice.value !== "" && companyFields.startingPrice.validity.valid && Number(companyFields.startingPrice.value) >= 0, "Enter a valid starting price of 0 JOD or more.");
        validateCompanyField(companyFields.pricingUnit, Boolean(companyFields.pricingUnit.value), "Choose what your price covers.");
        validateCompanyField(companyFields.pricingQuantity, Number.isInteger(Number(companyFields.pricingQuantity.value)) && Number(companyFields.pricingQuantity.value) >= 1, "Enter a whole quantity of at least 1.");
        validateCompanyField(companyFields.location, companyFields.location.value.trim().length >= 2, "Enter at least one service location.");

        const selectedServices = companyServiceCheckboxes()
            .filter(function (checkbox) { return checkbox.checked; })
            .map(function (checkbox) { return checkbox.value; });
        companyServiceTrigger.classList.toggle("input-invalid", selectedServices.length === 0);
        companyServiceTrigger.setAttribute("aria-invalid", String(selectedServices.length === 0));
        if (!selectedServices.length) invalidControls.push({ control: companyServiceTrigger, message: "Choose at least one service." });

        if (!companySelectedFiles.length) {
            companyPhotosError.textContent = "Add at least one photo to your company portfolio.";
            companyPhotosInput.setAttribute("aria-invalid", "true");
            invalidControls.push({ control: companyPhotoDropZone, message: "Add at least one company portfolio photo." });
        } else {
            companyPhotosError.textContent = "";
            companyPhotosInput.removeAttribute("aria-invalid");
        }

        if (invalidControls.length) {
            companyServiceHint.classList.toggle("field-error", selectedServices.length === 0);
            companyServiceHint.textContent = selectedServices.length ? "Choose one or more services." : "Choose at least one service.";
            companyFormMessage.textContent = "Please review the highlighted company details.";
            invalidControls[0].control.focus();
            if (invalidControls[0].control === companyServiceTrigger) {
                companyServiceMenu.hidden = false;
                companyServiceTrigger.setAttribute("aria-expanded", "true");
            }
            return;
        }
        companyServiceHint.classList.remove("field-error");
        companyServiceHint.textContent = "Choose one or more services.";

        companyFormMessage.textContent = "Please submit this form through the TEAMLY registration API.";
    });
});

document.addEventListener("DOMContentLoaded", () => {
    const progress = document.querySelector(".registration-steps");
    if (!progress) return;
    const choices = document.querySelector(".registration-type");
    const heading = document.querySelector("#form-title");
    const subtitle = document.querySelector(".form-heading p");
    const initial = [heading.textContent, subtitle.textContent];
    function focusHeading() {
        heading.focus({preventScroll:true});
        heading.closest(".form-shell").scrollIntoView({block:"start"});
    }
    for (const choice of choices.querySelectorAll("[data-registration-type]")) {
        const company = choice.dataset.registrationType === "company";
        const panel = document.getElementById(company ? "companyRegistration" : "individualRegistration");
        const form = company ? panel : panel.querySelector("form");
        const pages = [...form.querySelectorAll(".wizard-page")];
        const submit = form.querySelector(".submit-button");
        const back = form.querySelector(".wizard-back");
        const finish = submit.innerHTML;
        const message = form.querySelector(".form-message");
        const last = pages.length - 1;
        let index = 0;
        function show(step) {
            index = step;
            choices.hidden = true;
            progress.hidden = false;
            heading.textContent = company ? "Company registration" : "Individual registration";
            subtitle.textContent = "Step " + (step+1) + " of " + pages.length;
            pages.forEach((page,i) => page.hidden = i !== step);
            [...progress.children].forEach((dot,i) => {
                dot.classList.toggle("done", i < step);
                if (step === i) dot.setAttribute("aria-current","step");
                else dot.removeAttribute("aria-current");
            });
            form.querySelector(".terms-note").hidden = step !== last;
            submit.innerHTML = step === last ? finish : 'Continue <i class="fa fa-arrow-right" aria-hidden="true"></i>';
            back.lastChild.textContent = step ? " Back" : " Account type";
            message.textContent = "";
            focusHeading();
        }
        choice.addEventListener("click", () => show(0));
        back.addEventListener("click", () => {
            if (submit.disabled) return;
            if (index) return show(index-1);
            panel.hidden = true;
            choices.hidden = false;
            progress.hidden = true;
            choice.classList.remove("is-active");
            choice.setAttribute("aria-pressed","false");
            [heading.textContent, subtitle.textContent] = initial;
            focusHeading();
            choice.focus({preventScroll:true});
        });
        form.wizard = {
            includes(id) { return index === last || pages[index].contains(document.getElementById(id)); },
            reveal(id) {
                const target = pages.findIndex(page => page.contains(document.getElementById(id)));
                if (target >= 0 && target !== index) show(target);
            },
            advance() {
                if (index === last) return false;
                show(index+1);
                return true;
            }
        };
    }
});
