window.setupTerms = function (form, host, company, saved = []) {
    if (!document.getElementById("flow-style")) {
        const css = document.createElement("link");
        css.id = "flow-style";
        css.rel = "stylesheet";
        css.href = "/js/fulfillment.css";
        document.head.append(css);
    }
    host.classList.add("flow");
    if (!document.getElementById("options-style")) {
        const css = document.createElement("link");
        css.id = "options-style";
        css.rel = "stylesheet";
        css.href = "/css/service-options.css";
        document.head.append(css);
    }
    const registration = host.hasAttribute("data-service-terms");
    const suggested = JSON.parse(document.getElementById("service-options")?.textContent || "{}");
    const editors = new Map();
    // Registration asks for prices right after the services. The other terms come in the last step.
    const priceHost = form.querySelector("[data-service-prices]");
    priceHost?.classList.add("flow");
    const icons = '<i class="fa fa-tag" aria-hidden="true"></i><span></span><small></small><i class="fa fa-angle-down" aria-hidden="true"></i>';
    function input(parent, key, label, value = "", type = "text", required = false) {
        const wrapper = document.createElement("label");
        const caption = document.createElement("span");
        caption.textContent = label;
        wrapper.append(caption);
        const el = document.createElement(type === "textarea" ? "textarea" : "input");
        if(type!=="textarea") el.type = type;
        el.dataset.field = key;
        el.required = required;
        el.dir = "auto";
        el.value = value ?? "";
        const examples = {
            Description: "E.g. Delivery, assembly and floral arrangements",
            Cancellation: "E.g. Cancel at least 48 hours before setup",
            Refund: "E.g. Full deposit refund for cancellations made 48 hours in advance",
            Delivery: "E.g. We deliver and install two hours before the event",
            Returns: "E.g. We collect the decorations at the venue when the rental ends",
            Care: "E.g. Keep decorations dry and away from heat",
            Late: "E.g. 5 JOD for each additional hour",
            Notes: "E.g. Please arrange parking for the setup team"
        };
        if (type === "textarea") el.placeholder = examples[key] || "";
        if (type === "number") {
            el.step = ["Quantity", "Capacity"].includes(key) ? 1 : 0.01;
            el.min = el.step;
        }
        wrapper.append(el);
        parent.append(wrapper);
        return el;
    }
    function styleRegistration(box, service, fields, add) {
        const { prices, money, data } = box;
        const summary = box.querySelector("summary");
        summary.innerHTML = '<i class="fa fa-file-text-o" aria-hidden="true"></i><span></span><small></small><i class="fa fa-angle-down" aria-hidden="true"></i>';
        summary.querySelector("span").textContent = service;
        const progress = summary.querySelector("small");
        const field = key => (money.querySelector('[data-field="'+key+'"]') || fields.querySelector('[data-field="'+key+'"]'));
        const price = field("Price"), deposit = field("Deposit"), unit = field("Fixed");
        price.placeholder = "0.00";
        price.max = "100000000";
        const priceName = price.parentElement.firstChild;
        price.parentElement.className = "terms-money";
        price.insertAdjacentHTML("afterend",'<b>JOD</b>');
        deposit.placeholder = "0.00";
        const group = document.createElement("div");
        group.className = "deposit-entry";
        deposit.parentElement.before(group);
        unit.parentElement.firstChild.remove();
        unit.setAttribute("aria-label","Deposit type");
        unit.options[0].textContent = "%";
        unit.options[1].textContent = "JOD";
        group.append(deposit.parentElement,unit.parentElement);
        const delivery = field("Override").parentElement;
        delivery.className = "full-row";
        delivery.firstChild.textContent = "How will you provide this service?";
        const preview = document.createElement("div");
        preview.className = "deposit-preview";
        preview.setAttribute("aria-live","polite");
        preview.innerHTML = '<div>Deposit <strong></strong></div><div>Remaining <strong></strong></div><div class="split-bar"><span></span></div>';
        money.append(preview);
        const help = document.createElement("small");
        help.className = "deposit-help";
        help.setAttribute("aria-live","polite");
        preview.before(help);
        function update() {
            const fixed = unit.value === "true";
            const byItem = box.perItem();
            prices.classList.toggle("by-item", byItem);
            // A base fee saved earlier stays editable. New by-item terms do not need one.
            const hide = byItem && !(data.PerItem && data.Price);
            if (hide && price.value) { price.dataset.kept = price.value; price.value = ""; }
            else if (!hide && price.parentElement.hidden && !price.value) price.value = price.dataset.kept || "";
            price.parentElement.hidden = hide;
            box.optionsTitle(byItem, !hide);
            priceName.textContent = byItem ? "Base price (optional)" : box.unit() === "hour" ? "Price per hour" : "Service price";
            price.required = !byItem;
            price.min = byItem ? 0 : 0.01;
            const amount = price.valueAsNumber;
            const value = deposit.valueAsNumber;
            deposit.max = !fixed ? "100" : byItem ? "100000000" : (price.value || "100000000");
            const cents = Math.round(amount*100);
            const due = fixed ? Math.round(value*100) : Math.round(cents*Math.round(value*100)/10000);
            const tooSmall = !byItem && amount>0 && value>0 && due===0;
            deposit.setCustomValidity(tooSmall ? "The deposit must be at least 0.01 JOD." : "");
            const invalid = deposit.value && !deposit.validity.valid;
            help.classList.toggle("is-error",!!invalid);
            help.textContent = invalid ? (deposit.validity.rangeOverflow ?
                (fixed ? "The deposit cannot exceed the service price." : "The deposit cannot exceed 100%.") :
                "Enter a positive deposit worth at least 0.01 JOD, with up to two decimal places.") :
                "";
            preview.hidden = byItem || !(amount>0 && value>0 && !invalid && price.validity.valid);
            help.hidden = !help.textContent;
            if (!preview.hidden) {
                const totals = preview.querySelectorAll("strong");
                totals[0].textContent = (due/100).toFixed(2) + " JOD";
                totals[1].textContent = ((cents-due)/100).toFixed(2) + " JOD";
                preview.querySelector("span").style.width = (due/cents*100)+"%";
            }
            for (const [part, label] of box.priceBox ? [[box, progress], [box.priceBox, box.priceBox.querySelector("summary small")]] : [[box, progress]]) {
                const required = [...part.querySelectorAll("[required]")];
                let done = required.filter(el=>el.value.trim() && el.validity.valid).length, all = required.length;
                // By item, at least one price is needed too.
                if (byItem && part.contains(prices)) { all++; if (box.hasItemPrice()) done++; }
                label.textContent = done===all ? "✓ Ready" : done+" / "+all+" filled";
            }
        }
        for (const part of box.priceBox ? [box, box.priceBox] : [box]) {
            part.addEventListener("input", e => {
                if (e.target.required && e.target.type !== "number") e.target.setCustomValidity("");
                update();
            });
            part.addEventListener("change", update);
        }
        update();
        const description = field("Description").parentElement;
        description.className = "full-row";
        description.insertAdjacentHTML("beforebegin", '<h4><i class="fa fa-list-alt"></i> Service policies</h4>');
        field("Description").placeholder = "What’s included in this price?";
        field("Cancellation").placeholder = "How far in advance can clients cancel?";
        field("Refund").placeholder = "When can clients get their deposit back?";
        const extras = document.createElement("details");
        extras.className = "optional-terms";
        extras.innerHTML = '<summary><i class="fa fa-plus"></i> Delivery, care &amp; other terms <small>Optional</small></summary>';
        const labels = ["Delivery","Returns","Care","Late","Notes"].map(key=>field(key).parentElement);
        extras.append(...labels);
        fields.append(extras);
        const fees = document.createElement("details");
        fees.className = "optional-terms fee-options";
        fees.innerHTML = '<summary><i class="fa fa-plus"></i> Damage &amp; loss fees <small>Optional</small></summary><p>Set a fee for each damaged or missing item.</p>';
        add.before(fees);
        fees.append(add);
        add.className = "add-condition";
        add.textContent = "+ Add condition";
    }
    // One list of what the provider sells: a name and a price. Clients are asked about guests, wishes and photos by TEAMLY.
    function optionsEditor(service, saved, changed) {
        const catalog = suggested[service] || suggested[""] || [];
        const section = document.createElement("section");
        section.className = "offer-options";
        function el(tag, className, text) {
            const node = document.createElement(tag);
            if (className) node.className = className;
            if (text) node.textContent = text;
            return node;
        }
        const title = el("h4");
        section.append(title);
        section.setTitle = (byItem, base) => {
            title.textContent = byItem ? "What do you offer, and for how much?" : "Extras (optional)";
            // A hall has its own full price, unless a price by the hour or a base price is paid too.
            for (const unit of section.querySelectorAll(".option-pick .option-price > span")) unit.textContent = byItem && !base ? "JOD" : "JOD extra";
        };
        section.setTitle(true);
        const row = (option, own, on, unit) => {
            const line = el("div", "offer-option");
            const price = el("input");
            price.type = "number"; price.min = 0; price.max = 1000000; price.step = 0.01; price.placeholder = "0";
            price.value = on && option.Price || "";
            price.setAttribute("aria-label", "Price in JOD");
            if (own) {
                const name = el("input", "option-name");
                name.type = "text"; name.maxLength = 80; name.required = true; name.dir = "auto";
                name.value = option.Label || ""; name.placeholder = "Name";
                name.setAttribute("aria-label", "Name");
                name.oninput = () => name.setCustomValidity("");
                line.append(name);
                line.label = () => name.value.trim();
                line.on = () => true;
            } else {
                const box = el("label", "option-switch");
                const check = el("input");
                check.type = "checkbox"; check.checked = on;
                box.append(check, el("span", "", option.Label));
                line.append(box);
                line.label = () => option.Label;
                line.on = () => check.checked;
                // Writing a price is enough to offer it.
                price.addEventListener("input", () => { if (price.value) check.checked = true; });
            }
            const cost = el("div", "option-price");
            cost.append(price);
            line.kind = option.Kind;
            if (unit === "choose") {
                const how = el("select");
                how.append(new Option("JOD each", "number"), new Option("JOD total", "extra"));
                how.value = option.Kind || "number";
                how.setAttribute("aria-label", "Price is for");
                how.onchange = () => line.kind = how.value;
                line.kind = how.value;
                cost.append(how);
            } else cost.append(el("span", "", unit));
            line.append(cost);
            if (own) {
                const remove = el("button", "option-remove", "×");
                remove.type = "button";
                remove.setAttribute("aria-label", "Remove");
                remove.onclick = () => { line.remove(); changed(); };
                line.append(remove);
            }
            line.price = () => Number(price.value) || 0;
            return line;
        };
        function addButton(host, text, make) {
            const add = el("button", "option-add", text);
            add.type = "button";
            add.onclick = () => { const line = make(); add.before(line); line.querySelector("input").focus(); changed(); };
            host.append(add);
        }
        // Halls are the one thing a client picks a single one of.
        const picks = [...catalog.filter(x => x.Kind === "choice"), ...(saved || []).filter(x => x.Kind === "choice" && !catalog.some(c => c.Label === x.Label))];
        const pickEditors = picks.map(preset => {
            const match = saved?.find(x => x.Kind === "choice" && x.Label === preset.Label);
            const host = el("div", "option-pick");
            const box = el("label", "option-switch");
            const check = el("input");
            check.type = "checkbox"; check.checked = !!match;
            box.append(check, el("span", "", preset.Label === "Hall" ? "I have more than one hall" : preset.Label));
            const list = el("div", "option-rows");
            const names = catalog.find(x => x.Label === preset.Label)?.Choices.map(x => x.Label) || [];
            for (const name of names) {
                const own = match?.Choices.find(x => x.Label === name);
                list.append(row(own || { Label: name }, false, match ? !!own : true, "JOD extra"));
            }
            for (const own of match?.Choices.filter(x => !names.includes(x.Label)) || []) list.append(row(own, true, true, "JOD extra"));
            addButton(list, preset.Label === "Hall" ? "+ Add a hall" : "+ Add", () => row({}, true, true, "JOD extra"));
            list.hidden = !match;
            check.addEventListener("change", () => list.hidden = !check.checked);
            host.append(box, list);
            section.append(host);
            return { preset, on: () => check.checked, lines: () => [...list.querySelectorAll(".offer-option")].filter(x => x.on()) };
        });
        const list = el("div", "option-rows");
        for (const preset of catalog.filter(x => ["number", "extra"].includes(x.Kind))) {
            const match = saved?.find(x => x.Label === preset.Label && x.Kind === preset.Kind);
            list.append(row(match || preset, false, !!match, preset.Kind === "number" ? "JOD each" : "JOD total"));
        }
        // The number of guests is the client's to say, so an old "Guests" price is not offered again.
        for (const own of (saved || []).filter(x => ["number", "extra"].includes(x.Kind) && x.Label !== "Guests"
            && !catalog.some(p => p.Label === x.Label && p.Kind === x.Kind))) list.append(row(own, true, true, "choose"));
        addButton(list, "+ Add your own", () => row({}, true, true, "choose"));
        section.append(list);

        const lines = () => [...list.children].filter(x => x.on?.());
        section.hasPick = () => pickEditors.some(x => x.on());
        section.hasPrice = () => [...lines(), ...pickEditors.filter(x => x.on()).flatMap(x => x.lines())].some(x => x.price() > 0);
        section.read = () => {
            const active = [...pickEditors.filter(x => x.on()).flatMap(x => x.lines()), ...lines()];
            for (const field of active.flatMap(line => [...line.querySelectorAll("input:not([type=checkbox])")])) {
                if (field.classList.contains("option-name")) field.setCustomValidity(field.value.trim() ? "" : "Fill in this field.");
                if (field.checkValidity()) continue;
                for (let d = field.closest("details"); d; d = d.parentElement.closest("details")) d.open = true;
                field.reportValidity();
                throw Error("Check the names and prices.");
            }
            const unique = items => new Set(items.map(x => x.Label.toLowerCase())).size === items.length;
            const result = [];
            for (const pick of pickEditors.filter(x => x.on())) {
                const choices = pick.lines().map(x => ({ Label: x.label(), Price: x.price() }));
                if (choices.length < 2 || !unique(choices)) throw Error(pick.preset.Label === "Hall" ? "Keep at least two halls with different names." : "Keep at least two different choices.");
                result.push({ Label: pick.preset.Label, Kind: "choice", Price: 0, Choices: choices });
            }
            result.push(...lines().map(x => ({ Label: x.label(), Kind: x.kind, Price: x.price() })));
            if (!unique(result)) throw Error("Use a different name for each item.");
            return result;
        };
        return section;
    }
    function editor(service) {
        const data = saved.find(t => t.Service === service) || {};
        const box = document.createElement("details");
        box.open = true;
        box.className = "flow-card";
        box.innerHTML = '<summary></summary><div class="flow-grid"></div>';
        box.querySelector("summary").textContent = service + " · Service terms";
        box.data = data;
        const fields = box.fields = box.querySelector(".flow-grid");
        // By item: the client pays for the chairs, photos or extras they choose. By package: one price for everything.
        const itemServices = ["Decoration", "Catering", "Favors & Gifts", "Photography", "Event Staff"];
        const legacyUnit = (host.dataset.unit || "package") + (host.dataset.quantity || "1");
        const legacy = data.Price != null && !data.PerItem && !data.Unit;
        const keepsUnit = legacy && !["package1", "hour1"].includes(legacyUnit);
        const pricing = document.createElement("fieldset");
        pricing.className = "pricing-mode full-row";
        pricing.innerHTML = '<legend>How do you charge?</legend>'
            + '<label><input type="radio" value="item"><span><strong>By item</strong></span></label>'
            + '<label><input type="radio" value="package"><span><strong>One package price</strong></span></label>'
            + '<label><input type="radio" value="hour"><span><strong>By the hour</strong></span></label>'
            + (keepsUnit ? '<label><input type="radio" value="current"><span><strong>Keep my current unit</strong><small><bdi>' + host.dataset.quantity + '</bdi> <span>' + host.dataset.unit + '</span></small></span></label>' : "");
        const modes = pricing.querySelectorAll("input");
        const group = "pricing-mode-" + Math.random().toString(36).slice(2);
        const start = data.Price == null ? (itemServices.includes(service) ? "item" : "package")
            : data.PerItem ? (!data.Price && data.Options?.some(x => x.Kind === "choice") ? "package" : "item") : data.Unit || (keepsUnit ? "current" : legacyUnit === "hour1" ? "hour" : "package");
        modes.forEach(mode => { mode.name = group; mode.checked = mode.value === start; });
        const mode = () => pricing.querySelector("input:checked").value;
        // With several halls, each hall has its own price, so one price for the whole service is not asked.
        box.perItem = () => mode() === "item" || mode() === "package" && options.hasPick();
        box.unit = () => !box.perItem() && ["package", "hour"].includes(mode()) ? mode() : null;
        const prices = box.prices = document.createElement("div");
        prices.className = "price-body";
        const money = box.money = document.createElement("div");
        money.className = "flow-grid money-grid";
        prices.append(pricing);
        input(money,"Price","Full service price (JOD)",data.Price,"number",true);
        input(money,"Deposit","Deposit",data.Deposit,"number",true);
        money.insertAdjacentHTML("beforeend", '<label>Deposit unit<select data-field="Fixed"><option value="false">Percentage</option><option value="true">Fixed JOD</option></select></label>');
        fields.insertAdjacentHTML("beforeend", '<label>Fulfillment<select data-field="Override" required><option value="" disabled>Choose how you provide this service</option><option value="0">Service only</option><option value="1">Delivery only</option><option value="2">Delivery & return</option></select></label>');
        money.querySelector("[data-field=Fixed]").value = String(!!data.Fixed);
        fields.querySelector("[data-field=Override]").value = data.Override ?? "";
        for (const [key,label] of Object.entries({Description:"What the price covers",Cancellation:"Cancellation policy",Refund:"Deposit refunds",Delivery:"Delivery terms",Returns:"Return & pickup",Care:"Care and responsibility",Late:"Late fees",Notes:"Additional notes"}))
            input(fields,key,label,data[key],"textarea",["Description","Cancellation","Refund"].includes(key));
        // Terms saved as one price plus an addition for each hall keep the same totals.
        const halls = start === "package" && !data.PerItem && data.Price && data.Options?.map(x => x.Kind !== "choice" ? x
            : { ...x, Choices: x.Choices.map(c => ({ ...c, Price: Math.round((data.Price + c.Price) * 100) / 100 })) });
        const options = optionsEditor(service, halls || data.Options, () => box.dispatchEvent(new Event("input")));
        if (service === "Venues & Halls") {
            box.capacity = document.createElement("div");
            box.capacity.className = "flow-grid capacity-grid";
            const seats = input(box.capacity, "Capacity", "How many guests does the hall fit?", data.Capacity, "number", true);
            seats.max = 100000;
            seats.placeholder = "300";
            pricing.before(box.capacity);
        }
        prices.append(options, money);
        box.optionsTitle = options.setTitle;
        box.hasItemPrice = options.hasPrice;
        if (priceHost) {
            const priceBox = box.priceBox = document.createElement("details");
            priceBox.className = "flow-card";
            priceBox.innerHTML = "<summary>" + icons + "</summary>";
            priceBox.querySelector("summary span").textContent = service;
            priceBox.append(prices);
        } else {
            fields.before(prices);
            prices.insertAdjacentHTML("afterbegin", '<h4><i class="fa fa-tag"></i> Pricing &amp; deposit</h4>');
        }
        box.readOptions = () => {
            const result = options.read();
            if (box.perItem() && !options.hasPrice()) {
                for (let d = prices.closest("details"); d; d = d.parentElement?.closest("details")) d.open = true;
                options.scrollIntoView({ block: "start" });
                throw Error("Add a price to at least one item.");
            }
            return result;
        };
        const add = document.createElement("button");
        add.type = "button";
        add.textContent = "+ Add compensation condition";
        box.append(add);
        if (registration) styleRegistration(box,service,fields,add);
        function rule(r = {}) {
            const line = document.createElement("div");
            line.className = "flow-grid rule";
            input(line,"Item","Item",r.Item,"text",true);
            input(line,"Damage","Condition (use Missing or مفقود for loss)",r.Damage,"text",true);
            input(line,"Description","Description",r.Description);
            input(line,"Fee","JOD per unit",r.Fee,"number",true);
            input(line,"Quantity","Maximum units",r.Quantity ?? 1,"number",true);
            const remove = document.createElement("button");
            remove.type = "button";
            remove.textContent = "Remove";
            remove.onclick = () => { line.remove(); box.dispatchEvent(new Event("input")); };
            line.append(remove);
            add.before(line);
            if (registration) {
                const item = line.querySelector('[data-field="Item"]');
                item.placeholder = "e.g. Chair";
                const damage = line.querySelector('[data-field="Damage"]');
                damage.parentElement.firstChild.textContent = "Condition";
                damage.placeholder = "e.g. Broken or Missing";
                line.querySelector('[data-field="Description"]').parentElement.className = "full-row";
                box.dispatchEvent(new Event("input"));
                item.focus();
            }
        }
        add.onclick = () => rule();
        (data.Rules || []).forEach(rule);
        return box;
    }
    function sync() {
        const names = saved.length ? saved.map(t => t.Service) : company
            ? Array.from(form.querySelectorAll("[name=companyServices]:checked"), item => item.value)
            : [form.querySelector("#service")?.value].filter(Boolean);
        host.replaceChildren();
        priceHost?.replaceChildren();
        for (const name of names) {
            if (!editors.has(name)) {
                const section = editor(name);
                if (registration) section.open = !host.childElementCount;
                if (section.priceBox) section.priceBox.open = !host.childElementCount;
                editors.set(name, section);
            }
            host.append(editors.get(name));
            if (priceHost) priceHost.append(editors.get(name).priceBox);
        }
    }
    form.addEventListener("change", e => {
        if (e.target.matches("#service,[name=companyServices]")) sync();
    });
    sync();
    function collect(node) {
        const data = {};
        for (const el of node.querySelectorAll("[data-field]")) {
            if (registration && el.required && el.type !== "number") el.setCustomValidity(el.value.trim() ? "" : "Fill in this field.");
            if (!el.checkValidity()) {
                for (let d=el.closest("details"); d; d=d.parentElement.closest("details")) d.open = true;
                el.reportValidity();
                throw Error("Check the highlighted service terms.");
            }
            const key = el.dataset.field;
            data[key] = key === "Fixed" ? el.value === "true" : key === "Override" && !el.value ? null :
                el.type === "number" || key === "Override" ? Number(el.value) : el.value.trim();
        }
        return data;
    }
    const active = () => { sync(); return Array.from(editors).filter(([,box]) => host.contains(box)); };
    // Lets the pricing step stop before the next one when a price is missing.
    host.checkPrices = () => active().forEach(([,box]) => { if (box.capacity) collect(box.capacity); box.readOptions(); collect(box.money); });
    host.readTerms = () => {
        return active().map(([Service,box]) => ({
            Service, ...(box.capacity ? collect(box.capacity) : {}), ...collect(box.money), ...collect(box.fields), Rules: Array.from(box.querySelectorAll(".rule"), collect), Options: box.readOptions(), PerItem: box.perItem(), Unit: box.unit()
        }));
    };
};