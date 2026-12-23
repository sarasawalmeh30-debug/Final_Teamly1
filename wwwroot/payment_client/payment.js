const projectGroup = document.getElementById("project-group-select");
projectGroup?.addEventListener("change", () => {
    location.assign("/Client/Payment/Index?projectId=" + encodeURIComponent(projectGroup.value));
});
fetch("/sidebar_client/sidbar.html")
    .then(response => response.text())
    .then(markup => {
        document.getElementById("sidebar-container").innerHTML = markup.replaceAll('../home_page/', '/home_page/').replaceAll('../img/', '/img/');
        initializeSidebar();
    });
