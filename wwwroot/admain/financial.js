(() => {
    "use strict";
    document.body.style.visibility = "hidden"; window.TEAMLY.me().then(user => { if (!user.roles?.includes("Admin")) throw new Error("Admin access required."); document.body.style.visibility = ""; }).catch(() => location.replace("/Client/Account/Login"));

    const $ = (selector, root = document) => root.querySelector(selector);
    const esc = value => String(value == null ? "" : value).replace(/[&<>"']/g, ch => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[ch]));
    const fmt = value => Number(value || 0).toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const money = value => `${fmt(value)} JOD`;
    const date = value => value ? new Date(value).toLocaleDateString("en-GB", { timeZone: "Asia/Amman", day: "numeric", month: "short", year: "numeric" }) : "Not available";
    const stamp = value => value ? new Date(value).toLocaleString("en-US", { timeZone: "Asia/Amman", year: "numeric", month: "short", day: "numeric", hour: "numeric", minute: "2-digit", hour12: true }) + " Amman" : "Not available";
    const modal = $("#transactionModal");
    let data;

    function renderStats() {
        const successful = data.transactions.filter(item => item.status === "successful");
        const pending = data.transactions.filter(item => item.status === "pending");
        const refunded = data.transactions.filter(item => item.status === "refunded");
        const gross = successful.reduce((sum, item) => sum + Number(item.amount || 0), 0);
        const commission = successful.reduce((sum, item) => sum + Number(item.commission || 0), 0);
        const pendingValue = pending.reduce((sum, item) => sum + Number(item.amount || 0), 0);
        const refundValue = refunded.reduce((sum, item) => sum + Number(item.amount || 0), 0);
        $("#financialStats").innerHTML = [
            ["Successful payments", gross, "fa-check-circle", `${successful.length} transactions`],
            ["TEAMLY commission", commission, "fa-percent", `${(Number(window.TEAMLY_ADMIN_DATA.commissionRate || 0) * 100).toFixed(0)}% standard rate`],
            ["Pending payments", pendingValue, "fa-clock-o", `${pending.length} transaction${pending.length === 1 ? "" : "s"}`],
            ["Refunded", refundValue, "fa-undo", `${refunded.length} transactions`]
        ].map(([label, amount, icon, sub]) => `<article class="financial-stat"><span><i class="fa ${icon}" aria-hidden="true"></i>${esc(label)}</span><strong>${money(amount)}</strong><small>${esc(sub)}</small></article>`).join("");
    }
    function renderChart() {
        const title = "Successful payment volume";
        const months = [];
        const now = new Date();
        for (let offset = 5; offset >= 0; offset--) {
            const d = new Date(now.getFullYear(), now.getMonth() - offset, 1);
            months.push({ date: d, key: `${d.getFullYear()}-${d.getMonth()}`, label: d.toLocaleDateString("en-US", { month: "short" }) , total: 0 });
        }
        const selected = data.transactions.filter(item => item.status === "successful");
        selected.forEach(item => {
            const d = new Date(item.created);
            const month = months.find(bucket => bucket.key === `${d.getFullYear()}-${d.getMonth()}`);
            if (month) month.total += Number(item.amount || 0);
        });
        const total = months.reduce((sum, month) => sum + month.total, 0);
        $("#volumeSummary").textContent = money(total) + " over the last 6 months" +
            (selected.some(item => item.sandbox) ? " · Includes sandbox transactions" : "");
        if (!total) {
            $("#revenueChart").innerHTML = '<p class="financial-empty">No successful payments in the last 6 months.</p>';
            return;
        }
        const max = Math.ceil(Math.max(...months.map(month => month.total)) * 1.1 / 4) * 4;
        const width = 720, height = 210, left = 48, right = 14, top = 18, bottom = 34, plotH = height - top - bottom;
        const barsW = (width - left - right) / months.length;
        const grid = [0, .25, .5, .75, 1].map(frac => {
            const y = top + plotH * (1 - frac), val = max * frac;
            return `<line class="chart-grid" x1="${left}" y1="${y}" x2="${width - right}" y2="${y}"></line><text class="chart-axis-label" x="${left - 8}" y="${y + 3}" text-anchor="end">${Math.round(val)}</text>`;
        }).join("");
        const bars = months.map((month, index) => {
            const barHeight = month.total ? Math.max(3, month.total / max * plotH) : 0;
            const x = left + index * barsW + barsW * .28, y = top + plotH - barHeight, w = barsW * .44;
            return `<g><title>${esc(month.label)}: ${money(month.total)}</title><rect class="chart-bar" x="${x}" y="${y}" width="${w}" height="${barHeight}" rx="5"></rect>${month.total ? `<text class="chart-total" x="${x + w / 2}" y="${y - 6}" text-anchor="middle">${fmt(month.total)}</text>` : ""}<text class="chart-axis-label" x="${x + w / 2}" y="${height - 10}" text-anchor="middle">${esc(month.label)}</text></g>`;
        }).join("");
        $("#revenueChart").innerHTML = `<svg viewBox="0 0 ${width} ${height}" role="img" aria-label="${title} by month in JOD">${grid}${bars}</svg>`;
    }
    function statusLabel(status) {
        return status ? status[0].toUpperCase() + status.slice(1) : "Unknown";
    }
    function statusMarkup(status) {
        const allowed = ["successful", "pending", "failed", "refunded", "active", "expired", "cancelled"];
        const value = allowed.includes(status) ? status : "unknown";
        return `<span class="financial-status ${value}">${esc(statusLabel(status))}</span>`;
    }
    const projects = new Map();
    function groupTransactions() {
        const ordered = [...data.transactions].sort((a,b) => Date.parse(b.created) - Date.parse(a.created) || b.id - a.id);
        for (const item of ordered) {
            const key = String(item.projectId);
            if (!projects.has(key)) projects.set(key, { latest: item, items: [], paid: 0, fee: 0 });
            const group = projects.get(key);
            group.items.push(item);
            if (item.status === "successful") {
                group.paid += Number(item.amount);
                group.fee += Number(item.commission || 0);
            }
        }
    }

    function renderTransactions() {
        const query = $("#transactionSearch").value.trim().toLowerCase();
        const filter = $("#transactionStatus").value;
        const rows = [...projects.values()].filter(group => group.items.some(item =>
            (filter === "all" || item.status === filter) &&
            [item.id, item.projectId, item.payer, item.project, item.method, item.provider, item.paymentType]
                .some(value => String(value ?? "").toLowerCase().includes(query))));
        $("#transactionsBody").innerHTML = rows.length ? rows.map(({latest, items, paid, fee}) => `<tr>
            <td><strong>#${esc(latest.projectId)}</strong></td><td>${esc(latest.payer)}</td><td>${esc(latest.project)}</td>
            <td>${money(paid)}</td><td>${money(fee)}</td><td>${items.length}</td>
            <td>${[...new Set(items.map(item => item.status))].map(statusMarkup).join(" ")}</td><td>${esc(date(latest.created))}</td>
            <td><button class="financial-details-btn" type="button" data-transaction-details="${esc(latest.projectId)}">Details</button></td>
        </tr>`).join("") : '<tr><td colspan="9"><div class="financial-empty">No projects match these filters.</div></td></tr>';
        $("#transactionsCount").textContent = `${rows.length} of ${projects.size} projects`;
    }
    function renderSubscriptions() {
        const rows = [...data.subscriptions].sort((a, b) => Date.parse(b.created || 0) - Date.parse(a.created || 0));
        $("#subscriptionsBody").innerHTML = rows.length ? rows.map(item => `<tr>
            <td>${esc(item.provider || "Not available")}</td><td>${esc(item.type === "company" ? "Company" : "Individual")}</td><td>${esc(item.plan || "Not available")}</td>
            <td>${fmt(item.price)} ${esc(item.currency || "USD")}</td><td>${statusMarkup(item.status)}</td><td>${esc(date(item.created))}</td><td>${esc(date(item.renewal))}</td>
        </tr>`).join("") : `<tr><td colspan="7"><div class="financial-empty">No provider subscriptions recorded.</div></td></tr>`;
    }
    function showProject({latest, items, paid, fee}) {
        $("#transactionModalTitle").textContent = `#${latest.projectId} · ${latest.project || "Project"}`;
        const fields = [["Client", latest.payer], ["Transactions", items.length],
            ["Paid including commission", money(paid)], ["TEAMLY commission", money(fee)]];
        $("#transactionDetails").innerHTML = fields.map(([label, value]) => `<div><dt>${esc(label)}</dt><dd>${esc(value)}</dd></div>`).join("");
        $("#paymentLines").innerHTML = items.map(item => `<article class="payment-line">
            <header><strong>#${esc(item.id)} · ${esc(item.paymentType)}</strong>${statusMarkup(item.status)}<b>${money(item.amount)}</b></header>
            <p>${esc(item.method)} · ${esc(stamp(item.created))}</p>
            ${item.bookingId ? `<p>Booking #${esc(item.bookingId)} · ${esc(item.provider)}</p>` : ""}
            ${item.balanceAfter != null ? `<p>Service balance after payment · ${money(item.balanceAfter)}</p>` : ""}
            ${item.reference ? `<p>Reference · ${esc(item.reference)}</p>` : ""}
        </article>`).join("");
        $(".financial-modal-card").scrollTop = 0;
        modal.hidden = false;
        $("#transactionModalClose").focus();
    }
    function closeModal() { modal.hidden = true; }

    $("#transactionSearch").addEventListener("input", renderTransactions);
    $("#transactionStatus").addEventListener("change", renderTransactions);
    $("#transactionModalClose").addEventListener("click", closeModal);
    modal.addEventListener("click", event => { if (event.target === modal) closeModal(); });
    document.addEventListener("keydown", event => { if (event.key === "Escape" && !modal.hidden) closeModal(); });
    document.addEventListener("click", event => {
        const button = event.target.closest("[data-transaction-details]");
        if (button) {
            const project = projects.get(button.dataset.transactionDetails);
            if (project) showProject(project);
        }
    });

    Promise.resolve().then(() => {
        if (!window.TEAMLY_ADMIN_DATA || typeof window.TEAMLY_ADMIN_DATA.load !== "function") throw new Error("Admin data loader is unavailable.");
        return window.TEAMLY_ADMIN_DATA.load();
    }).then(result => {
        if (!result || !Array.isArray(result.transactions) || !Array.isArray(result.subscriptions)) throw new Error("Financial records are incomplete.");
        data = result;
        groupTransactions();
        const name = result.admin && result.admin.name || "Admin";
        $("#financialAdminName").textContent = name;
        $("#financialAdminAvatar").textContent = name.charAt(0).toUpperCase();
        window.TEAMLY_ADMIN_NAME = name;
        renderStats(); renderChart(); renderTransactions(); renderSubscriptions();
    }).catch(error => {
        console.error(error);
        $("#financialError").textContent = "Financial records could not be loaded. Check that this page is running through the project server and that Admin_data.js loaded.";
        $("#financialError").hidden = false;
    });
})();
