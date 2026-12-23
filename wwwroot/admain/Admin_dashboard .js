/* TEAMLY Admin Dashboard — behaviour. Data comes only from TEAMLY_ADMIN_DATA.load() (admin-data.js). */
(() => {
    "use strict";
 
    // Demo-level guard only: the project has no roles/backend, so real admin protection must be server-side.
    document.body.style.visibility = "hidden"; window.TEAMLY.me().then(user => { if (!user.roles?.includes("Admin")) throw new Error("Admin access required."); document.body.style.visibility = ""; }).catch(() => location.replace("../login/login.html"));
 
    const DAY = 864e5;
    const $ = (s, r = document) => r.querySelector(s);
    const $$ = (s, r = document) => [...r.querySelectorAll(s)];
    const esc = v => String(v == null ? "" : v).replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
    const num = n => Number(n).toLocaleString("en-US", { maximumFractionDigits: 2 });
    const money = (n, cur = "JOD") => num(n) + " " + cur;
    const when = iso => new Date(iso).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true });
    const sum = (a, f) => a.reduce((s, x) => s + f(x), 0);
    const cap = s => s.charAt(0).toUpperCase() + s.slice(1);
 
    const TYPE_LABEL = { client: "Client", individual: "Individual provider", company: "Company" };
    const BADGE = { active: "success", successful: "success", accepted: "success", completed: "success", new: "info", refunded: "info", pending: "pending", rejected: "error", failed: "error", cancelled: "error", expired: "muted", inactive: "muted" };
    const badge = s => `<span class="badge badge-${BADGE[s] || "muted"}">${esc(s === "pending" ? cap(s) : cap(s))}</span>`;
    const SECTION_OF = { reqStatus: "requests", provType: "providers", provCat: "providers", provStatus: "providers", signType: "signups", txStatus: "payments", projStatus: "projects", subStatus: "subscriptions" };
 
    const state = {
        data: null, range: 30,
        f: { reqStatus: "all", provType: "all", provCat: "all", provStatus: "all", signType: "all", txStatus: "all", projStatus: "all", subStatus: "all" },
        q: {}, expanded: {}, page: {}
    };
 
    /* ---------- period helpers ---------- */
    function win(k) {
        const now = Date.now(), r = state.range;
        if (r === 0) return k === 0 ? [0, now] : [0, 0];
        return [now - (k + 1) * r * DAY, now - k * r * DAY];
    }
    const inWin = (iso, w) => { const t = Date.parse(iso); return t >= w[0] && t <= w[1]; };
    const cur = list => list.filter(x => inWin(x.created, win(0)));
    const prev = list => list.filter(x => inWin(x.created, win(1)));
    function delta(c, p) {
        if (state.range === 0) return "";
        if (!p) return c ? `<span class="up">New this period</span>` : "";
        const d = Math.round((c - p) / p * 100);
        return `<span class="${d >= 0 ? "up" : "down"}">${d >= 0 ? "+" : ""}${d}%</span> vs previous period`;
    }
 
    /* ---------- derived data ---------- */
    function derive() {
        const d = state.data, r = state.range;
        const accounts = [...d.clients.map(c => ({ ...c, services: [] })), ...d.providers].sort((a, b) => Date.parse(b.created) - Date.parse(a.created));
        const fin = txs => {
            const ok = txs.filter(t => t.status === "successful");
            return { volume: sum(ok, t => t.amount), commission: sum(ok, t => t.commission), refunds: sum(txs.filter(t => t.status === "refunded"), t => t.amount), failed: txs.filter(t => t.status === "failed").length, pending: txs.filter(t => t.status === "pending").length };
        };
        const paidSubs = s => s.filter(x => x.status !== "pending" && x.price > 0);
        return {
            accounts, fin,
            txC: cur(d.transactions), txP: prev(d.transactions),
            reqC: cur(d.requests), reqP: prev(d.requests),
            projC: cur(d.projects), projP: prev(d.projects),
            subC: cur(d.subscriptions), subP: prev(d.subscriptions),
            subRev: s => sum(paidSubs(s), x => x.price),
            inds: d.providers.filter(p => p.type === "individual"), cos: d.providers.filter(p => p.type === "company"),
            span: r === 0 ? 90 : r
        };
    }
 
    /* ---------- generic table with search, filter, View all + pagination ---------- */
    const PAGE = 8, PREVIEW = 5;
    function table(key, rows, cols, opts = {}) {
        const host = $("#tbl-" + key); if (!host) return;
        const q = (state.q[key] || "").toLowerCase().trim();
        let list = rows;
        if (q) list = rows.filter(r => (opts.text ? opts.text(r) : JSON.stringify(r)).toLowerCase().includes(q));
        if (!list.length) { host.innerHTML = `<div class="tbl-wrap"><div class="empty">${esc(q ? "No results match your search." : opts.empty || "Nothing to show for this period.")}</div></div>`; return; }
        const exp = !!state.expanded[key];
        const pages = Math.max(1, Math.ceil(list.length / PAGE));
        const pg = Math.min(state.page[key] || 1, pages);
        const shown = exp ? list.slice((pg - 1) * PAGE, pg * PAGE) : list.slice(0, PREVIEW);
        host.innerHTML = `<div class="tbl-wrap"><table><thead><tr>${cols.map(c => `<th scope="col">${esc(c.h)}</th>`).join("")}</tr></thead><tbody>${
            shown.map(r => `<tr>${cols.map(c => `<td>${c.f(r)}</td>`).join("")}</tr>`).join("")}</tbody></table></div>
            <div class="tbl-foot"><span>Showing ${shown.length} of ${list.length}</span>
            ${exp ? `<div class="pager"><button type="button" data-pg="${key}:-1" ${pg <= 1 ? "disabled" : ""}>Previous</button><span>Page ${pg} of ${pages}</span><button type="button" data-pg="${key}:1" ${pg >= pages ? "disabled" : ""}>Next</button></div>` : ""}
            ${list.length > PREVIEW ? `<button class="btn btn-outline" type="button" data-expand="${key}">${exp ? "Show less" : opts.viewAll || "View all"}</button>` : ""}</div>`;
    }
    const detailBtn = (kind, id) => `<button class="link-btn" type="button" data-detail="${kind}:${esc(id)}">Details</button>`;
    const chips = a => a.map(s => `<span class="chip">${esc(s)}</span>`).join("") || "—";
 
    /* ---------- render ---------- */
    function kpi(o) {
        return `<button class="kpi" type="button" data-act="${o.act}"><span class="kpi-top"><i class="fa ${o.icon}" aria-hidden="true"></i>${esc(o.label)}</span><span class="kpi-value">${o.value}</span><span class="kpi-sub">${o.sub || "&nbsp;"}</span></button>`;
    }
    function renderKpis(D) {
        const { fin } = D, fC = fin(D.txC), fP = fin(D.txP), d = state.data, r = state.range;
        const subRevC = D.subRev(D.subC), subRevP = D.subRev(D.subP);
        $("#kpiMain").innerHTML = [
            kpi({ label: "Payment volume", icon: "fa-credit-card", value: money(fC.volume), sub: delta(fC.volume, fP.volume), act: "txStatus:successful" }),
            kpi({ label: "TEAMLY commission (15%)", icon: "fa-percent", value: money(fC.commission), sub: delta(fC.commission, fP.commission), act: "txStatus:successful" }),
            kpi({ label: "Subscription revenue", icon: "fa-id-card-o", value: money(subRevC, "USD"), sub: delta(subRevC, subRevP), act: "subStatus:all" })
        ].join("");
        const newIn = list => r === 0 ? "" : `+${cur(list).length} this period`;
        const rq = s => D.reqC.filter(x => x.status === s).length;
        $("#kpiGrid").innerHTML = [
            kpi({ label: "Clients", icon: "fa-users", value: num(d.clients.length), sub: newIn(d.clients), act: "signType:client" }),
            kpi({ label: "Individual providers", icon: "fa-user-o", value: num(D.inds.length), sub: newIn(D.inds), act: "provType:individual" }),
            kpi({ label: "Companies", icon: "fa-building-o", value: num(D.cos.length), sub: newIn(D.cos), act: "provType:company" }),
            kpi({ label: "Projects", icon: "fa-folder-open-o", value: num(D.projC.length), sub: delta(D.projC.length, D.projP.length), act: "projStatus:all" }),
            kpi({ label: "Active projects", icon: "fa-play-circle-o", value: num(D.projC.filter(p => p.status === "active").length), act: "projStatus:active" }),
            kpi({ label: "Requests", icon: "fa-inbox", value: num(D.reqC.length), sub: delta(D.reqC.length, D.reqP.length), act: "reqStatus:all" }),
            kpi({ label: "Pending requests", icon: "fa-clock-o", value: num(rq("pending")), sub: `${rq("new")} new`, act: "reqStatus:pending" }),
            kpi({ label: "Expired requests", icon: "fa-hourglass-end", value: num(rq("expired")), act: "reqStatus:expired" })
        ].join("");
    }
 
    function statCards(el, items, key) {
        $(el).innerHTML = items.map(i => i.act
            ? `<button class="stat ${state.f[key] === i.v ? "is-on" : ""}" type="button" data-act="${i.act}"><b>${i.n}</b><span>${esc(i.l)}</span></button>`
            : `<div class="stat"><b>${i.n}</b><span>${esc(i.l)}</span></div>`).join("");
    }
 
    function renderRequests(D) {
        const L = ["new", "pending", "accepted", "rejected", "expired"];
        statCards("#reqStatusGrid", [{ l: "All requests", n: D.reqC.length, act: "reqStatus:all", v: "all" }, ...L.map(s => ({ l: cap(s), n: D.reqC.filter(r => r.status === s).length, act: "reqStatus:" + s, v: s }))], "reqStatus");
        const rows = D.reqC.filter(r => state.f.reqStatus === "all" || r.status === state.f.reqStatus).sort((a, b) => Date.parse(b.created) - Date.parse(a.created));
        table("requests", rows, [
            { h: "Request", f: r => `${esc(r.id)}<small>${esc(r.project)}</small>` },
            { h: "Client", f: r => esc(r.client) }, { h: "Provider", f: r => esc(r.provider) },
            { h: "Service", f: r => esc(r.service) }, { h: "Status", f: r => badge(r.status) },
            { h: "Created", f: r => when(r.created) }
        ], { text: r => [r.id, r.project, r.client, r.provider, r.service, r.status].join(" "), viewAll: "View all requests" });
    }
 
    function renderProviders(D) {
        const d = state.data, P = d.providers;
        statCards("#provStats", [
            { l: "Individual providers", n: D.inds.length, act: "provType:individual", v: "individual" }, { l: "Companies", n: D.cos.length, act: "provType:company", v: "company" },
            { l: "Active", n: P.filter(p => p.status === "active").length, act: "provStatus:active", v: "active" },
            { l: "Inactive", n: P.filter(p => p.status === "inactive").length, act: "provStatus:inactive", v: "inactive" },
            { l: "Awaiting approval", n: P.filter(p => p.status === "pending").length, act: "provStatus:pending", v: "pending" }
        ], "provStatus");
        const cats = window.TEAMLY_ADMIN_DATA.services, counts = cats.map(c => P.filter(p => p.services.includes(c)).length), max = Math.max(1, ...counts);
        $("#provCats").innerHTML = cats.map((c, i) => `<button class="hbar ${state.f.provCat === c ? "is-on" : ""}" type="button" data-act="provCat:${esc(c)}"><span>${esc(c)}</span><em><i style="width:${counts[i] / max * 100}%"></i></em><b>${counts[i]}</b></button>`).join("");
        const sel = $("#provCatSelect"); if (!sel.options.length) sel.innerHTML = `<option value="all">All services</option>` + cats.map(c => `<option>${esc(c)}</option>`).join("");
        const f = state.f;
        const rows = P.filter(p => (f.provType === "all" || p.type === f.provType) && (f.provCat === "all" || p.services.includes(f.provCat)) && (f.provStatus === "all" || p.status === f.provStatus));
        table("providers", rows, [
            { h: "Name", f: r => esc(r.name) }, { h: "Type", f: r => TYPE_LABEL[r.type] }, { h: "Services", f: r => chips(r.services) },
            { h: "Status", f: r => r.status === "pending" ? `<span class="badge badge-pending">Awaiting approval</span>` : badge(r.status) },
            { h: "Joined", f: r => when(r.created) }, { h: "", f: r => detailBtn("provider", r.id) }
        ], { text: r => [r.name, r.type, r.services.join(" "), r.status].join(" "), viewAll: "View all providers" });
    }
 
    function renderSignups(D) {
        const rows = D.accounts.filter(a => state.f.signType === "all" || a.type === state.f.signType);
        table("signups", rows, [
            { h: "Name", f: r => esc(r.name) }, { h: "Account type", f: r => TYPE_LABEL[r.type] },
            { h: "Registered", f: r => when(r.created) }, { h: "Status", f: r => r.status === "pending" ? `<span class="badge badge-pending">Awaiting approval</span>` : badge(r.status) },
            { h: "Services", f: r => chips(r.services || []) }, { h: "", f: r => detailBtn(r.type === "client" ? "client" : "provider", r.id) }
        ], { text: r => [r.name, r.type].join(" "), viewAll: "View all accounts" });
    }
 
    function renderPayments(D) {
        const F = D.fin(D.txC), d = state.data;
        statCards("#finStats", [
            { l: "Payment volume", n: money(F.volume) }, { l: "Commission revenue", n: money(F.commission) },
            { l: "Subscription revenue", n: money(D.subRev(D.subC), "USD") }, { l: "Provider payouts", n: "Not tracked" },
            { l: "Refunds", n: money(F.refunds), act: "txStatus:refunded", v: "refunded" }, { l: "Failed transactions", n: F.failed, act: "txStatus:failed", v: "failed" },
            { l: "Pending transactions", n: F.pending, act: "txStatus:pending", v: "pending" }
        ], "txStatus");
        $("#finNote").textContent = "Volume and commission count successful transactions only. Pending, failed and refunded payments earn no commission. Subscription revenue is in USD and kept separate. Provider payouts are not tracked yet.";
        const rows = D.txC.filter(t => state.f.txStatus === "all" || t.status === state.f.txStatus).sort((a, b) => Date.parse(b.created) - Date.parse(a.created));
        table("transactions", rows, [
            { h: "Transaction", f: r => esc(r.id) }, { h: "Payer", f: r => esc(r.payer) }, { h: "Project", f: r => esc(r.project) },
            { h: "Amount", f: r => money(r.amount) }, { h: "Commission", f: r => r.commission ? money(r.commission) : "—" },
            { h: "Date", f: r => when(r.created) }, { h: "Method", f: r => esc(r.method) }, { h: "Status", f: r => badge(r.status) }, { h: "", f: r => detailBtn("tx", r.id) }
        ], { text: r => [r.id, r.payer, r.project, r.status].join(" "), viewAll: "View all transactions" });
    }
 
    function renderProjects(D) {
        const L = ["pending", "active", "completed", "cancelled"];
        statCards("#projStats", [{ l: "All projects", n: D.projC.length, act: "projStatus:all", v: "all" }, ...L.map(s => ({ l: cap(s), n: D.projC.filter(p => p.status === s).length, act: "projStatus:" + s, v: s }))], "projStatus");
        const rows = D.projC.filter(p => state.f.projStatus === "all" || p.status === state.f.projStatus).sort((a, b) => Date.parse(b.created) - Date.parse(a.created));
        table("projects", rows, [
            { h: "Project", f: r => esc(r.name) }, { h: "Client", f: r => esc(r.client) }, { h: "Provider", f: r => esc(r.provider) },
            { h: "Services", f: r => chips(r.services) }, { h: "Budget", f: r => money(r.budget) }, { h: "Status", f: r => badge(r.status) },
            { h: "Created", f: r => when(r.created) }, { h: "", f: r => detailBtn("project", r.id) }
        ], { text: r => [r.name, r.client, r.provider, r.status].join(" "), viewAll: "View all projects" });
    }
 
    function renderSubs(D) {
        const S = D.subC, c = s => S.filter(x => x.status === s).length;
        statCards("#subStats", [{ l: "All subscriptions", n: S.length, act: "subStatus:all", v: "all" }, { l: "Active", n: c("active"), act: "subStatus:active", v: "active" }, { l: "Pending", n: c("pending"), act: "subStatus:pending", v: "pending" }, { l: "Expired", n: c("expired"), act: "subStatus:expired", v: "expired" }, { l: "Cancelled", n: c("cancelled"), act: "subStatus:cancelled", v: "cancelled" }, { l: "Revenue", n: money(D.subRev(S), "USD") }], "subStatus");
        const rows = S.filter(x => state.f.subStatus === "all" || x.status === state.f.subStatus).sort((a, b) => Date.parse(b.created) - Date.parse(a.created));
        table("subscriptions", rows, [
            { h: "Provider", f: r => `${esc(r.provider)}<small>${TYPE_LABEL[r.type]}</small>` }, { h: "Plan", f: r => esc(r.plan) },
            { h: "Status", f: r => badge(r.status) }, { h: "Price", f: r => r.price ? money(r.price, r.currency) + "/month" : "Free" },
            { h: "Start", f: r => when(r.created) }, { h: "Renewal", f: r => r.status === "active" ? when(r.renewal) : "—" }
        ], { text: r => [r.provider, r.plan, r.status].join(" "), viewAll: "View all subscriptions" });
    }
 
    /* Activity is derived from the records above — no invented events, one event per record. */
    function renderActivity(D) {
        const d = state.data, ev = [];
        d.clients.forEach(c => ev.push({ t: c.created, k: "Client registered", s: c.name, a: "#signups" }));
        d.providers.forEach(p => ev.push({ t: p.created, k: p.type === "company" ? "Company registered" : "Individual provider registered", s: p.name, a: "#providers" }));
        d.projects.forEach(p => ev.push({ t: p.created, k: "Project created", s: `${p.name} (${p.client})`, a: "#projects" }));
        d.requests.forEach(r => ev.push({ t: r.created, k: { new: "Service request sent", pending: "Service request sent", accepted: "Request accepted", rejected: "Request rejected", expired: "Request expired" }[r.status], s: `${r.id}: ${r.provider}`, a: "#requests" }));
        d.transactions.forEach(x => ev.push({ t: x.created, k: { successful: "Payment completed", failed: "Payment failed", pending: "Payment pending", refunded: "Payment refunded" }[x.status], s: `${x.id}: ${money(x.amount)}`, a: "#payments" }));
        d.subscriptions.forEach(s => ev.push({ t: s.created, k: s.status === "cancelled" ? "Subscription cancelled" : "Subscription started", s: `${s.provider} (${s.plan})`, a: "#subscriptions" }));
        const rows = ev.filter(e => state.range === 0 || inWin(e.t, win(0))).sort((a, b) => Date.parse(b.t) - Date.parse(a.t));
        table("activity", rows, [
            { h: "Event", f: r => esc(r.k) }, { h: "Record", f: r => esc(r.s) }, { h: "When", f: r => when(r.t) }, { h: "", f: r => `<a class="link-btn" href="${r.a}">Open</a>` }
        ], { text: r => r.k + " " + r.s, viewAll: "View all activity" });
    }
 
    /* ---------- charts (inline SVG, no library) ---------- */
    const COL = { a: "var(--primary-dark)", b: "var(--primary)", c: "var(--pending)", d: "var(--info)", e: "var(--error)" };
    function buckets(D, list, val = () => 1, filt = () => true) {
        const N = 8, step = D.span * DAY / N, start = Date.now() - D.span * DAY, out = Array(N).fill(0);
        list.filter(filt).forEach(x => { const t = Date.parse(x.created) - start; if (t >= 0) out[Math.min(N - 1, Math.floor(t / step))] += val(x); });
        return { out, labels: out.map((_, i) => new Date(start + i * step).toLocaleDateString("en-GB", { day: "numeric", month: "short" })) };
    }
    function bars(el, labels, series) {
        const W = 360, H = 200, L = 34, B = 24, max = Math.max(3, ...series.flatMap(s => s.v)), n = labels.length, gw = (W - L) / n, bw = Math.min(22, gw / series.length - 3);
        if (!series.some(s => s.v.some(Boolean))) { $(el).innerHTML = `<div class="empty">No data in this period.</div>`; return; }
        let g = "";
        for (let i = 0; i <= 3; i++) { const y = 8 + (H - B - 8) * i / 3; g += `<line x1="${L}" x2="${W}" y1="${y}" y2="${y}" stroke="var(--border)"/><text x="${L - 5}" y="${y + 4}" font-size="10" text-anchor="end" fill="var(--text-light)">${num(Math.round(max * (1 - i / 3)))}</text>`; }
        series.forEach((s, si) => s.v.forEach((v, i) => { const h = (H - B - 8) * v / max, x = L + i * gw + gw / 2 - series.length * (bw + 3) / 2 + si * (bw + 3); g += `<rect x="${x}" y="${H - B - h}" width="${bw}" height="${h}" rx="3" fill="${s.c}"><title>${esc(s.n)}: ${num(v)}</title></rect>`; }));
        labels.forEach((l, i) => { if (i % 2 === 0 || n < 6) g += `<text x="${L + i * gw + gw / 2}" y="${H - 6}" font-size="10" text-anchor="middle" fill="var(--text-light)">${esc(l)}</text>`; });
        $(el).innerHTML = `<svg viewBox="0 0 ${W} ${H}" role="img" aria-label="Bar chart">${g}</svg>` + (series.length > 1 ? `<div class="legend">${series.map(s => `<span><i style="background:${s.c}"></i>${esc(s.n)}</span>`).join("")}</div>` : "");
    }
    function line(el, labels, series) {
        const W = 360, H = 200, L = 34, B = 24, max = Math.max(3, ...series.flatMap(s => s.v)), n = labels.length;
        if (!series.some(s => s.v.some(Boolean))) { $(el).innerHTML = `<div class="empty">No data in this period.</div>`; return; }
        const X = i => L + (W - L - 10) * i / (n - 1), Y = v => H - B - (H - B - 8) * v / max;
        let g = ""; for (let i = 0; i <= 3; i++) { const y = 8 + (H - B - 8) * i / 3; g += `<line x1="${L}" x2="${W}" y1="${y}" y2="${y}" stroke="var(--border)"/><text x="${L - 5}" y="${y + 4}" font-size="10" text-anchor="end" fill="var(--text-light)">${num(Math.round(max * (1 - i / 3)))}</text>`; }
        series.forEach(s => { g += `<polyline fill="none" stroke="${s.c}" stroke-width="2.5" stroke-linejoin="round" points="${s.v.map((v, i) => X(i) + "," + Y(v)).join(" ")}"/>` + s.v.map((v, i) => `<circle cx="${X(i)}" cy="${Y(v)}" r="3.5" fill="${s.c}"><title>${esc(s.n)}: ${num(v)}</title></circle>`).join(""); });
        labels.forEach((l, i) => { if (i % 2 === 0) g += `<text x="${X(i)}" y="${H - 6}" font-size="10" text-anchor="middle" fill="var(--text-light)">${esc(l)}</text>`; });
        $(el).innerHTML = `<svg viewBox="0 0 ${W} ${H}" role="img" aria-label="Line chart">${g}</svg><div class="legend">${series.map(s => `<span><i style="background:${s.c}"></i>${esc(s.n)}</span>`).join("")}</div>`;
    }
    function donut(el, items) {
        const total = sum(items, i => i.v); if (!total) { $(el).innerHTML = `<div class="empty">No data in this period.</div>`; return; }
        const R = 40, C = 2 * Math.PI * R; let off = 0, arcs = "";
        items.filter(i => i.v).forEach(i => { const len = C * i.v / total; arcs += `<circle r="${R}" cx="60" cy="60" fill="none" stroke="${i.c}" stroke-width="20" stroke-dasharray="${len} ${C - len}" stroke-dashoffset="${-off}" transform="rotate(-90 60 60)"><title>${esc(i.l)}: ${i.v}</title></circle>`; off += len; });
        $(el).innerHTML = `<div class="donut-wrap"><svg viewBox="0 0 120 120" role="img" aria-label="Donut chart">${arcs}<text x="60" y="65" font-size="16" font-weight="700" text-anchor="middle" fill="var(--text)">${total}</text></svg><div class="legend" style="flex-direction:column">${items.map(i => `<span><i style="background:${i.c}"></i>${esc(i.l)}: ${i.v}</span>`).join("")}</div></div>`;
    }
    function renderCharts(D) {
        const d = state.data, regs = buckets(D, [...d.clients, ...d.providers]);
        line("#chRegs", regs.labels, [{ n: "New accounts", c: COL.a, v: regs.out }]);
        bars("#chProjects", regs.labels, [{ n: "Projects", c: COL.b, v: buckets(D, d.projects).out }]);
        bars("#chMoney", regs.labels, [{ n: "Payment volume", c: COL.a, v: buckets(D, d.transactions, t => t.amount, t => t.status === "successful").out }, { n: "Commission", c: COL.c, v: buckets(D, d.transactions, t => t.commission, t => t.status === "successful").out }]);
        const rc = { new: COL.d, pending: COL.c, accepted: COL.a, rejected: COL.e, expired: "var(--text-light)" };
        donut("#chReqs", Object.keys(rc).map(s => ({ l: cap(s), v: D.reqC.filter(r => r.status === s).length, c: rc[s] })));
        donut("#chType", [{ l: "Individual providers", v: D.inds.length, c: COL.a }, { l: "Companies", v: D.cos.length, c: COL.c }]);
        $("#chCats").innerHTML = ""; const cats = window.TEAMLY_ADMIN_DATA.services;
        bars("#chCats", cats.map(c => c === "Event Planning" ? "Planning" : c), [{ n: "Providers offering", c: COL.a, v: cats.map(c => d.providers.filter(p => p.services.includes(c)).length) }]);
    }
 
    /* ---------- quick access, header, menus ---------- */
    const QUICK = [
        ["Manage clients", "fa-users", "signType:client"], ["Manage individual providers", "fa-user-o", "provType:individual"], ["Manage companies", "fa-building-o", "provType:company"],
        ["View all projects", "fa-folder-open-o", "projStatus:all"], ["Manage service requests", "fa-inbox", "reqStatus:all"], ["View expired requests", "fa-hourglass-end", "reqStatus:expired"],
        ["Payments and transactions", "fa-credit-card", "txStatus:all"], ["Provider subscriptions", "fa-id-card-o", "subStatus:all"], ["View notifications", "fa-bell-o", "#activity"],
        ["Open analytics", "fa-line-chart", "#analytics"], ["Admin settings", "fa-cog", null]
    ];
    function renderQuick() {
        $("#quickGrid").innerHTML = QUICK.map(([l, i, a]) => a
            ? `<button class="quick" type="button" data-act="${a}"><i class="fa ${i}" aria-hidden="true"></i>${esc(l)}</button>`
            : `<span class="quick is-off" aria-disabled="true" title="Admin Settings page is not available yet"><i class="fa ${i}" aria-hidden="true"></i>${esc(l)}<small>Coming soon</small></span>`).join("");
    }
    function renderBell(D) {
        const d = state.data, F = D.fin(D.txC);
        const items = [
            ["New service requests", D.reqC.filter(r => r.status === "new").length, "reqStatus:new"],
            ["Requests awaiting a response", D.reqC.filter(r => r.status === "pending").length, "reqStatus:pending"],
            ["Providers awaiting approval", d.providers.filter(p => p.status === "pending").length, "provStatus:pending"],
            ["Failed payments", F.failed, "txStatus:failed"]
        ].filter(i => i[1]);
        $("#bellDot").hidden = !items.length;
        $("#bellMenu").innerHTML = items.length ? items.map(([l, n, a]) => `<button class="menu-item" type="button" data-act="${a}"><span>${esc(l)}</span><b>${n}</b></button>`).join("") : `<p class="menu-note">You are all caught up.</p>`;
    }
 
    function go(section) {
        const el = document.getElementById(section); if (!el) return;
        el.scrollIntoView({ behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "start" });
        history.replaceState(null, "", "#" + section);
        document.dispatchEvent(new CustomEvent("admin-section-change", { detail: section }));
    }
    function act(spec) {
        if (spec.startsWith("#")) { go(spec.slice(1)); return; }
        const [k, v] = spec.split(":"); state.f[k] = v; state.expanded[SECTION_OF[k]] = false;
        $$("[data-f]").forEach(s => { if (state.f[s.dataset.f] !== undefined) s.value = state.f[s.dataset.f]; });
        render(); go(SECTION_OF[k]);
    }
 
    /* ---------- detail modal (no admin detail pages exist yet) ---------- */
    function showDetail(spec) {
        const [kind, id] = spec.split(":"), d = state.data;
        const src = { client: d.clients, provider: d.providers, project: d.projects, tx: d.transactions }[kind];
        const r = (src || []).find(x => x.id === id); if (!r) return;
        const skip = ["id"], rows = Object.entries(r).filter(([k]) => !skip.includes(k) && !/Id$/.test(k)).map(([k, v]) => {
            const val = /created|renewal/.test(k) ? when(v) : Array.isArray(v) ? v.join(", ") : typeof v === "number" ? num(v) : v;
            return `<dt>${esc(cap(k.replace(/([A-Z])/g, " $1").toLowerCase()))}</dt><dd>${esc(val)}</dd>`;
        });
        $("#detailTitle").textContent = r.name || r.id; $("#detailBody").innerHTML = rows.join("");
        $("#detailModal").hidden = false; $("#detailClose").focus();
    }
 
    function render() {
        const D = derive();
        renderKpis(D); renderQuick(); renderRequests(D); renderProviders(D); renderSignups(D); renderPayments(D);
        renderProjects(D); renderSubs(D); renderActivity(D); renderCharts(D); renderBell(D);
        $$("[data-f]").forEach(s => { s.value = state.f[s.dataset.f]; });
    }
 
    /* ---------- events ---------- */
    document.addEventListener("click", e => {
        const a = e.target.closest("[data-act]"); if (a) { $$(".menu").forEach(m => m.hidden = true); act(a.dataset.act); return; }
        const x = e.target.closest("[data-expand]"); if (x) { const k = x.dataset.expand; state.expanded[k] = !state.expanded[k]; state.page[k] = 1; render(); return; }
        const p = e.target.closest("[data-pg]"); if (p) { const [k, s] = p.dataset.pg.split(":"); state.page[k] = (state.page[k] || 1) + Number(s); render(); return; }
        const dt = e.target.closest("[data-detail]"); if (dt) { showDetail(dt.dataset.detail); return; }
        const m = e.target.closest(".menu-wrap");
        $$(".menu-wrap").forEach(w => { if (w !== m) { $(".menu", w).hidden = true; $("button[aria-expanded]", w).setAttribute("aria-expanded", "false"); } });
        if (e.target === $("#detailModal")) $("#detailModal").hidden = true;
    });
    document.addEventListener("change", e => { const s = e.target.closest("[data-f]"); if (s) { state.f[s.dataset.f] = s.value; state.page[SECTION_OF[s.dataset.f]] = 1; render(); } });
    document.addEventListener("input", e => { const q = e.target.closest("[data-q]"); if (q) { state.q[q.dataset.q] = q.value; state.page[q.dataset.q] = 1; if (q.value) state.expanded[q.dataset.q] = true; render(); const n = $(`[data-q="${q.dataset.q}"]`); n.focus(); } });
    document.addEventListener("keydown", e => { if (e.key === "Escape") { $("#detailModal").hidden = true; $$(".menu").forEach(m => m.hidden = true); } });
    $("#detailClose").addEventListener("click", () => { $("#detailModal").hidden = true; });
    [["#bellBtn", "#bellMenu"], ["#profileBtn", "#profileMenu"]].forEach(([b, m]) => $(b).addEventListener("click", ev => { ev.stopPropagation(); const open = $(m).hidden; $$(".menu").forEach(x => x.hidden = true); $(m).hidden = !open; $(b).setAttribute("aria-expanded", String(open)); }));
    $("#rangeSelect").addEventListener("change", e => { state.range = Number(e.target.value); state.expanded = {}; state.page = {}; if (state.data) render(); });
    $("#menuLogout").addEventListener("click", async event => { event.preventDefault(); try { await window.TEAMLY.signOut(); } finally { location.href = "../login/login.html"; } });
    $("#retryBtn").addEventListener("click", load);
 
    /* scroll-spy keeps the sidebar highlight in sync */
    if ("IntersectionObserver" in window) {
        const io = new IntersectionObserver(es => es.forEach(en => { if (en.isIntersecting) document.dispatchEvent(new CustomEvent("admin-section-change", { detail: en.target.id })); }), { rootMargin: "-20% 0px -70% 0px" });
        ["overview", "signups", "providers", "projects", "requests", "payments", "subscriptions", "analytics", "activity"].forEach(id => { const s = document.getElementById(id); if (s) io.observe(s); });
    }
 
    function setName() {
        const n = (state.data && state.data.admin && state.data.admin.name) || "Admin";
        window.TEAMLY_ADMIN_NAME = n;
        $("#greeting").textContent = "Welcome back, " + n; $("#profileName").textContent = n; $("#profileAvatar").textContent = n.charAt(0).toUpperCase();
        const sn = $("#adminSidebarName"), sa = $("#adminSidebarAvatar"); if (sn) sn.textContent = n; if (sa) sa.textContent = n.charAt(0).toUpperCase();
    }
    document.addEventListener("admin-sidebar-ready", setName);
 
    function load() {
        $("#errorBanner").hidden = true;
        ["#kpiMain", "#kpiGrid"].forEach(s => { $(s).innerHTML = `<div class="loading">Loading…</div>`; });
        window.TEAMLY_ADMIN_DATA.load().then(data => {
            state.data = data; $("#demoBanner").hidden = !data.isDemo; setName(); render();
            if (location.hash) { const t = document.getElementById(location.hash.slice(1)); if (t) t.scrollIntoView(); }
        }).catch(err => {
            console.error(err); $("#kpiMain").innerHTML = $("#kpiGrid").innerHTML = "";
            $("#errorText").textContent = "Dashboard data could not be loaded. Check your connection and try again."; $("#errorBanner").hidden = false;
        });
    }
    load();
})();
 