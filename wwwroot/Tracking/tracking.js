// The server renders the request. This shows new answers without a manual refresh.
(() => {
    "use strict";
    const list = () => document.getElementById("requestOptions");
    const showCurrent = () => {
        const current = list()?.querySelector("[aria-current]");
        if (current) list().scrollTop = current.offsetTop - list().offsetTop - 60;
    };
    showCurrent();
    window.setInterval(() => {
        if (document.hidden || document.querySelector("form[data-sending]")) return;
        const position = list()?.scrollTop;
        window.TeamlyPage.refresh("#tracking").then(changed => { if (changed && list()) list().scrollTop = position; }).catch(console.error);
    }, 60000);
})();
