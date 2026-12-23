/* Database-backed Admin data loader. The API requires an Admin Identity cookie. */
(function () {
    "use strict";
    window.TEAMLY_ADMIN_DATA = {
        commissionRate: 0.15,
        services: [],
        load: async function ({ allNotifications = false } = {}) {
            if (!window.TEAMLY) throw new Error("TEAMLY API client is unavailable.");
            const data = await window.TEAMLY.request("/api/admin/dashboard" + (allNotifications ? "?allNotifications=true" : ""));
            // Normalize payment records once for all admin views. Keep the source visible when grouping completed records.
            for (const payment of data.transactions || []) {
                const status = String(payment.status || "").trim().toLowerCase();
                payment.sandbox = status === "simulatedcompleted";
                if (payment.sandbox && !/sandbox/i.test(payment.method || ""))
                    payment.method = (payment.method || "Online") + " · Sandbox";
                payment.status = status === "paid" || payment.sandbox ? "successful" : status || "unknown";
            }
            this.services = Array.isArray(data.services) ? data.services : [];
            return data;
        }
    };
})();