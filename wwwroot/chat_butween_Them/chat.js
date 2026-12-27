// The server renders the chat and saves each message. This sends without leaving the page and shows new messages every few seconds.
(() => {
    "use strict";
    const form = document.getElementById("message-form");
    const input = document.getElementById("message-input");
    const image = document.getElementById("image-input");
    const attach = document.getElementById("attach-button");
    const send = document.getElementById("send-button");
    const count = document.getElementById("character-count");
    const area = () => document.getElementById("messages-area");

    // ---- Conversations and project details open over the chat on small screens
    const panel = document.getElementById("chat-project-panel");
    const compact = matchMedia("(max-width: 1150px)");
    const sizePanel = () => compact.matches ? panel.setAttribute("popover", "auto") : panel.removeAttribute("popover");
    sizePanel();
    compact.addEventListener("change", sizePanel);

    // ---- New messages
    const toEnd = () => { area().scrollTop = area().scrollHeight; };
    let loading = false;
    async function refresh(follow) {
        if (loading) return;
        loading = true;
        try {
            const response = await fetch(location.href, { credentials: "same-origin", cache: "no-store" });
            if (!response.ok || response.redirected) return;
            const page = new DOMParser().parseFromString(await response.text(), "text/html");
            const fresh = page.getElementById("messages-area"), current = area();
            if (!fresh || fresh.dataset.version === current.dataset.version) return;
            const top = current.scrollTop;
            const atEnd = current.scrollHeight - current.clientHeight - top < 32;
            for (const id of ["messages-area", "chat-usage", "payment-prompt", "chat-list", "meeting-form"])
                document.getElementById(id).replaceWith(document.adoptNode(page.getElementById(id)));
            const blocked = area().dataset.canSend !== "true";
            [input, attach, send].forEach(control => { control.disabled = blocked; });
            if (follow || atEnd) toEnd(); else area().scrollTop = top;
        } finally { loading = false; }
    }
    toEnd();
    // Images and fonts change the height after the first layout.
    window.addEventListener("load", toEnd, { once: true });
    if (area().dataset.version !== "--") setInterval(() => { if (!document.hidden) refresh(false).catch(() => {}); }, 5000);

    // ---- Writing
    const clear = () => {
        input.value = "";
        image.value = "";
        input.placeholder = "Write your message...";
        count.textContent = "0 / 250";
    };
    input.addEventListener("input", () => { count.textContent = `${input.value.length} / ${input.maxLength}`; });
    attach.addEventListener("click", () => image.click());
    image.addEventListener("change", () => {
        const file = image.files[0];
        if (!file) { input.placeholder = "Write your message..."; return; }
        const problem = !["image/jpeg", "image/png", "image/webp", "image/gif"].includes(file.type) ? "Choose a JPG, PNG, WebP, or GIF image."
            : file.size > 5 * 1024 * 1024 ? "Images must be 5 MB or smaller." : "";
        if (problem) { image.value = ""; window.TEAMLY.showNotice(problem); return; }
        input.placeholder = `Image selected: ${file.name}. Add a message or press Send.`;
    });
    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (send.disabled) return;
        const text = input.value.trim();
        if (!text && !image.files.length) return input.focus({ preventScroll: true });
        if (text.split(/\r\n|\r|\n/).length > 2) return window.TEAMLY.showNotice("Each message can contain a maximum of two lines.");
        const data = new FormData(form);
        if (!image.files.length) data.delete("image");
        send.disabled = true;
        try {
            await window.TEAMLY.request(form.action, { method: "POST", body: data });
            clear();
            send.disabled = false;
            await refresh(true);
        } catch (error) {
            send.disabled = false;
            await refresh(true).catch(() => {});
            window.TEAMLY.showNotice(error.message);
        }
    });

    // The meeting stays closed until the deposits are paid. The server checks it too.
    document.addEventListener("submit", event => {
        const reason = event.target.id === "meeting-form" && event.target.dataset.locked;
        if (!reason) return;
        event.preventDefault();
        window.TEAMLY.showNotice(reason);
    });

    const refused = document.getElementById("send-error");
    if (refused) window.TEAMLY.showNotice(refused.textContent);
})();
