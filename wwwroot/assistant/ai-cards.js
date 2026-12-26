// Charts and action cards shared by Sara and the AI planner.
(() => {
    if (window.TEAMLY_AI) return;
    const css = document.createElement("link");
    css.rel = "stylesheet"; css.href = "/assistant/ai-cards.css?v=1"; document.head.append(css);

    const el = (tag, name, text) => {
        const node = document.createElement(tag);
        if (name) node.className = name;
        if (text != null) node.textContent = text;
        return node;
    };
    const tones = { pending: "#d2a941", accepted: "#3f7a52", rejected: "#b8645f", withdrawn: "#a9b5a8", expired: "#c79a7c",
        draft: "#c9d3c5", open: "#8fb98f", inprogress: "#d2a941", completed: "#2f5f41", cancelled: "#b8645f", gold: "#d2a941" };
    const palette = ["#3f7a52", "#d2a941", "#8fb98f", "#c98f86", "#6d97a0", "#b7c9a6", "#a67c52", "#2f5f41"];
    const amount = value => new Intl.NumberFormat("en-US", { maximumFractionDigits: 2 }).format(value);

    function figure(data, arabic) {
        const box = el("figure", "ai-figure");
        box.dir = arabic ? "rtl" : "ltr";
        box.append(el("figcaption", "", data.title));
        const points = data.points || [];
        const total = points.reduce((sum, point) => sum + point.value, 0);
        const unit = data.unit ? " " + data.unit : "";
        if (!total) {
            box.append(el("p", "ai-figure-empty", arabic ? "ما في بيانات لهلأ." : "No data yet."));
            return box;
        }
        const color = (point, index) => tones[point.tone] || palette[index % palette.length];
        if (data.kind === "donut") {
            const wrap = el("div", "ai-donut");
            const ns = "http://www.w3.org/2000/svg", around = 2 * Math.PI * 40;
            const svg = document.createElementNS(ns, "svg");
            svg.setAttribute("viewBox", "0 0 100 100"); svg.setAttribute("aria-hidden", "true");
            let offset = 0;
            points.forEach((point, index) => {
                if (!point.value) return;
                const length = point.value / total * around;
                const gap = points.filter(p => p.value).length > 1 ? 1.6 : 0;
                const ring = document.createElementNS(ns, "circle");
                for (const [key, value] of Object.entries({ cx: 50, cy: 50, r: 40, fill: "none", stroke: color(point, index), "stroke-width": 13,
                    "stroke-dasharray": `${Math.max(1, length - gap)} ${around}`, "stroke-dashoffset": -offset, transform: "rotate(-90 50 50)" })) ring.setAttribute(key, value);
                svg.append(ring); offset += length;
            });
            const middle = el("div", "ai-donut-total");
            middle.append(el("strong", "", amount(total)), el("span", "", arabic ? "المجموع" : "Total"));
            const chart = el("div", "ai-donut-chart"); chart.append(svg, middle);
            const legend = el("ul", "ai-legend");
            points.forEach((point, index) => {
                const row = el("li"), dot = el("i"); dot.style.background = color(point, index);
                row.append(dot, el("span", "", point.label), el("strong", "", `${amount(point.value)} · ${Math.round(point.value / total * 100)}%`));
                legend.append(row);
            });
            wrap.append(chart, legend); box.append(wrap);
        } else {
            const columns = data.kind === "columns";
            const top = Math.max(...points.map(point => point.value));
            const list = el("ul", columns ? "ai-columns" : "ai-bars");
            points.forEach((point, index) => {
                const row = el("li"), track = el("div", "ai-track"), bar = el("i");
                bar.style.setProperty("--size", Math.max(point.value ? 3 : 0, point.value / top * 100) + "%");
                bar.style.background = columns ? "" : color(point, 0);
                bar.style.animationDelay = index * 55 + "ms";
                track.append(bar);
                const label = el("span", "", point.label); label.dir = "auto";
                const value = el("strong", "", amount(point.value) + (columns ? "" : unit));
                row.append(...(columns ? [value, track, label] : [label, value, track]));
                list.append(row);
            });
            box.append(list);
            if (columns) box.append(el("p", "ai-figure-note", (arabic ? "المجموع: " : "Total: ") + amount(total) + unit));
        }
        return box;
    }

    async function run(steps) {
        let id;
        for (const step of steps) {
            // The second step of a booking uses the time slot reserved by the first one.
            let body = step.body == null ? undefined : JSON.parse(JSON.stringify(step.body), (key, value) => value === "$id" ? id : value);
            if (step.form && body) {
                const form = new FormData();
                Object.entries(body).forEach(([key, value]) => { if (value != null) [value].flat().forEach(item => form.append(key, item)); });
                body = form;
            }
            const result = await window.TEAMLY.request(step.path, { method: step.method, body, headers: { Accept: "application/json" } });
            id = result?.id ?? id;
        }
    }

    function action(card, arabic, done) {
        const box = el("section", "ai-action" + (card.danger ? " is-danger" : ""));
        box.dir = arabic ? "rtl" : "ltr";
        box.setAttribute("aria-label", card.title);
        box.append(el("strong", "ai-action-title", card.title));
        if (card.details.length) {
            const list = el("dl");
            for (const [label, value] of card.details) {
                const row = el("div"), text = el("dd", "", value); text.dir = "auto";
                row.append(el("dt", "", label), text); list.append(row);
            }
            box.append(list);
        }
        const buttons = el("div", "ai-action-buttons");
        const status = el("p", "ai-action-status"); status.setAttribute("role", "status");
        const openLink = text => { const link = el("a", "ai-confirm", text); link.href = card.link; return link; };
        if (!card.steps.length) {
            buttons.append(openLink(card.confirm)); box.append(buttons);
            return box;
        }
        const confirm = el("button", "ai-confirm", card.confirm); confirm.type = "button";
        const cancel = el("button", "ai-cancel", arabic ? "مش هلأ" : "Not now"); cancel.type = "button";
        const finish = (state, text) => { box.classList.add(state); buttons.remove(); status.textContent = text; };
        cancel.onclick = () => finish("is-cancelled", arabic ? "ما تغيّر إشي." : "Nothing was changed.");
        confirm.onclick = async () => {
            if (confirm.disabled) return;
            confirm.disabled = cancel.disabled = true;
            confirm.textContent = arabic ? "لحظة…" : "Working…"; status.textContent = "";
            try {
                await run(card.steps);
                finish("is-done", card.done);
                const next = el("div", "ai-action-buttons");
                if (card.link) next.append(openLink(arabic ? "فتح الصفحة" : "Open page"));
                const refresh = el("button", "ai-cancel", arabic ? "تحديث الصفحة" : "Refresh page"); refresh.type = "button";
                refresh.onclick = () => window.location.reload();
                next.append(refresh); box.append(next);
                done?.(card.done);
            } catch (error) {
                status.textContent = (arabic ? "ما زبطت: " : "This did not go through: ") + error.message;
                confirm.disabled = cancel.disabled = false; confirm.textContent = card.confirm;
            }
        };
        buttons.append(confirm, cancel); box.append(buttons, status);
        return box;
    }

    window.TEAMLY_AI = { figure, action };
})();
