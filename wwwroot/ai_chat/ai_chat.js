document.addEventListener("DOMContentLoaded", async function () {

    let currentUser = null;
    try { currentUser = await window.TEAMLY.me(); } catch (error) { currentUser = null; }
    // Chats are saved for clients. Other accounts can ask, as a visitor does.
    if (!currentUser?.roles.includes("Client")) currentUser = null;
    const isLoggedIn = Boolean(currentUser);
    const layout = document.querySelector(".ai-layout");
    const sidebarContainer = document.getElementById("sidebar-container");
    if (layout) layout.classList.toggle("ai-guest", !isLoggedIn);
    if (sidebarContainer) sidebarContainer.hidden = !isLoggedIn;

    // ==================================
    // 1. User Information
    // ==================================

    const welcomeGreeting = document.getElementById("welcomeGreeting");
    const welcomeName = document.getElementById("welcomeName");
    const signedInName = currentUser?.displayName || "";
    if (isLoggedIn) {
        welcomeGreeting.textContent = "Hello,";
        welcomeName.textContent = signedInName || "there";
    } else {
        welcomeGreeting.textContent = "Welcome to";
        welcomeName.textContent = "TEAMLY";
    }


    // ==================================
    // 2. Load Existing Sidebar
    // ==================================

    if (isLoggedIn && sidebarContainer) fetch("../sidebar_client/sidbar.html")
        .then(function (response) {
            if (!response.ok) {
                throw new Error("Sidebar file was not found.");
            }

            return response.text();
        })
        .then(function (html) {
            sidebarContainer.innerHTML = html;
            const script = document.createElement("script");
            script.src = "../sidebar_client/sidbar.js";
            document.body.appendChild(script);
        })
        .catch(function (error) {
            console.warn("Could not load the sidebar:", error);
        });


    // ==================================
    // 3. Chat Elements
    // ==================================

    const chatForm = document.getElementById("chatForm");
    const chatInput = document.getElementById("chatInput");
    document.querySelectorAll(".planner-prompts button").forEach(button => {
        button.addEventListener("click", () => {
            if (chatInput.value || chatInput.disabled) return;
            chatInput.value = button.dataset.idea;
            chatInput.dispatchEvent(new Event("input", { bubbles: true }));
            chatInput.focus({ preventScroll: true });
        });
    });
    const chatMessages = document.getElementById("chatMessages");
    // Keep the composer outside the scrollable conversation, even on short screens.
    const chatSection = chatMessages.closest(".chat-section");
    const conversationPane = document.createElement("div");
    conversationPane.className = "conversation-pane";
    const historyPanel = document.getElementById("chatHistoryPanel");
    const welcome = chatSection.querySelector(".chat-welcome");
    welcome.after(conversationPane);
    conversationPane.append(historyPanel, chatMessages);
    // On small screens let the banner scroll away to leave room for messages.
    const compactChat = matchMedia("(max-width: 760px), (max-height: 620px)");
    function placeWelcome() {
        if (compactChat.matches) conversationPane.prepend(welcome);
        else conversationPane.before(welcome);
    }
    placeWelcome();
    compactChat.addEventListener("change", placeWelcome);
    const historyList = document.getElementById("chatHistoryList");
    const historyEmpty = document.getElementById("chatHistoryEmpty");
    const toggleHistoryButton = document.getElementById("toggleHistoryButton");
    const closeHistoryButton = document.getElementById("closeHistoryButton");
    const newChatButton = document.getElementById("newChatButton");
    const cancelEditButton = document.getElementById("cancelEditButton");
    const sendButton = chatForm.querySelector(".send-button");
    const deleteChatDialog = document.getElementById("deleteChatDialog");
    const deleteChatName = document.getElementById("deleteChatName");
    const cancelDeleteChatButton = document.getElementById("cancelDeleteChat");
    const confirmDeleteChatButton = document.getElementById("confirmDeleteChat");

    const summaryEmpty = document.getElementById("summaryEmpty");
    const summaryDetails = document.getElementById("summaryDetails");



    // ==================================
    // 4. Project Data
    // ==================================

    const createEmptyProject = () => ({
        type: "", services: [], description: [], date: "", location: "", budget: "",
    });
    const projectSummaryMarker = "\n<!--TEAMLY_PROJECT_SUMMARY:";
    let project = createEmptyProject();
    const greeting = "Hi! I'm TEAMLY AI. Tell me about your project, and I'll help you identify the services you need, organize your plans, and build your team.";
    let conversations = [];
    let currentConversation = null;
    let editingMessageIndex = null;
    let pendingDeleteId = null;
    let persistenceQueue = Promise.resolve();

    function parseStoredAssistantMessage(content) {
        const markerIndex = content.lastIndexOf(projectSummaryMarker);
        if (markerIndex < 0) return { text: content, projectSummary: null };
        const jsonStart = markerIndex + projectSummaryMarker.length;
        const jsonEnd = content.indexOf("-->", jsonStart);
        if (jsonEnd < 0) return { text: content, projectSummary: null };
        try {
            return {
                text: content.slice(0, markerIndex).trimEnd(),
                projectSummary: JSON.parse(content.slice(jsonStart, jsonEnd))
            };
        } catch {
            return { text: content.slice(0, markerIndex).trimEnd(), projectSummary: null };
        }
    }

    function applyProjectSummary(summary, shouldRender = true) {
        if (!summary) return;
        const type = summary.project_type ?? summary.projectType;
        const details = summary.project_details ?? summary.projectDetails;
        if (type) project.type = type;
        if (Array.isArray(summary.services) && summary.services.length) project.services = [...new Set(summary.services)];
        if (details) project.description = [details];
        if (summary.date) project.date = summary.date;
        if (summary.location) project.location = summary.location;
        if (summary.budget === 0 || summary.budget) project.budget = summary.budget;
        if (shouldRender) updateSummary();
    }

    // The form fields of an MVC action.
    const fields = values => {
        const data = new FormData();
        Object.entries(values).forEach(([key, value]) => { if (value != null) data.append(key, value); });
        return data;
    };
    const saveMessage = (conversation, message) => window.TEAMLY.request("/Client/AiChat/Save", {
        method: "POST", body: fields({ id: conversation.serverId, messageId: message.serverId, content: message.text })
    });

    function persistConversations() {
        if (!isLoggedIn) return Promise.resolve();
        const saveTask = persistenceQueue.then(async () => {
            for (const conversation of conversations) {
                if (!conversation.serverId) {
                    const created = await window.TEAMLY.request("/Client/AiChat/Create", { method: "POST" });
                    conversation.serverId = created.id;
                }
                for (const message of conversation.messages) {
                    if (message.sender !== "user") continue;
                    if (!message.serverId) {
                        const saved = await saveMessage(conversation, message);
                        message.serverId = saved.id;
                        message.syncedText = message.text;
                    } else if (message.syncedText !== message.text) {
                        const saved = await saveMessage(conversation, message);
                        message.syncedText = message.text;
                        if (saved?.title) conversation.serverTitle = saved.title;
                    }
                }
            }
        });
        // Keep the queue usable after a failure, but return the real rejection to the action that needs it.
        persistenceQueue = saveTask.catch(error => {
            console.error("Could not save chat history to TEAMLYDB:", error);
        });
        return saveTask;
    }
    function conversationTitle(conversation) {
        const firstUserMessage = conversation.messages.find((item) => item.sender === "user");
        return firstUserMessage ? firstUserMessage.text.slice(0, 46) : "New Chat";
    }

    function renderHistory() {
        historyList.replaceChildren();
        const ordered = [...conversations].sort((a, b) => (b.updatedAt || 0) - (a.updatedAt || 0));
        historyEmpty.hidden = ordered.length > 0;
        ordered.forEach((conversation) => {
            const entry = document.createElement("div");
            entry.className = "chat-history-entry";
            const button = document.createElement("button");
            button.type = "button";
            button.className = "chat-history-item" + (currentConversation && currentConversation.id === conversation.id ? " is-active" : "");
            button.setAttribute("aria-current", currentConversation && currentConversation.id === conversation.id ? "true" : "false");

            const title = document.createElement("span");
            title.className = "chat-history-item-title";
            title.textContent = conversationTitle(conversation);
            const meta = document.createElement("span");
            meta.className = "chat-history-item-meta";
            const date = new Date(conversation.updatedAt || Date.now());
            meta.textContent = date.toLocaleDateString(undefined, { month: "short", day: "numeric", year: "numeric" }) + " · " + Math.max(0, conversation.messages.filter((item) => item.sender === "user").length) + " messages";
            button.append(title, meta);
            button.addEventListener("click", () => openConversation(conversation.id));
            const deleteButton = document.createElement("button");
            deleteButton.type = "button";
            deleteButton.className = "delete-chat-button";
            deleteButton.setAttribute("aria-label", "Delete chat: " + conversationTitle(conversation));
            deleteButton.title = "Delete chat";
            deleteButton.innerHTML = '<i class="fa fa-times" aria-hidden="true"></i>';
            deleteButton.addEventListener("click", () => askToDeleteConversation(conversation.id));
            entry.append(button, deleteButton);
            historyList.appendChild(entry);
        });
    }

    function askToDeleteConversation(id) {
        const conversation = conversations.find((item) => item.id === id);
        if (!conversation) return;
        pendingDeleteId = id;
        deleteChatName.textContent = conversationTitle(conversation);
        deleteChatDialog.showModal();
        cancelDeleteChatButton.focus();
    }

    function deleteConversation(id) {
        const deletedConversation = conversations.find((item) => item.id === id);
        if (!deletedConversation) return;
        if (deletedConversation.serverId) {
            window.TEAMLY.request(`/Client/AiChat/Delete/${deletedConversation.serverId}`, { method: "POST" })
                .catch(error => console.error("Could not delete saved chat:", error));
        }
        conversations = conversations.filter((item) => item.id !== id);
            persistConversations().catch(error => console.error("Could not save chat history:", error));
        if (currentConversation && currentConversation.id === id) {
            const next = [...conversations].sort((a, b) => (b.updatedAt || 0) - (a.updatedAt || 0))[0];
            if (next) openConversation(next.id);
            else {
                currentConversation = null;
                project = createEmptyProject();
                chatMessages.replaceChildren();
                renderStoredMessage({ sender: "ai", text: greeting });
                showSummaryStatus("");
                summaryEmpty.hidden = false;
                summaryDetails.hidden = true;
                cancelMessageEdit();
                renderHistory();
            }
        } else {
            renderHistory();
        }
    }

    function setHistoryOpen(isOpen) {
        historyPanel.hidden = !isOpen;
        if (isOpen) conversationPane.scrollTop = 0;
        toggleHistoryButton.setAttribute("aria-expanded", String(isOpen));
    }

    function splitMarkdownTableRow(line) {
        const cells = [];
        let cell = "";
        for (let index = 0; index < line.length; index++) {
            if (line[index] === "\\" && line[index + 1] === "|") {
                cell += "|";
                index++;
            } else if (line[index] === "|") {
                cells.push(cell.trim());
                cell = "";
            } else {
                cell += line[index];
            }
        }
        cells.push(cell.trim());
        if (!cells[0]) cells.shift();
        if (!cells[cells.length - 1]) cells.pop();
        return cells;
    }

    function appendInlineFormatting(element, text) {
        const pattern = /(\*\*[^*]+\*\*|`[^`]+`|\[[^\]]+\]\([^)]+\))/g;
        let lastIndex = 0;
        for (const match of text.matchAll(pattern)) {
            if (match.index > lastIndex) element.append(document.createTextNode(text.slice(lastIndex, match.index)));
            const token = match[0];
            if (token.startsWith("**")) {
                const strong = document.createElement("strong");
                strong.textContent = token.slice(2, -2);
                element.append(strong);
            } else if (token.startsWith("`")) {
                const code = document.createElement("code");
                code.textContent = token.slice(1, -1);
                element.append(code);
            } else {
                const linkMatch = token.match(/^\[([^\]]+)\]\(([^)]+)\)$/);
                let linkUrl = null;
                try {
                    if (linkMatch) linkUrl = new URL(linkMatch[2], window.location.origin);
                } catch { /* Keep malformed model links as plain text. */ }
                if (linkMatch && linkUrl && linkUrl.origin === window.location.origin) {
                    const link = document.createElement("a");
                    link.href = linkUrl.pathname + linkUrl.search + linkUrl.hash;
                    link.textContent = linkMatch[1];
                    element.append(link);
                } else {
                    element.append(document.createTextNode(token));
                }
            }
            lastIndex = match.index + token.length;
        }
        if (lastIndex < text.length) element.append(document.createTextNode(text.slice(lastIndex)));
    }

    function renderAssistantMarkdown(container, text) {
        const lines = String(text || "").replace(/\r/g, "").split("\n");
        const isTableSeparator = (line) => {
            const cells = splitMarkdownTableRow(line);
            return cells.length > 1 && cells.every(cell => /^:?-{3,}:?$/.test(cell));
        };
        const isTableStart = (index) => index + 1 < lines.length
            && lines[index].trim().startsWith("|") && isTableSeparator(lines[index + 1]);
        const isList = (line) => /^\s*(?:[-*]|\d+\.)\s+/.test(line);

        for (let index = 0; index < lines.length;) {
            const line = lines[index].trim();
            if (!line) { index++; continue; }

            if (isTableStart(index)) {
                const headers = splitMarkdownTableRow(lines[index]);
                index += 2;
                const tableWrap = document.createElement("div");
                tableWrap.className = "ai-table-scroll";
                tableWrap.dir = "auto";
                const table = document.createElement("table");
                table.className = "ai-response-table";
                const head = document.createElement("thead");
                const headerRow = document.createElement("tr");
                headers.forEach(label => {
                    const cell = document.createElement("th");
                    cell.dir = "auto";
                    appendInlineFormatting(cell, label);
                    headerRow.append(cell);
                });
                head.append(headerRow);
                table.append(head);
                const body = document.createElement("tbody");
                while (index < lines.length && lines[index].trim().startsWith("|")) {
                    const values = splitMarkdownTableRow(lines[index++]);
                    const row = document.createElement("tr");
                    headers.forEach((_, cellIndex) => {
                        const cell = document.createElement("td");
                        cell.dir = "auto";
                        appendInlineFormatting(cell, values[cellIndex] || "—");
                        row.append(cell);
                    });
                    body.append(row);
                }
                table.append(body);
                tableWrap.append(table);
                container.append(tableWrap);
                continue;
            }

            const heading = line.match(/^#{1,3}\s+(.+)$/);
            if (heading) {
                const title = document.createElement("h4");
                title.dir = "auto";
                appendInlineFormatting(title, heading[1]);
                container.append(title);
                index++;
                continue;
            }

            if (isList(line)) {
                const ordered = /^\d+\./.test(line);
                const list = document.createElement(ordered ? "ol" : "ul");
                list.dir = "auto";
                while (index < lines.length && isList(lines[index])) {
                    const item = document.createElement("li");
                    appendInlineFormatting(item, lines[index++].trim().replace(/^(?:[-*]|\d+\.)\s+/, ""));
                    list.append(item);
                }
                container.append(list);
                continue;
            }

            const paragraph = document.createElement("p");
            paragraph.className = "ai-formatted-paragraph";
            paragraph.dir = "auto";
            const paragraphLines = [line];
            index++;
            while (index < lines.length && lines[index].trim()
                && !/^#{1,3}\s+/.test(lines[index].trim()) && !isList(lines[index]) && !isTableStart(index)) {
                paragraphLines.push(lines[index++].trim());
            }
            appendInlineFormatting(paragraph, paragraphLines.join(" "));
            container.append(paragraph);
        }
    }

    function renderStoredMessage(item, index) {
        if (item.sender === "ai" && !item.text && item.projectSummary) return null;
        const message = document.createElement("div");
        if (item.sender === "ai" && item.text === greeting) message.dataset.greeting = "true";
        message.className = "message " + (item.sender === "user" ? "user-message" : "ai-message");
        if (item.sender === "ai") {
            const avatar = document.createElement("div");
            avatar.className = "message-avatar";
            const icon = document.createElement("i");
            icon.className = "fa fa-magic";
            icon.setAttribute("aria-hidden", "true");
            avatar.appendChild(icon);
            message.appendChild(avatar);
        }
        const content = document.createElement("div");
        content.className = "message-content";
        if (item.sender === "ai") {
            renderAssistantMarkdown(content, item.text);
        } else {
            const paragraph = document.createElement("p");
            paragraph.dir = "auto";
            paragraph.textContent = item.text;
            content.appendChild(paragraph);
        }
        message.appendChild(content);
        if (item.sender === "user") {
            const editButton = document.createElement("button");
            editButton.type = "button";
            editButton.className = "edit-message-button";
            editButton.setAttribute("aria-label", "Edit your message");
            editButton.title = "Edit message";
            editButton.innerHTML = '<i class="fa fa-pencil" aria-hidden="true"></i>';
            editButton.addEventListener("click", () => beginMessageEdit(index));
            message.appendChild(editButton);
        }
        chatMessages.appendChild(message);
        return message;
    }

    function beginMessageEdit(index) {
        const item = currentConversation && currentConversation.messages[index];
        if (!item || item.sender !== "user") return;
        editingMessageIndex = index;
        chatInput.value = item.text;
        chatInput.style.height = "auto";
        chatInput.style.height = Math.min(chatInput.scrollHeight, 120) + "px";
        cancelEditButton.hidden = false;
        sendButton.setAttribute("aria-label", "Save edited message");
        sendButton.title = "Save edited message";
        chatInput.focus({ preventScroll: true });
    }

    function cancelMessageEdit() {
        editingMessageIndex = null;
        chatInput.value = "";
        chatInput.style.height = "auto";
        cancelEditButton.hidden = true;
        sendButton.setAttribute("aria-label", "Send message");
        sendButton.title = "Send message";
    }

    function rebuildProjectFromConversation() {
        project = createEmptyProject();
        currentConversation.messages
            .forEach((item) => {
                if (item.sender === "user") analyzeMessage(item.text);
                else if (item.projectSummary) applyProjectSummary(item.projectSummary, false);
            });
        currentConversation.project = JSON.parse(JSON.stringify(project));
        updateSummary();
    }

    async function loadProjectSummaryIfMissing(conversation) {
        if (!isLoggedIn || !conversation.serverId || conversation.summaryLoading || conversation.summaryAttempted
            || !conversation.messages.some(message => message.sender === "user")
            || conversation.messages.some(message => message.projectSummary)) return;

        conversation.summaryLoading = true;
        conversation.summaryAttempted = true;
        if (currentConversation === conversation) {
            showSummaryStatus("Organizing the details from this conversation…");
        }
        try {
            const result = await window.TEAMLY.request(`/Client/AiAssistant/Summary/${conversation.serverId}`, { method: "POST" });
            const latestAssistant = [...conversation.messages].reverse().find(message => message.sender === "ai" && message !== conversation.messages[0]);
            if (latestAssistant) latestAssistant.projectSummary = result.projectSummary;
            else conversation.messages.push({ sender: "ai", text: "", projectSummary: result.projectSummary });
            if (currentConversation === conversation) {
                showSummaryStatus("");
                applyProjectSummary(result.projectSummary);
                conversation.project = JSON.parse(JSON.stringify(project));
                renderHistory();
            }
        } catch (error) {
            console.error("Could not refresh the saved project summary:", error);
            if (currentConversation === conversation) {
                showSummaryStatus("Project summary could not be refreshed. You can keep chatting to update it.");
            }
        } finally {
            conversation.summaryLoading = false;
        }
    }

    function openConversation(id) {
        const selected = conversations.find((item) => item.id === id);
        if (!selected) return;
        currentConversation = selected;
        project = Object.assign(createEmptyProject(), selected.project || {});
        project.services = Array.isArray(project.services) ? project.services : [];
        project.description = Array.isArray(project.description) ? project.description : [];
        selected.messages.forEach(message => {
            if (message.projectSummary) applyProjectSummary(message.projectSummary, false);
        });
        chatMessages.replaceChildren();
        selected.messages.forEach(renderStoredMessage);
        updateSummary();
        cancelMessageEdit();
        setHistoryOpen(false);
        renderHistory();
        conversationPane.scrollTop = conversationPane.scrollHeight;
        loadProjectSummaryIfMissing(selected);
    }

    function startNewConversation() {
        project = createEmptyProject();
        currentConversation = {
            id: Date.now().toString(36) + Math.random().toString(36).slice(2, 8),
            updatedAt: Date.now(),
            messages: [{ sender: "ai", text: greeting }],
            project: project
        };
        conversations.push(currentConversation);
        persistConversations().catch(error => console.error("Could not save new AI chat:", error));
        chatMessages.replaceChildren();
        renderStoredMessage(currentConversation.messages[0]);
        showSummaryStatus("");
        summaryEmpty.hidden = false;
        summaryDetails.hidden = true;
        chatInput.value = "";
        chatInput.style.height = "auto";
        cancelMessageEdit();
        setHistoryOpen(false);
        renderHistory();
        chatInput.focus({ preventScroll: true });
    }


    // ==================================
    // 5. Add Chat Message
    // ==================================

    function addMessage(text, sender) {
        if (!currentConversation) startNewConversation();
        currentConversation.messages.push({ sender: sender, text: text });
        currentConversation.updatedAt = Date.now();
        currentConversation.project = JSON.parse(JSON.stringify(project));
        const message = renderStoredMessage({ sender: sender, text: text }, currentConversation.messages.length - 1);
        const saveTask = persistConversations();
        renderHistory();

        const pane = conversationPane.getBoundingClientRect();
        const row = message.getBoundingClientRect();
        if (row.bottom > pane.bottom || row.top < pane.top) {
            conversationPane.scrollBy({
                top: Math.min(row.top - pane.top, row.bottom - pane.bottom + 12),
                behavior: "smooth"
            });
        }
        return saveTask;
    }

    toggleHistoryButton.addEventListener("click", () => setHistoryOpen(historyPanel.hidden));
    closeHistoryButton.addEventListener("click", () => setHistoryOpen(false));
    newChatButton.addEventListener("click", startNewConversation);
    cancelEditButton.addEventListener("click", cancelMessageEdit);
    cancelDeleteChatButton.addEventListener("click", () => {
        pendingDeleteId = null;
        deleteChatDialog.close();
        toggleHistoryButton.focus();
    });
    confirmDeleteChatButton.addEventListener("click", () => {
        const id = pendingDeleteId;
        pendingDeleteId = null;
        deleteChatDialog.close();
        if (id) deleteConversation(id);
        toggleHistoryButton.focus();
    });
    if (isLoggedIn) {
        try {
            const saved = await window.TEAMLY.request("/Client/AiChat/Conversations");
            conversations = await Promise.all(saved.map(async item => {
                const storedMessages = await window.TEAMLY.request(`/Client/AiChat/Messages/${item.id}`);
                const messages = [{ sender: "ai", text: greeting }, ...storedMessages.map(message => {
                    const stored = message.role === "assistant"
                        ? parseStoredAssistantMessage(message.content)
                        : { text: message.content, projectSummary: null };
                    return {
                        sender: message.role === "assistant" ? "ai" : "user",
                        text: stored.text,
                        projectSummary: stored.projectSummary,
                        serverId: message.id,
                        syncedText: message.content
                    };
                })];
                project = createEmptyProject();
                messages.forEach(message => {
                    if (message.sender === "user") analyzeMessage(message.text);
                    else if (message.projectSummary) applyProjectSummary(message.projectSummary, false);
                });
                return {
                    id: `db-${item.id}`, serverId: item.id, serverTitle: item.title,
                    updatedAt: new Date(item.updatedAt).getTime(), messages,
                    project: JSON.parse(JSON.stringify(project))
                };
            }));
        } catch (error) {
            console.error("Could not load saved TEAMLY AI conversations:", error);
        }
    }
    const mostRecentConversation = [...conversations].sort((a, b) => (b.updatedAt || 0) - (a.updatedAt || 0))[0];
    if (mostRecentConversation) openConversation(mostRecentConversation.id);
    else startNewConversation();


    // ==================================
    // 6. Analyze Project Information
    // ==================================

    function analyzeMessage(text) {

        const normalizedText = text
            .replace(/[٠-٩]/g, digit => String("٠١٢٣٤٥٦٧٨٩".indexOf(digit)))
            .replace(/[۰-۹]/g, digit => String("۰۱۲۳۴۵۶۷۸۹".indexOf(digit)));
        const lowerText = normalizedText.toLowerCase();

        // Project types
        const projectTypes = [
            {
                name: "Wedding",
                keywords: ["wedding", "bride", "groom", "marriage", "زفاف", "عرس", "زواج"]
            },
            {
                name: "Birthday",
                keywords: ["birthday", "عيد ميلاد", "حفلة ميلاد"]
            },
            {
                name: "Corporate Event",
                keywords: [
                    "corporate event",
                    "company event",
                    "conference", "مؤتمر", "فعالية شركة", "حدث شركة"
                ]
            },
            {
                name: "Graduation",
                keywords: ["graduation", "تخرج", "حفلة تخرج"]
            },
            {
                name: "Engagement",
                keywords: ["engagement", "خطوبة", "حفلة خطوبة"]
            },
            {
                name: "Private Event",
                keywords: ["party", "celebration", "event", "حفلة", "فعالية", "مناسبة"]
            }
        ];

        for (const item of projectTypes) {

            if (
                item.keywords.some(function (keyword) {
                    return lowerText.includes(keyword);
                })
            ) {
                project.type = item.name;
                break;
            }
        }


        // Services
        const services = [
            {
                name: "Photography",
                keywords: ["photography", "photographer", "photos", "تصوير", "مصور", "مصورين", "تصوير فوتوغرافي"]
            },
            {
                name: "Videography",
                keywords: ["videography", "videographer", "video", "فيديو", "فيديوغرافي", "تصوير فيديو"]
            },
            {
                name: "Decoration",
                keywords: ["decoration", "decorator", "decor", "ديكور", "زينة", "تزيين"]
            },
            {
                name: "Catering",
                keywords: ["catering", "food", "caterer", "ضيافة", "تموين", "طعام", "أكل"]
            },
            {
                name: "DJ & Music",
                keywords: ["dj", "music", "musician", "دي جي", "ديجاي", "موسيقى"]
            },
            {
                name: "Hall & Venue",
                keywords: ["hall", "venue", "قاعة", "صالة", "مكان الحفل"]
            }
        ];

        services.forEach(function (item) {

            const found = item.keywords.some(function (keyword) {
                return lowerText.includes(keyword);
            });

            if (found && !project.services.includes(item.name)) {
                project.services.push(item.name);
            }
        });


        // Date detection: examples 12/10 or 12/10/2026
        const dateMatch = normalizedText.match(
            /\b\d{1,2}[/-]\d{1,2}(?:[/-]\d{2,4})?\b/
        );

        if (dateMatch) {
            project.date = dateMatch[0];
        }


        // Budget detection: examples 500 JOD, JOD 500, $500
        const budgetMatch = normalizedText.match(
            /(?:\$|jod\s*|jd\s*)\s*\d+(?:[,.]\d+)?|\d+(?:[,.]\d+)?\s*(?:jod|jd|dollars?|دينار(?:\s+أردني)?|دنانير)(?=\s|$|[,.])/i
        );

        if (budgetMatch) {
            project.budget = budgetMatch[0];
        }


        // Location detection:
        // Examples: Location: Amman / in Irbid / in Aqaba
        const locations = [
            ["Amman", ["amman", "عمان", "عمّان"]], ["Irbid", ["irbid", "إربد", "اربد"]],
            ["Aqaba", ["aqaba", "العقبة", "عقبة"]], ["Zarqa", ["zarqa", "الزرقاء", "زرقاء"]],
            ["Salt", ["salt", "السلط", "سلط"]], ["Madaba", ["madaba", "مادبا"]],
            ["Jerash", ["jerash", "جرش"]], ["Ajloun", ["ajloun", "عجلون"]],
            ["Karak", ["karak", "الكرك", "كرك"]]
        ];
        const matchedLocation = locations.find(([, names]) => names.some(name => lowerText.includes(name)));
        if (matchedLocation) project.location = matchedLocation[0];


        updateSummary();
    }


    // ==================================
    // 7. Update Project Summary
    // ==================================

    function showSummaryStatus(text) {
        const status = document.getElementById("summaryStatus");
        status.hidden = !text;
        status.textContent = text;
    }

    function summaryValue(value) {
        const text = String(value ?? "").trim();
        return /^(?:not specified(?: yet)?|not provided|unknown|n\/a|none|null|غير محدد(?: بعد)?|[-—])$/i.test(text) ? "" : text;
    }

    function updateSummary() {
        showSummaryStatus("");
        const fields = {
            summaryType: project.type,
            summaryServices: project.services.map(summaryValue).filter(Boolean).join(", "),
            summaryDescription: project.description.map(summaryValue).filter(Boolean).join(" ").slice(0, 350),
            summaryDate: project.date,
            summaryLocation: project.location,
            summaryBudget: project.budget
        };
        let hasDetails = false;
        for (const [id, value] of Object.entries(fields)) {
            const element = document.getElementById(id);
            const text = summaryValue(value);
            element.dir = "auto";
            element.textContent = text;
            element.closest(".summary-item").hidden = !text;
            if (text) hasDetails = true;
        }
        const meta = summaryDetails.querySelector(".summary-meta-row");
        meta.hidden = !meta.querySelector(".summary-item:not([hidden])");
        summaryEmpty.hidden = hasDetails;
        summaryDetails.hidden = !hasDetails;
    }

    // ==================================
    // 8. Send Message
    // ==================================

    // Charts and action cards belong to the live reply. The saved chat keeps its text.
    function attachCards(message, result) {
        const content = message?.querySelector(".message-content");
        if (!content || !window.TEAMLY_AI) return;
        const arabic = /[\u0621-\u064a]/.test(result.answer);
        if (result.figure) content.append(window.TEAMLY_AI.figure(result.figure, arabic));
        if (result.action) content.append(window.TEAMLY_AI.action(result.action, arabic));
        message.scrollIntoView({ block: "nearest" });
    }

    async function requestReply(conversation, message) {
        if (!isLoggedIn) {
            const turns = conversation.messages.slice(-20).map(item => ({
                role: item.sender === "user" ? "user" : "assistant",
                content: item.text.slice(0, item.sender === "user" ? 2000 : 6000)
            }));
            return window.TEAMLY.request("/Client/AiAssistant/GuestReply", { method: "POST", body: turns });
        }
        if (!conversation.serverId || !message.serverId || message.syncedText !== message.text)
            throw new Error("Your message could not be saved. Please retry.");
        return window.TEAMLY.request(`/Client/AiAssistant/Reply/${conversation.serverId}`, {
            method: "POST", body: fields({ messageId: message.serverId })
        });
    }
    chatForm.addEventListener("submit", async function (event) {

        event.preventDefault();

        const text = chatInput.value.trim();

        if (!text) {
            return;
        }
        if (editingMessageIndex !== null) {
            const editedIndex = editingMessageIndex;
            if (!currentConversation || !currentConversation.messages[editedIndex] || currentConversation.messages[editedIndex].sender !== "user") {
                cancelMessageEdit();
                return;
            }

            currentConversation.messages[editedIndex].text = text;
            currentConversation.messages.splice(editedIndex + 1);
            rebuildProjectFromConversation();
            currentConversation.updatedAt = Date.now();
            currentConversation.project = JSON.parse(JSON.stringify(project));
            chatInput.value = "";
            chatInput.style.height = "auto";
            chatMessages.replaceChildren();
            currentConversation.messages.forEach(renderStoredMessage);
            cancelMessageEdit();
            renderHistory();
            const editedUserMessage = currentConversation.messages[editedIndex];
            const loading = renderStoredMessage({ sender: "ai", text: "TEAMLY AI is thinking…" });
            loading.classList.add("is-loading");
            sendButton.disabled = true;
            try {
                await persistConversations();
                const result = await requestReply(currentConversation, editedUserMessage);
                loading.remove();
                const assistantMessage = {
                    sender: "ai", text: result.answer, serverId: result.messageId,
                    projectSummary: result.projectSummary
                };
                currentConversation.messages.push(assistantMessage);
                applyProjectSummary(result.projectSummary);
                currentConversation.project = JSON.parse(JSON.stringify(project));
                attachCards(renderStoredMessage(currentConversation.messages[currentConversation.messages.length - 1], currentConversation.messages.length - 1), result);
                currentConversation.updatedAt = Date.now();
                renderHistory();
            } catch (error) {
                loading.querySelector("p").textContent = error.message || "Could not get an AI response. Check that Ollama is running.";
                loading.classList.add("is-error");
            } finally {
                sendButton.disabled = false;
            }
            return;
        }

        // Clear the composer as soon as a new message is accepted.
        chatInput.value = "";
        chatInput.style.height = "auto";

        const userSaveTask = addMessage(text, "user");
        analyzeMessage(text);
        const userMessage = currentConversation.messages[currentConversation.messages.length - 1];
        const replyConversation = currentConversation;
        const loading = renderStoredMessage({ sender: "ai", text: "TEAMLY AI is thinking…" });
        loading.classList.add("is-loading");
        sendButton.disabled = true;
        try {
            await userSaveTask;
            const result = await requestReply(replyConversation, userMessage);
            loading.remove();
            const assistantMessage = {
                sender: "ai", text: result.answer, serverId: result.messageId,
                projectSummary: result.projectSummary
            };
            replyConversation.messages.push(assistantMessage);
            applyProjectSummary(result.projectSummary);
            replyConversation.project = JSON.parse(JSON.stringify(project));
            replyConversation.updatedAt = Date.now();
            attachCards(renderStoredMessage(replyConversation.messages[replyConversation.messages.length - 1], replyConversation.messages.length - 1), result);
            renderHistory();
        } catch (error) {
            loading.querySelector("p").textContent = error.message || "Could not get an AI response. Check that Ollama is running.";
            loading.classList.add("is-error");
        } finally {
            sendButton.disabled = false;
        }
    });


    // ==================================
    // 9. Auto Resize Input
    // ==================================

    chatInput.addEventListener("input", function () {

        chatInput.style.height = "auto";

        chatInput.style.height =
            Math.min(chatInput.scrollHeight, 120) + "px";
    });
});
