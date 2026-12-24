(() => {
    if (!window.TEAMLY?.me || document.getElementById("teamly-work-assistant")) return;
    const start = async () => {
        let user;
        try { user = await window.TEAMLY.me(); } catch { return; }
        if (!user || document.getElementById("teamly-work-assistant")) return;
        const roles = user.roles || (user.role ? [user.role] : []);
        const admin = roles.includes("Admin");
        const client = !admin && roles.includes("Client");
        if (!admin && !client && !roles.some(role => ["IndividualProvider", "CompanyProvider"].includes(role))) return;

        if (!window.TEAMLY_AI) await new Promise(resolve => {
            const cards = document.createElement("script");
            cards.src = "/assistant/ai-cards.js?v=1"; cards.onload = cards.onerror = resolve; document.head.append(cards);
        });
        const company = roles.includes("CompanyProvider");
        const prompts = admin
            ? ["Summarize TEAMLY today", "Who is waiting for approval?", "Show requests by month", "Show providers by service"]
            : client
                ? ["Where are my requests?", "Create a new project", "Show my payments", "What should I do next?"]
                : ["Which requests need my reply?", "Show my earnings", "Block a day in my calendar", company ? "Assign a team to a request" : "Show my ratings"];

        const root = document.createElement("section");
        root.id = "teamly-work-assistant";
        root.lang = "en";
        root.dir = "ltr";
        if (client) root.classList.add("wa-client");
        const title = admin ? "Admin Assistant" : client ? "Client Assistant" : "Provider Assistant";
        const introduction = admin
            ? "I can help you review requests, track projects and summarize activity across TEAMLY."
            : client
                ? "I can help you track requests and bookings, find your agreements, and check your payments."
                : "I can help you manage requests, track bookings and update your provider profile.";
        root.innerHTML = `<svg width="0" height="0" aria-hidden="true" style="position:absolute"><defs><filter id="wa-planner-cutout" color-interpolation-filters="sRGB"><feColorMatrix type="matrix" values="1 0 0 0 0  0 1 0 0 0  0 0 1 0 0  -8 -8 -8 0 23"/><feComposite in2="SourceGraphic" operator="in"/></filter><filter id="wa-green-cutout" color-interpolation-filters="sRGB"><feColorMatrix type="matrix" values="1 0 0 0 0  0 1 0 0 0  0 0 1 0 0  0 12 -12 0 0"/></filter></defs></svg><div class="wa-panel" role="dialog" aria-label="TEAMLY work assistant" aria-modal="false">
            <header class="wa-head"><span class="wa-mark" aria-hidden="true"></span><div class="wa-head-copy"><strong>Sara · TEAMLY</strong><small>${title}</small></div><button class="wa-new" type="button">New chat</button><button class="wa-close" type="button" aria-label="Close chat">×</button></header>
            <div class="wa-status" role="status">${client ? "Project & booking support" : "Checking for new requests..."}</div><div class="wa-alert" aria-live="polite"></div>
            <div class="wa-messages" aria-live="polite"><div class="wa-msg assistant" data-greeting dir="auto">Hi, I'm Sara! ${introduction}</div></div>
            <div class="wa-prompts" role="group" aria-label="Suggestions">${prompts.map(prompt => `<button type="button">${prompt}</button>`).join("")}</div>
            <form class="wa-form"><input class="wa-input" dir="auto" maxlength="2000" autocomplete="off" placeholder="Type your question…" aria-label="Your question"><button class="wa-send" type="submit" aria-label="Send">↑</button></form>
        </div><button class="wa-launch" type="button" aria-label="Open TEAMLY assistant" aria-expanded="false">
            <span class="wa-walker" aria-hidden="true"><i class="wa-body"></i><i class="wa-leg left"></i><i class="wa-leg right"></i><i class="wa-expression"></i><i class="wa-raised-hand"></i></span>
            <span class="wa-column" aria-hidden="true">
                <i></i><i></i><i></i><i></i><i></i><i></i><i></i><i></i><i></i>
            </span>            <span class="wa-bouquet" aria-hidden="true">
                <svg viewBox="0 0 120 189" width="120" height="189" class="wa-strings">
                    <line x1="7" y1="44" x2="80" y2="97"/>
                    <line x1="29" y1="19" x2="80" y2="97"/>
                    <line class="wa-release-string" x1="50" y1="49" x2="80" y2="97"/>
                </svg>
                <span class="wa-hand-balloon wa-left"></span>
                <span class="wa-hand-balloon wa-high"></span>
                <span class="wa-hand-balloon wa-release"></span>
            </span></button>
        <div class="wa-welcome" hidden><section class="wa-welcome-card" role="dialog" aria-modal="true" aria-labelledby="waWelcomeTitle">
            <button class="wa-welcome-close" type="button" aria-label="Close welcome">×</button><div class="wa-welcome-photo" aria-hidden="true"></div>
            <span class="wa-welcome-kicker">YOUR TEAMLY HELPER</span><h2 id="waWelcomeTitle">Hi, I'm Sara! 👋</h2>
            <p>${introduction}</p>
            <button class="wa-welcome-open" type="button">Start chat <span aria-hidden="true">→</span></button>
        </section></div>`;
        document.body.append(root);
        const flightStartsAt = performance.now() + 4000;
        const css = document.createElement("link"); css.rel = "stylesheet"; css.href = "/assistant/workspace-assistant.css?v=33"; document.head.append(css);
        const panel = root.querySelector(".wa-panel"), launcher = root.querySelector(".wa-launch"), close = root.querySelector(".wa-close");
        const messages = root.querySelector(".wa-messages"), input = root.querySelector(".wa-input"), form = root.querySelector(".wa-form"), send = root.querySelector(".wa-send");
        const status = root.querySelector(".wa-status"), alert = root.querySelector(".wa-alert");
        const preview = document.createElement("aside");
        preview.className = "wa-request-preview";
        preview.dir = "ltr";
        preview.hidden = true;
        preview.setAttribute("aria-label", "Request alert");
        launcher.after(preview);

        // Store fractions of the available space so a smaller window never strands the launcher.
        const positionKey = "teamly:assistant-position:" + (user.id || (admin ? "admin" : client ? "client" : "provider"));
        let position, drag, suppressClick = false;
        try {
            const saved = JSON.parse(localStorage.getItem(positionKey));
            if (Number.isFinite(saved?.x) && Number.isFinite(saved?.y)) position = saved;
        } catch { /* Storage is optional. */ }
        const clamp = (n, max) => Math.max(0, Math.min(n, max));
        function bounds() {
            const width = document.documentElement.clientWidth;
            const height = document.documentElement.clientHeight;
            const left = 14, top = 30;
            return { left, top, width, height,
                dx: Math.max(1, width - root.offsetWidth - left - 8),
                dy: Math.max(1, height - root.offsetHeight - top - 8) };
        }
        function place(area = bounds()) {
            if (!position) return;
            const x = area.left + clamp(position.x, 1) * area.dx;
            const y = area.top + clamp(position.y, 1) * area.dy;
            root.classList.add("wa-positioned");
            root.style.left = x + "px";
            root.style.top = y + "px";
            const right = x + root.offsetWidth;
            const opensRight = area.width - right > x;
            root.classList.toggle("wa-opens-right", opensRight);
            preview.style.width = Math.min(290, Math.max(x, area.width - right) - 8) + "px";
            preview.style.maxHeight = Math.max(80, 2 * Math.min(y + root.offsetHeight / 2, area.height - y - root.offsetHeight / 2) - 12) + "px";
            if (!root.classList.contains("is-open")) return;
            const px = opensRight ? right + 12 : x - panel.offsetWidth - 12;
            const py = y + root.offsetHeight - panel.offsetHeight;
            panel.style.left = 8 + clamp(px - 8, area.width - panel.offsetWidth - 16) + "px";
            panel.style.top = 8 + clamp(py - 8, area.height - panel.offsetHeight - 16) + "px";
        }
        // Keep the saved drag position as the anchor. Move only the launcher while
        // a row action is under it, including after filtering or changing language.
        const actions = [
            ".record-open", ".history-details", ".job-open", ".inbox-open", ".notice-open",
            ".client-action.primary", "[data-panel][href]", "[data-detail]",
            "[data-client-details]", "[data-provider-details]", "[data-project-details]",
            "[data-transaction-details]", 'button[aria-haspopup="dialog"]'
        ].join(",");
        let frame;
        function avoidActions() {
            frame = 0;
            if (drag || root.classList.contains("is-open")) return;
            const anchor = root.getBoundingClientRect();
            const width = document.documentElement.clientWidth, height = window.innerHeight;
            const targets = Array.from(document.querySelectorAll(actions), el => el.getBoundingClientRect())
                .filter(r => r.width && r.height && r.bottom > 0 && r.top < height && r.right > 0 && r.left < width);
            const clear = (x,y) => targets.every(r => x >= r.right + 10 || x + anchor.width <= r.left - 10 ||
                y >= r.bottom + 30 || y + anchor.height <= r.top - 10);
            const {left, top} = anchor;
            let x = left, y = top;
            if (!clear(left, top)) {
                const candidates = targets.flatMap(r => [
                    [r.left - anchor.width - 10, top], [r.right + 10, top],
                    [left, r.top - anchor.height - 10], [left, r.bottom + 30]
                ]);
                candidates.push([8,30], [width-anchor.width-8,30]);
                const distance = ([a,b]) => Math.hypot(a-left,b-top);
                const free = candidates.filter(([a,b]) => a >= 6 && b >= 26 && a + anchor.width <= width-6 &&
                    b + anchor.height <= height-6 && clear(a,b)).sort((a,b) => distance(a)-distance(b));
                if (free.length) [x,y] = free[0];
            }
            // The client mascot is scaled with CSS zoom. Rectangles above use viewport pixels.
            const zoom = parseFloat(getComputedStyle(launcher).zoom) || 1;
            if (x !== left || y !== top) root.classList.add("wa-avoiding");
            launcher.style.translate = x === left && y === top ? "" : (x-left)/zoom+"px "+(y-top)/zoom+"px";
        }
        function scheduleCheck() {
            if (!frame) frame = requestAnimationFrame(avoidActions);
        }
        new MutationObserver(changes => {
            if (changes.some(c => !root.contains(c.target))) scheduleCheck();
        }).observe(document.body, {subtree:true,childList:true,attributes:true,attributeFilter:["hidden","open","class","dir"]});
        document.addEventListener("scroll", scheduleCheck, {capture:true,passive:true});
        css.addEventListener("load", () => { place(); scheduleCheck(); });
        window.addEventListener("resize", () => { place(); scheduleCheck(); });
        document.fonts.ready.then(scheduleCheck);
        launcher.title = "Drag to move · Click to chat";
        launcher.addEventListener("pointerdown", event => {
            if (!event.isPrimary || event.button !== 0 || drag) return;
            suppressClick = false;
            const rect = launcher.getBoundingClientRect();
            drag = { id:event.pointerId, x:event.clientX, y:event.clientY, left:rect.left, top:rect.top };
            launcher.setPointerCapture(event.pointerId);
        });
        launcher.addEventListener("pointermove", event => {
            if (drag?.id !== event.pointerId) return;
            const dx = event.clientX - drag.x, dy = event.clientY - drag.y;
            if (!suppressClick && Math.hypot(dx, dy) < 5) return;
            suppressClick = true;
            root.classList.add("wa-dragging");
            launcher.style.translate = "";
            const area = bounds();
            position = { x:clamp((drag.left + dx - area.left) / area.dx, 1),
                         y:clamp((drag.top + dy - area.top) / area.dy, 1) };
            place(area);
        });
        function endDrag(event) {
            if (drag?.id !== event.pointerId) return;
            drag = null;
            root.classList.remove("wa-dragging");
            scheduleCheck();
            if (suppressClick) {
                try { localStorage.setItem(positionKey, JSON.stringify(position)); } catch { /* Session only. */ }
            }
        }
        for (const type of ["pointerup", "pointercancel", "lostpointercapture"])
            launcher.addEventListener(type, endDrag);
        let previewTimer;
        function showRequestPreview(text, announce) {
            const detail = document.createElement("div");
            detail.className = "wa-alert is-visible";
            detail.dir = "auto";
            const link = document.createElement("a");
            link.href = admin ? "/Admin/Requests/Index" : "/Provider/Requests/Index";
            link.textContent = "View requests";
            detail.append(document.createTextNode(text), document.createElement("br"), link);
            preview.replaceChildren(detail);
            preview.hidden = false;
            if (announce) {
                window.clearTimeout(previewTimer);
                preview.classList.add("is-announcing");
                previewTimer = window.setTimeout(() => preview.classList.remove("is-announcing"), 4000);
            }
        }
        const welcome = root.querySelector(".wa-welcome");
        const history = [];
        let mascotIntroShown = true;
        const badge = document.createElement("span"); badge.className = "wa-badge"; badge.hidden = true; launcher.append(badge);
        const addMessage = (text, kind = "") => { const node = document.createElement("div"); node.className = `wa-msg ${kind}`.trim(); node.dir = "auto"; node.textContent = text; messages.append(node); messages.scrollTop = messages.scrollHeight; return node; };
        const appendMixedText = (target, text) => {
            const english = /(\([^()\n]*[A-Za-z][^()\n]*\)|[A-Za-z][A-Za-z0-9]*(?:[ '-][A-Za-z][A-Za-z0-9]*)*)/g;
            let last = 0, match;
            while ((match = english.exec(text))) {
                target.append(document.createTextNode(text.slice(last, match.index)));
                const isolated = document.createElement("bdi"); isolated.dir = "ltr"; isolated.textContent = match[0]; target.append(isolated);
                last = match.index + match[0].length;
            }
            target.append(document.createTextNode(text.slice(last)));
        };
        const renderAnswer = (node, text) => {
            node.replaceChildren(); node.classList.add("assistant"); node.dir = "auto";
            const lines = text.replace(/\r/g, "").split("\n");
            let list = null, listType = "";
            const flushList = () => { list = null; listType = ""; };
            const isSeparator = line => line.split("|").map(cell => cell.trim()).filter(Boolean).length > 0
                && line.split("|").map(cell => cell.trim()).filter(Boolean).every(cell => /^:?-{3,}:?$/.test(cell));
            const cells = line => line.trim().replace(/^\|/, "").replace(/\|$/, "").split("|").map(cell => cell.trim());
            for (let index = 0; index < lines.length; index++) {
                const rawLine = lines[index];
                const line = rawLine.trim();
                if (!line) { flushList(); continue; }
                if (line.includes("|") && lines[index + 1]?.includes("|") && isSeparator(lines[index + 1].trim())) {
                    flushList();
                    const tableWrap = document.createElement("div"); tableWrap.className = "wa-table-wrap"; tableWrap.dir = "auto";
                    const table = document.createElement("table");
                    const thead = document.createElement("thead"), header = document.createElement("tr");
                    for (const value of cells(line)) { const th = document.createElement("th"); th.dir = "auto"; appendInline(th, value); header.append(th); }
                    thead.append(header); table.append(thead);
                    const tbody = document.createElement("tbody");
                    index += 2;
                    while (index < lines.length && lines[index].trim().includes("|")) {
                        const tr = document.createElement("tr");
                        for (const value of cells(lines[index])) { const td = document.createElement("td"); td.dir = "auto"; appendInline(td, value); tr.append(td); }
                        tbody.append(tr); index++;
                    }
                    index--;
                    table.append(tbody); tableWrap.append(table); node.append(tableWrap); continue;
                }
                const item = line.match(/^(?:[-*•]\s+|\d+[.)]\s+)(.+)$/);
                if (item) {
                    const type = /^\d/.test(line) ? "ol" : "ul";
                    if (!list || listType !== type) { list = document.createElement(type); list.dir = "auto"; node.append(list); listType = type; }
                    const li = document.createElement("li"); appendInline(li, item[1]); list.append(li); continue;
                }
                flushList();
                const paragraph = document.createElement("p"); paragraph.dir = "auto"; appendInline(paragraph, line); node.append(paragraph);
            }
            messages.scrollTop = messages.scrollHeight;
        };
        const appendInline = (target, text) => {
            const bold = /\*\*(.+?)\*\*/g;
            let last = 0, match;
            while ((match = bold.exec(text))) {
                appendMixedText(target, text.slice(last, match.index));
                const strong = document.createElement("strong"); appendMixedText(strong, match[1]); target.append(strong);
                last = match.index + match[0].length;
            }
            appendMixedText(target, text.slice(last));
        };
        const persistHistory = async () => {
            try { await window.TEAMLY.request("/api/workspace-assistant/session", { method: "PUT", body: { messages: history.slice(-100) } }); }
            catch { status.textContent = "Could not save this chat. Please try again."; }
        };
        try {
            const saved = await window.TEAMLY.request("/api/workspace-assistant/session");
            mascotIntroShown = saved.mascotIntroShown !== false;
            if (Array.isArray(saved.messages) && saved.messages.length) {
                messages.replaceChildren();
                for (const turn of saved.messages) {
                    if (!turn || !["user", "assistant"].includes(turn.role) || typeof turn.content !== "string") continue;
                    history.push({ role: turn.role, content: turn.content, figure: turn.figure || undefined });
                    const restored = addMessage(turn.content, turn.role === "user" ? "user" : "assistant");
                    if (turn.role === "assistant") renderAnswer(restored, turn.content);
                    if (turn.figure) {
                        const arabic = /[\u0621-\u064a]/.test(turn.content);
                        window.TEAMLY.request(`/api/workspace-assistant/figure/${encodeURIComponent(turn.figure)}?arabic=${arabic}`)
                            .then(data => restored.append(window.TEAMLY_AI.figure(data, arabic))).catch(() => {});
                    }
                }
            }
        } catch { /* Keep the assistant usable if session history is temporarily unavailable. */ }
        // Start the setup after thirty seconds, once the launcher is visible to the user.
        let decorationDue = false;
        const decorate = () => {
            if (decorationDue && !document.hidden && welcome.hidden && !root.classList.contains("is-open")) {
                launcher.classList.add("is-decorating");
                document.removeEventListener("visibilitychange", decorate);
            }
        };
        window.setTimeout(() => { decorationDue = true; decorate(); }, 30000);
        document.addEventListener("visibilitychange", decorate);
        const setOpen = value => { root.classList.toggle("is-open", value); launcher.setAttribute("aria-expanded", String(value)); if (value) { place(); input.focus(); } else { decorate(); scheduleCheck(); } };
        const closeWelcome = () => { welcome.hidden = true; root.classList.remove("has-welcome"); decorate(); };
        const scatterPaper = rect => {
            const colors = ["#74aa81", "#f1bc55", "#f39896", "#7ebfc8", "#b79bd0"];
            const x = rect.left + rect.width / 2;
            const y = rect.top + rect.height / 2;
            for (let i = 0; i < 16; i++) {
                const piece = document.createElement("span");
                piece.setAttribute("aria-hidden", "true");
                Object.assign(piece.style, {
                    position: "fixed", left: x + "px", top: y + "px", zIndex: "12011",
                    width: "5px", height: "9px", pointerEvents: "none",
                    backgroundColor: colors[i % colors.length]
                });
                document.body.append(piece);
                const angle = (i + Math.random() * .5) * Math.PI / 8;
                const radius = 48 + Math.random() * 64;
                const dx = Math.cos(angle) * radius, dy = Math.sin(angle) * radius;
                const spin = 180 + Math.random() * 240;
                const motion = piece.animate([
                    {transform: "scale(.4)", opacity: 1},
                    {transform: `translate(${dx}px, ${dy - 26}px) rotate(${spin}deg)`, offset: .56, opacity: 1},
                    {transform: `translate(${dx * 1.2}px, ${dy + 48}px) rotate(${spin * 1.8}deg)`, opacity: 0}
                ], {duration: 850 + Math.random() * 300, easing: "ease-out"});
                motion.onfinish = motion.oncancel = () => piece.remove();
            }
        };
        const flyAndPop = async (held, index, reduced) => {
            const rect = held.getBoundingClientRect();
            const balloon = held.cloneNode(false);
            balloon.classList.add("wa-airborne");
            Object.assign(balloon.style, { left: rect.left + "px", top: rect.top + "px" });
            document.body.append(balloon);
            held.hidden = true;
            const spread = index - 1;
            const dx = innerWidth / 2 + spread * 25 - rect.left - rect.width / 2;
            const dy = innerHeight / 2 - Math.abs(spread) * 12 - rect.top - rect.height / 2;
            try {
                await balloon.animate([
                    {transform: "translate(0,0)"},
                    {transform: "translate(" + (dx * .43 + spread * 32) + "px," + dy * .76 + "px) rotate(-9deg)"},
                    {transform: "translate(" + dx + "px," + dy + "px) scale(1.12)"}
                ], {duration: reduced ? 0 : 1750 + index * 160, easing: "ease-in-out", fill: "forwards"}).finished;
                if (!reduced) scatterPaper(balloon.getBoundingClientRect());
                balloon.classList.add("burst");
                await balloon.animate([{opacity:1}, {opacity:0}], {duration: reduced ? 0 : 320, fill:"forwards"}).finished;
            } finally {
                balloon.remove();
            }
        };
        const runMascotWelcome = async () => {
            if (mascotIntroShown || root.classList.contains("is-open") || !root.isConnected) return;
            launcher.querySelector(".wa-strings").remove();
            launcher.classList.add("is-surprised");
            const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
            const balloons = launcher.querySelectorAll(".wa-hand-balloon");
            await Promise.all(Array.from(balloons, (held, index) => flyAndPop(held, index, reduced)));
            launcher.classList.remove("is-surprised");
            if (!root.isConnected || root.classList.contains("is-open")) return;
            try {
                const result = await window.TEAMLY.request("/api/workspace-assistant/welcome", { method: "POST", body: {} });
                if (!result.show || !root.isConnected || root.classList.contains("is-open")) return;
            } catch { return; }
            welcome.hidden = false;
            root.classList.add("has-welcome");
            mascotIntroShown = true;
            root.querySelector(".wa-welcome-open").focus();
        };
        root.querySelector(".wa-welcome-close").addEventListener("click", closeWelcome);
        welcome.addEventListener("click", event => { if (event.target === welcome) closeWelcome(); });
        root.querySelector(".wa-welcome-open").addEventListener("click", () => { closeWelcome(); setOpen(true); });
        launcher.addEventListener("click", event => {
            if (suppressClick && event.detail !== 0) return;
            setOpen(!root.classList.contains("is-open"));
        });
        close.addEventListener("click", () => { setOpen(false); launcher.focus(); });
        document.addEventListener("keydown", event => {
            if (event.key !== "Escape") return;
            if (!welcome.hidden) closeWelcome();
            else if (root.classList.contains("is-open")) setOpen(false);
        });
        let cursor = new Date(Date.now() - 10 * 60 * 1000).toISOString();
        const seen = new Set();
        let firstPoll = true, sessionKeepAlive = Date.now();
        const pollRequests = async () => {
            try {
                const data = await window.TEAMLY.request(`/api/workspace-assistant/requests?sinceUtc=${encodeURIComponent(cursor)}`);
                cursor = new Date().toISOString();
                if (Date.now() - sessionKeepAlive > 8 * 60 * 1000) {
                    await window.TEAMLY.request("/api/workspace-assistant/session");
                    sessionKeepAlive = Date.now();
                }
                const requests = data.requests || [];
                const fresh = requests.filter(item => !seen.has(item.id));
                requests.forEach(item => seen.add(item.id));
                const pending = Number(data.pendingCount || 0);
                status.textContent = pending ? `${pending} ${pending === 1 ? "request needs" : "requests need"} your response.` : "No requests are waiting for your reply.";
                badge.textContent = pending > 9 ? "9+" : String(pending); badge.hidden = pending === 0;
                if (fresh.length) {
                    const newest = fresh[0];
                    const when = newest.scheduledFor || newest.eventDate;
                    const detail = `${newest.project} · ${newest.service || "Service"}${when ? ` · ${new Date(when).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true })}` : ""}`;
                    alert.replaceChildren();
                    alert.append(document.createTextNode(`New request: ${detail}`));
                    const link = document.createElement("a"); link.href = admin ? "/Admin/Requests/Index" : "/Provider/Requests/Index"; link.textContent = "View requests"; alert.append(document.createElement("br"), link);
                    alert.classList.add("is-visible");
                    showRequestPreview(alert.firstChild.textContent, true);
                    if (!firstPoll) {
                        const notificationText = `New request: ${detail}. Open Requests to review it.`;
                        addMessage(notificationText, "assistant"); history.push({ role: "assistant", content: notificationText }); void persistHistory();
                    }
                    if (root.classList.contains("is-open")) messages.scrollTop = messages.scrollHeight;
                }
                if (!fresh.length && !pending) {
                    preview.hidden = true;
                } else if (!fresh.length && preview.hidden && pending) {
                    showRequestPreview(status.textContent, firstPoll);
                }
                firstPoll = false;
            } catch { status.textContent = "Could not refresh requests. Retrying shortly."; }
        };
        if (!client) {
            void pollRequests();
            const pollTimer = window.setInterval(pollRequests, 15000);
            window.addEventListener("pagehide", () => window.clearInterval(pollTimer), { once: true });
        }
        form.addEventListener("submit", async event => {
            event.preventDefault();
            const question = input.value.trim(); if (!question || send.disabled) return;
            addMessage(question, "user"); history.push({ role: "user", content: question }); input.value = "";
            const setBusy = busy => root.querySelectorAll(".wa-send,.wa-new,.wa-prompts button").forEach(button => { button.disabled = busy; });
            setBusy(true);
            await persistHistory();
            const pendingMessage = addMessage("", "assistant");
            const thinking = document.createElement("div"); thinking.className = "ai-thinking";
            thinking.innerHTML = "<i></i><i></i><i></i><span></span>";
            thinking.lastChild.textContent = /[\u0621-\u064a]/.test(question) ? "بفكّر…" : "Thinking…";
            pendingMessage.append(thinking);
            try {
                const result = await window.TEAMLY.request("/api/workspace-assistant/ask", { method: "POST", body: { question, history: history.slice(-61, -1).map(turn => ({ role: turn.role, content: turn.content.slice(0, 3000) })) } });
                const arabic = /[\u0621-\u064a]/.test(result.answer);
                history.push({ role: "assistant", content: result.answer.slice(0, 4000), figure: result.figure?.name });
                renderAnswer(pendingMessage, result.answer);
                if (result.figure) pendingMessage.append(window.TEAMLY_AI.figure(result.figure, arabic));
                if (result.action) pendingMessage.append(window.TEAMLY_AI.action(result.action, arabic, text => {
                    history.push({ role: "assistant", content: text }); void persistHistory();
                    if (!client) void pollRequests();
                }));
                messages.scrollTop = messages.scrollHeight;
                await persistHistory();
            } catch (error) {
                pendingMessage.classList.add("error");
                const lastQuestion = history.findLast(turn => turn.role === "user" && /[a-z\u0621-\u064a]/i.test(turn.content));
                const arabic = /^[^a-z\u0621-\u064a]*[\u0621-\u064a]/i.test(lastQuestion?.content.replace(/\bTEAMLY\b/gi, "") || "");
                pendingMessage.textContent = arabic ? "ما قدرت أجاوبك هسا، جرّب مرة ثانية." : "I could not answer right now. Please try again.";
            }
            finally { setBusy(false); input.focus(); }
        });
        root.querySelector(".wa-prompts").addEventListener("click", event => {
            const prompt = event.target.closest("button");
            if (!prompt || prompt.disabled) return;
            input.value = prompt.textContent.trim();
            form.requestSubmit();
        });
        const greeting = `Hi, I'm Sara! ${introduction}`;
        root.querySelector(".wa-new").addEventListener("click", () => {
            history.length = 0;
            messages.replaceChildren();
            addMessage(greeting, "assistant").dataset.greeting = "";
            void persistHistory();
            input.focus();
        });
        window.setTimeout(runMascotWelcome, Math.max(0, flightStartsAt - performance.now()));
    };
    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", start, { once: true }); else start();
})();
