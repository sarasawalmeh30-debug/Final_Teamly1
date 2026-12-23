window.setupTerms = function (form, host, company, saved = []) {
    if (!document.getElementById("flow-style")) {
        const css = document.createElement("link");
        css.id = "flow-style";
        css.rel = "stylesheet";
        css.href = "/js/fulfillment.css";
        document.head.append(css);
    }
    host.classList.add("flow");
    const registration = host.hasAttribute("data-service-terms");
    const editors = new Map();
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
            el.step = key === "Quantity" ? 1 : 0.01;
            el.min = el.step;
        }
        wrapper.append(el);
        parent.append(wrapper);
        return el;
    }
    function styleRegistration(box, service, fields, add) {
        const summary = box.querySelector("summary");
        summary.innerHTML = '<i class="fa fa-file-text-o" aria-hidden="true"></i><span></span><small></small><i class="fa fa-angle-down" aria-hidden="true"></i>';
        summary.querySelector("span").textContent = service;
        const progress = summary.querySelector("small");
        const field = key => fields.querySelector('[data-field="'+key+'"]');
        const price = field("Price"), deposit = field("Deposit"), unit = field("Fixed");
        price.placeholder = "0.00";
        price.max = "100000000";
        price.parentElement.firstChild.textContent = "Service price";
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
        fields.insertAdjacentHTML("afterbegin", '<h4><i class="fa fa-tag"></i> Pricing &amp; deposit</h4>');
        const preview = document.createElement("div");
        preview.className = "deposit-preview";
        preview.setAttribute("aria-live","polite");
        preview.innerHTML = '<div>Deposit <strong></strong></div><div>Remaining <strong></strong></div><div class="split-bar"><span></span></div>';
        delivery.before(preview);
        const help = document.createElement("small");
        help.className = "deposit-help";
        help.setAttribute("aria-live","polite");
        preview.before(help);
        function update() {
            const fixed = unit.value === "true";
            const amount = price.valueAsNumber;
            const value = deposit.valueAsNumber;
            deposit.max = fixed ? (price.value || "100000000") : "100";
            const cents = Math.round(amount*100);
            const due = fixed ? Math.round(value*100) : Math.round(cents*Math.round(value*100)/10000);
            const tooSmall = amount>0 && value>0 && due===0;
            deposit.setCustomValidity(tooSmall ? "The deposit must be at least 0.01 JOD." : "");
            const invalid = deposit.value && !deposit.validity.valid;
            help.classList.toggle("is-error",!!invalid);
            help.textContent = invalid ? (deposit.validity.rangeOverflow ?
                (fixed ? "The deposit cannot exceed the service price." : "The deposit cannot exceed 100%.") :
                "Enter a positive deposit worth at least 0.01 JOD, with up to two decimal places.") :
                "Choose % for a percentage or JOD for a fixed deposit.";
            preview.hidden = !(amount>0 && value>0 && !invalid && price.validity.valid);
            help.hidden = !preview.hidden;
            if (!preview.hidden) {
                const totals = preview.querySelectorAll("strong");
                totals[0].textContent = (due/100).toFixed(2) + " JOD";
                totals[1].textContent = ((cents-due)/100).toFixed(2) + " JOD";
                preview.querySelector("span").style.width = (due/cents*100)+"%";
            }
            const required = [...box.querySelectorAll("[required]")];
            const done = required.filter(el=>el.value.trim() && el.validity.valid).length;
            progress.textContent = done===required.length ? "✓ Ready" : done+" / "+required.length+" filled";
        }
        box.addEventListener("input", e => {
            if (e.target.required && e.target.type !== "number") e.target.setCustomValidity("");
            update();
        });
        box.addEventListener("change", update);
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
    function editor(service) {
        const data = saved.find(t => t.Service === service) || {};
        const box = document.createElement("details");
        box.open = true;
        box.className = "flow-card";
        box.innerHTML = '<summary></summary><div class="flow-grid"></div>';
        box.querySelector("summary").textContent = service + " · Service terms";
        const fields = box.querySelector(".flow-grid");
        input(fields,"Price","Full service price (JOD)",data.Price,"number",true);
        input(fields,"Deposit","Deposit",data.Deposit,"number",true);
        fields.insertAdjacentHTML("beforeend", '<label>Deposit unit<select data-field="Fixed"><option value="false">Percentage</option><option value="true">Fixed JOD</option></select></label><label>Fulfillment<select data-field="Override" required><option value="" disabled>Choose how you provide this service</option><option value="0">Service only</option><option value="1">Delivery only</option><option value="2">Delivery & return</option></select></label>');
        fields.querySelector("[data-field=Fixed]").value = String(!!data.Fixed);
        fields.querySelector("[data-field=Override]").value = data.Override ?? "";
        for (const [key,label] of Object.entries({Description:"What the price covers",Cancellation:"Cancellation policy",Refund:"Deposit refunds",Delivery:"Delivery terms",Returns:"Return & pickup",Care:"Care and responsibility",Late:"Late fees",Notes:"Additional notes"}))
            input(fields,key,label,data[key],"textarea",["Description","Cancellation","Refund"].includes(key));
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
        for (const name of names) {
            if (!editors.has(name)) {
                const section = editor(name);
                if (registration) section.open = !host.childElementCount;
                editors.set(name, section);
            }
            host.append(editors.get(name));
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
    host.readTerms = () => {
        sync();
        return Array.from(editors).filter(([,box]) => host.contains(box)).map(([Service,box]) => ({
            Service, ...collect(box.querySelector(".flow-grid")), Rules: Array.from(box.querySelectorAll(".rule"), collect)
        }));
    };
};