/* The dashboard controller puts its model in the page. This file hands it to Admin_dashboard.js. */
(() => {
    "use strict";
    const model = JSON.parse(document.getElementById("admin-data").textContent);
    model.admin = { name: model.adminName };
    window.TEAMLY_ADMIN_DATA = { services: model.services, load: async () => model };
})();
