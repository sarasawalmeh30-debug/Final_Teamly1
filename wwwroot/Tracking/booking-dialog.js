(() => {
    const dialog = document.querySelector(".booking-dialog");
    if (!dialog || !dialog.showModal) return;
    const title = dialog.querySelector("#booking-title");
    const content = dialog.querySelector(".dialog-content");
    const nav = dialog.querySelector(".dialog-nav");
    const back = dialog.querySelector("[data-back]");
    const close = dialog.querySelector("[data-close]");
    const feedback = document.querySelector(".booking-feedback");
    let request, saving = false, previous, timer;

    // Print the document in normal page flow, outside the modal's scrolling layer.
    let printCopy;
    window.addEventListener("beforeprint",()=>{
        const copy = dialog.querySelector(".contract-copy");
        if(!dialog.open || !copy || printCopy) return;
        printCopy = document.createElement("main");
        printCopy.className = "flow print-booking";
        printCopy.append(copy.cloneNode(true));
        printCopy.querySelectorAll("details").forEach(detail=>detail.open=true);
        document.body.append(printCopy);
    });
    window.addEventListener("afterprint",()=>{
        printCopy?.remove();
        printCopy = null;
    });

    function message(text) {
        clearTimeout(timer);
        feedback.textContent = text;
        timer = setTimeout(() => feedback.textContent = "", 4500);
    }
    function reset() {
        request?.abort();
        content.replaceChildren();
        nav.replaceChildren();
        nav.hidden = true;
        back.hidden = !previous;
    }
    function dismiss() {
        if (saving) return;
        previous = null;
        reset();
        dialog.close();
    }
    close.onclick = dismiss;
    dialog.oncancel = e => { e.preventDefault(); dismiss(); };
    dialog.onclick = e => {
        if (e.target !== dialog) return;
        const box = dialog.getBoundingClientRect();
        if (e.clientX < box.left || e.clientX > box.right || e.clientY < box.top || e.clientY > box.bottom) dismiss();
    };

    function restore() {
        const state = previous;
        previous = null;
        reset();
        title.textContent = state.title;
        content.append(...state.nodes);
        nav.append(...state.buttons);
        nav.hidden = !nav.children.length;
        content.scrollTop = state.scroll;
        state.focus?.focus({preventScroll:true});
    }
    back.onclick = restore;

    function selectPanel(key) {
        if (key === "inspection") key = "activity";
        for (const button of nav.children) button.setAttribute("aria-pressed", button.dataset.key === key);
        content.querySelectorAll("[data-section]").forEach(section => section.hidden = section.dataset.section !== key && !(section.dataset.alsoShow === key));
        content.scrollTop = 0;
    }
    function providerOverview(el) {
        el.classList.add("provider-overview");
        const facts = el.querySelector(".agreement-main > section > .facts");
        facts?.parentElement.classList.add("booking-facts");
        const trip = el.querySelector(".agreement-main > .return-trip");
        if (trip) {
            const icon = document.createElement("i");
            icon.className = "fa fa-truck";
            icon.setAttribute("aria-hidden", "true");
            trip.querySelector("h2")?.prepend(icon);
        }
        const invoice = el.querySelector(".invoice");
        const lines = invoice.querySelector("dl");
        const total = lines?.querySelector(".grand dd");
        if (!total) return;
        const breakdown = document.createElement("details");
        breakdown.className = "payment-breakdown";
        const summary = document.createElement("summary");
        summary.textContent = "Price breakdown";
        const quantity = invoice.querySelector("h2 + p");
        const amount = document.createElement("strong");
        amount.textContent = "Total incl. fee · " + total.textContent;
        invoice.querySelector("h2").append(amount);
        const records = invoice.querySelector("details");
        breakdown.append(summary);
        if (quantity) breakdown.append(quantity);
        breakdown.append(lines);
        invoice.insertBefore(breakdown, records);
    }

    function booking(el, panel) {
        title.textContent = el.querySelector("nav span").textContent;
        el.querySelector("nav").remove();
        if (document.querySelector(".provider-jobs")) providerOverview(el);
        el.querySelector(".agreement-head")?.remove();
        el.querySelector(".invoice").dataset.section = "overview";
        const forms = el.querySelectorAll("form:not(.report-reply)");
        for (const section of el.querySelector(".agreement-main").children) {
            if (!section.dataset.section) section.dataset.section = section.matches("form") ? "actions" : "overview";
        }
        const terms = el.querySelector(".policies")?.closest("section");
        if (terms) terms.dataset.section = "agreements";
        const signing = !!el.querySelector('[name="ActionName"][value="Countersign"]');
        const sections = {overview:"Overview", agreements:"Agreements", activity:"Activity & photos"};
        const report = el.querySelector(".inspection-report");
        if (report) {
            report.dataset.section = "activity";
            sections.activity = "Inspection & activity";
            if (forms.length) {
                // Show the same inspection alongside decisions and signatures.
                const target = signing ? "agreements" : "actions";
                report.dataset.alsoShow = target;
            }
        }
        if (forms.length && !signing) sections.actions = el.querySelector(".case-tracking") ? "Review claim" : el.querySelector(".check-piece") ? "Inspect items" : report && el.querySelector("canvas") ? "Sign return" : "Next step";
        if (signing) {
            sections.agreements = "Review & sign";
            forms.forEach(form=>form.dataset.section="agreements");
        }
        if (el.querySelector(".case-messages")) sections.messages = "Messages";
        for (const [key,label] of Object.entries(sections)) {
            const button = document.createElement("button");
            button.type = "button";
            const icon = document.createElement("i");
            icon.className = "fa fa-" + ({overview:"th-large",agreements:"file-text-o",activity:"history",actions:"pencil-square-o",messages:"comments-o"})[key];
            icon.setAttribute("aria-hidden","true");
            button.append(icon, label);
            button.dataset.key = key;
            button.onclick = () => selectPanel(key);
            nav.append(button);
        }
        nav.hidden = false;
        content.append(el);
        el.dispatchEvent(new Event("booking:loaded",{bubbles:true}));
        selectPanel(panel === "inspection" || Object.hasOwn(sections,panel) ? panel : signing ? "agreements" : forms.length ? "actions" : "overview");
    }

    async function load(link,url) {
        const photo = url.pathname.startsWith("/Bookings/Proof/");
        const copy = url.searchParams.has("agreement");
        if (dialog.open && link.closest(".case-tracking") && link.dataset.panel === "inspection") {
            selectPanel("inspection");
            nav.querySelector('[data-key="activity"]')?.focus();
            return;
        }
        const target = url.hash === "#signature-form";
        if (target && previous?.nodes.some(n=>n.matches(".agreement-page"))) {
            restore();
            selectPanel("agreements");
            content.querySelector("#signature-form")?.scrollIntoView({block:"start"});
            return;
        }
        if (dialog.open && (photo || copy)) {
            previous = {nodes:[...content.children],buttons:[...nav.children],title:title.textContent,scroll:content.scrollTop,focus:link};
        } else previous = null;
        reset();
        title.textContent = photo ? "Delivery evidence" : copy ? "Agreement" : "Booking details";
        if (!dialog.open) dialog.showModal();
        close.focus({preventScroll:true});
        if (photo) {
            const img = new Image();
            img.alt = "Booking evidence";
            img.className = "evidence-full";
            img.src = url.href;
            content.append(img);
            return;
        }
        content.textContent = "Loading…";
        request = new AbortController();
        try {
            const response = await fetch(url,{signal:request.signal,cache:"no-store"});
            if (!response.ok) throw new Error();
            const doc = new DOMParser().parseFromString(await response.text(),"text/html");
            const el = doc.querySelector(copy ? ".contract-copy" : ".agreement-page");
            if (!el) throw new Error();
            content.replaceChildren();
            if (copy) {
                el.querySelector(".copy-tools a")?.remove();
                const tools = el.querySelector(".copy-tools");
                tools.querySelector("button").onclick = () => window.print();
                el.querySelector(".sheet header").append(tools);
                content.append(el);
            } else booking(el,link.dataset.panel);
            content.scrollTop = 0;
        } catch(error) {
            if (error.name === "AbortError") return;
            content.textContent = "Unable to open these details. ";
            const direct = document.createElement("a");
            direct.href = url.href;
            direct.dataset.direct = "true";
            direct.textContent = "Open full page";
            content.append(direct);
        }
    }

    document.addEventListener("click",e=>{
        const link = e.target.closest("a[href]");
        if (!link || link.dataset.direct || e.defaultPrevented || e.button || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        const url = new URL(link.href);
        if (url.origin !== location.origin) return;
        if (dialog.contains(link) && link.getAttribute("href")==="#signatures") {
            e.preventDefault();
            content.querySelector("#signatures")?.scrollIntoView({block:"start"});
            return;
        }
        if (!/^\/Bookings\/(Details|Proof)\/\d+\/?$/i.test(url.pathname)) return;
        e.preventDefault();
        if (!saving) load(link,url);
    });

    async function refresh(id,card) {
        const res = await fetch(location.href,{cache:"no-store"});
        const doc = new DOMParser().parseFromString(await res.text(),"text/html");
        const updated = doc.querySelector('main [data-booking="'+id+'"]');
        if (!res.ok || !updated || !card) throw new Error();
        card.replaceWith(updated);
        const heading = doc.querySelector(".tracking-intro");
        if (heading && !heading.matches(".dispatch-head")) document.querySelector(".tracking-intro")?.replaceWith(heading);
        updated.tabIndex = -1;
        updated.focus({preventScroll:true});
    }
    document.addEventListener("submit",async e=>{
        const form = e.target;
        if (e.defaultPrevented || !form.matches('form[action*="/Bookings/Advance/"],form.report-reply')) return;
        e.preventDefault();
        if (saving) return;
        saving = true;
        const id = form.closest("[data-booking]").dataset.booking;
        const card = document.querySelector('main [data-booking="'+id+'"]');
        const button = e.submitter || form.querySelector("button:not([type])");
        const old = button.textContent;
        button.disabled = close.disabled = true;
        button.textContent = "Saving…";
        const alert = form.querySelector("[role=alert]");
        if (alert) alert.textContent="";
        try {
            const response = await fetch(form.action,{method:"POST",body:new FormData(form)});
            const doc = new DOMParser().parseFromString(await response.text(),"text/html");
            const error = doc.querySelector("main > [role=alert]");
            if (error) throw new Error(error.textContent);
            if (!response.ok || !doc.querySelector('main [data-booking="'+id+'"]')) throw new Error("Check the booking status before trying again.");
            saving = false;
            const updatedPage = doc.querySelector(".agreement-page");
            const action = form.elements.ActionName?.value;
            const signNext = action==="Record inspection" &&
                updatedPage?.querySelector('[name="ActionName"][value="Sign agreement"]');
            if (signNext) {
                reset();
                booking(updatedPage,"actions");
                close.focus({preventScroll:true});
            } else dismiss();
            if (document.getElementById("important-inbox")) return;
            try {
                await refresh(id,card);
                if (!signNext) message(!action ? "Reply sent." : action==="Object" ? "Problem reported to TEAMLY admins. Agreement not signed." : "Booking updated.");
            } catch {
                message("Saved. Refresh to see the latest status.");
            }
        } catch(error) {
            if (alert) alert.textContent=error.message;
            else message(error.message);
        } finally {
            saving = button.disabled = close.disabled = false;
            button.textContent = old;
        }
    });
})();