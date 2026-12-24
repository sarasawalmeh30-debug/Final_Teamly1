// ======================================
// TEAMLY CHAT
// Demo frontend functionality
// ======================================

const messagesArea = document.getElementById("messages-area");
messagesArea.replaceChildren();
document.querySelector(".conversation-list").hidden = true;
document.getElementById("project-details-card").hidden = true;
document.getElementById("zoom-button").hidden = true;
const messageForm = document.getElementById("message-form");
const messageInput = document.getElementById("message-input");
const sendButton = document.getElementById("send-button");
const attachButton = document.getElementById("attach-button");
const imageInput = document.getElementById("image-input");

const usageText = document.getElementById("usage-text");
const usageCount = document.getElementById("usage-count");
const usageProgress = document.getElementById("usage-progress");

const paymentPrompt = document.getElementById("payment-prompt");
const unlockChatButton = document.getElementById("unlock-chat-button");

const characterCount = document.getElementById("character-count");
const chatParams = new URLSearchParams(window.location.search);
const isProviderView = chatParams.get("role") === "provider";
let currentUserName = "You";

const MAX_MESSAGE_LENGTH = 250;

const conversationTitle = document.getElementById("conversation-title");
const conversationSubtitle = document.getElementById("conversation-subtitle");
let conversationButtons = [...document.querySelectorAll("[data-conversation]")];
let serverConversations = new Map();
let serverProjectIds = new Map();
let currentUser = null;
const conversations = {};

function setupConversationPanel() {
    const panel = document.querySelector(".project-sidebar");
    const compact = matchMedia("(max-width: 1150px)");
    panel.id = "chat-project-panel";
    document.querySelector(".chat-header-actions").insertAdjacentHTML("afterbegin",
        '<button type="button" class="project-panel-toggle" popovertarget="chat-project-panel">Conversations</button>');
    panel.insertAdjacentHTML("afterbegin",
        '<button type="button" class="project-panel-close" popovertarget="chat-project-panel" popovertargetaction="hide">Back to chat</button>');
    function sizePanel() {
        if (compact.matches) panel.setAttribute("popover", "auto");
        else panel.removeAttribute("popover");
    }
    sizePanel();
    compact.addEventListener("change", sizePanel);
    panel.addEventListener("click", event => {
        if (compact.matches && event.target.closest("[data-conversation]")) panel.hidePopover();
    });
}

setupConversationPanel();

if (isProviderView) {
    document.body.classList.add("provider-chat-view");
    currentUserName = "Provider";
    document.querySelector(".conversation-list-heading h2").textContent = "Project Group";
    document.querySelector(".conversation-list-heading span").textContent = "1";
    document.getElementById("details-heading-title").textContent = "Project Group";
    document.getElementById("details-status-text").closest(".project-status").hidden = true;

    document.querySelector(".usage-container").hidden = true;
    document.getElementById("project-payment-button").hidden = true;
    unlockChatButton.hidden = true;
}

let activeConversationId = "team";

async function renderServerMessages(key, follow = true) {
    const dbId = serverConversations.get(key);
    if (!dbId) return;
    const [rows, access] = await Promise.all([
        window.TEAMLY.request(`/api/conversations/${dbId}/messages`),
        window.TEAMLY.request(`/api/conversations/${dbId}/access`)
    ]);
    if (activeConversationId !== key) return;
    conversations[key].project.chatAccess = access;
    updateUsage();
    const messages = rows.map(row => ({
        sender: row.sender, initials: row.sender?.charAt(0) || "?",
        role: row.senderUserId === currentUser?.id ? "sent" : "received",
        text: row.body, imageUrl: row.attachmentUrl, time: new Date(row.sentAt).toLocaleTimeString("en-US", { hour: "numeric", minute: "2-digit", hour12: true })
    }));
    if (!follow && JSON.stringify(messages) === JSON.stringify(conversations[key].messages)) return;
    const top = messagesArea.scrollTop;
    const atEnd = messagesArea.scrollHeight - messagesArea.clientHeight - top < 32;
    conversations[key].messages = messages;
    messagesArea.querySelectorAll(".message").forEach(node => node.remove());
    messages.forEach(entry => messagesArea.appendChild(renderConversationMessage(entry)));
    messagesArea.scrollTop = follow || atEnd ? messagesArea.scrollHeight : top;
}

function updateConversationDetails(id) {
    const conversation=conversations[id]; const project=conversation?.project||{};
    document.getElementById("project-details-card").hidden = false;
    document.getElementById("zoom-button").hidden = false;
    document.getElementById("details-heading-title").textContent=isProviderView?"Project Group":"Project Details";
    document.getElementById("details-status-text").textContent="Provider accepted";
    document.getElementById("details-project-icon").className="fa fa-users";
    document.getElementById("details-name").textContent=project.name||conversation?.title||"Project";
    document.getElementById("details-subtitle").textContent=`Project #${project.id||conversation?.projectId||""}`;
    document.getElementById("details-budget-label").textContent="Budget";
    document.getElementById("details-budget").textContent=`${Number(project.budget||0).toLocaleString()} JOD`;
    document.getElementById("details-location-label").textContent="Location";
    document.getElementById("details-location").textContent=project.location||"Not set";
    document.getElementById("details-date-label").textContent="Event Date";
    document.getElementById("details-event-date").textContent=project.eventDate?new Date(project.eventDate).toLocaleDateString("en-GB",{day:"numeric",month:"short",year:"numeric"}):"Not set";
    document.getElementById("details-members-title").textContent="Conversation Members";
    const teamList=document.getElementById("details-team-list");
    teamList.replaceChildren();
    (project.members||[]).forEach(name=>{
        const member=document.createElement("div"); member.className="team-member";
        const avatar=document.createElement("div"); avatar.className="member-avatar"; avatar.textContent=name?.trim()?.charAt(0)?.toUpperCase()||"?";
        const info=document.createElement("div"); info.className="member-info";
        const memberName=document.createElement("strong"); memberName.textContent=name;
        const role=document.createElement("span"); role.textContent="Project member";
        const status=document.createElement("span"); status.className="owner-status"; status.textContent="Member";
        info.append(memberName,role); member.append(avatar,info,status); teamList.appendChild(member);
    });
}
function renderConversationMessage(entry) {
    const message = document.createElement("div");
    message.className = `message ${entry.role}`;

    if (entry.role === "received") {
        const avatar = document.createElement("div");
        avatar.className = `message-avatar${entry.initials === "D" ? " decoration-avatar" : ""}`;
        avatar.textContent = entry.initials || entry.sender.charAt(0);
        message.appendChild(avatar);
    }

    const content = document.createElement("div");
    content.className = "message-content";
    const sender = document.createElement("span");
    sender.className = "sender-name";
    sender.textContent = entry.sender;
    const bubble = document.createElement("div");
    bubble.className = "message-bubble";
    bubble.textContent = entry.text;
    if (entry.imageUrl) {
        const image = document.createElement("img");
        image.className = "message-image";
        image.alt = "Attached image";
        image.src = entry.imageUrl;
        bubble.appendChild(image);
    }
    const time = document.createElement("span");
    time.className = "message-time";
    time.textContent = entry.time;
    content.append(sender, bubble, time);
    message.appendChild(content);
    return message;
}

function renderConversation(id, updateAddress = true) {
    const conversation = conversations[id];
    if (!conversation) return;

    activeConversationId = id;
    conversationTitle.textContent = conversation.title;
    conversationSubtitle.textContent = conversation.subtitle;
    updateConversationDetails(id);
    updateUsage();
    conversationButtons.forEach(button => {
        const selected = button.dataset.conversation === id;
        button.classList.toggle("active", selected);
        if (selected) button.setAttribute("aria-current", "true");
        else button.removeAttribute("aria-current");
    });

    messagesArea.replaceChildren();
    const date = document.createElement("div");
    date.className = "chat-date";
    const dateLabel = document.createElement("span");
    dateLabel.textContent = "Conversation history";
    date.appendChild(dateLabel);
    messagesArea.appendChild(date);

    const guide = document.createElement("aside");
    guide.className = "chat-guide-note";
    guide.setAttribute("aria-label", "What to discuss in this project chat");
    guide.innerHTML = `
        <div class="chat-guide-icon" aria-hidden="true"><i class="fa fa-comments-o"></i></div>
        <div class="chat-guide-copy">
            <h2>Make sure every project detail feels right</h2>
            <p>Use this chat to talk things through with your client and providers, and agree on:</p>
            <ul>
                <li>Design ideas, theme, colors, and references</li>
                <li>Event date, exact time, and schedule</li>
                <li>Services, deliverables, and any special requests</li>
                <li>Pricing, budget, and what is included</li>
                <li>Location, setup details, and the next steps</li>
            </ul>
            <p class="chat-guide-footnote">Share your ideas and confirm the details together so everyone is on the same page.</p>
        </div>`;
    messagesArea.appendChild(guide);

    if (conversation.system) {
        const system = document.createElement("div");
        system.className = "system-message";
        system.textContent = conversation.system;
        messagesArea.appendChild(system);
    }

    conversation.messages.forEach(entry => messagesArea.appendChild(renderConversationMessage(entry)));
    messagesArea.scrollTop = messagesArea.scrollHeight;
    renderServerMessages(id).catch(error => console.error("Could not load project messages:", error));

    if (updateAddress) {
        const url = new URL(window.location.href);
        url.searchParams.set("conversation", id);
        window.history.replaceState({}, "", url);
    }
}

document.querySelector(".conversation-list")?.addEventListener("click", event => {
    const button = event.target.closest("[data-conversation]");
    if (button) renderConversation(button.dataset.conversation);
});

const requestedConversation = new URLSearchParams(window.location.search).get("conversation");
messagesArea.replaceChildren();

async function loadPersistentConversations() {
    try {
        const [me, rows] = await Promise.all([window.TEAMLY.me(), window.TEAMLY.request("/api/conversations")]);
        currentUser = me;
        currentUserName = me.displayName || "You";
        const list = document.querySelector(".conversation-list");
        const template = list.querySelector("[data-conversation]");
        list.querySelectorAll("[data-conversation]").forEach(node => node.remove());
        serverConversations.clear();
        serverProjectIds.clear();
        rows.forEach(row => {
            const key = `db-${row.id}`;
            serverConversations.set(key, row.id);
            serverProjectIds.set(key, row.projectId);
            conversations[key] = { title: row.project, subtitle: "Project conversation", messages: [], project: {
                ...row, id:row.projectId, name:row.project,
                chatAccess: { isPaid: row.isPaid, clientMessageCount: row.clientMessageCount,
                    freeClientMessageLimit: row.freeClientMessageLimit, canSend: row.isPaid || row.clientMessageCount < row.freeClientMessageLimit }
            } };
            const button = template.cloneNode(true);
            button.hidden = false;
            button.dataset.conversation = key;
            button.querySelector("strong").textContent = row.project;
            button.querySelector("small").textContent = row.lastMessage || "No messages yet";
            list.appendChild(button);
        });
        list.querySelector(".conversation-list-heading span").textContent = String(rows.length);
        conversationButtons = [...list.querySelectorAll("[data-conversation]")];
        list.hidden = false;
        if (!rows.length) {
            document.getElementById("project-details-card").hidden = true;
            document.getElementById("zoom-button").hidden = true;
            messagesArea.replaceChildren();
            const empty = document.createElement("div"); empty.className = "chat-empty-state";
            empty.innerHTML = isProviderView
                ? '<i class="fa fa-comments-o" aria-hidden="true"></i><h2>No project conversations yet</h2><p>When you accept a client request, its conversation will appear here.</p>'
                : '<i class="fa fa-comments-o" aria-hidden="true"></i><h2>No project conversations yet</h2><p>After you send a provider request and it is accepted, the project chat will appear here.</p><a href="/Client/Marketplace/Index">Explore providers</a>';
            messagesArea.appendChild(empty);
            messageInput.disabled = true; sendButton.disabled = true; attachButton.disabled = true;
            return;
        }
        const requestedProjectId = new URLSearchParams(window.location.search).get("projectId");
        const selected = rows.find(row => String(row.id) === requestedConversation)
            || rows.find(row => String(row.projectId) === requestedProjectId) || rows[0];
        renderConversation(`db-${selected.id}`, false);
        if (new URLSearchParams(window.location.search).get("payment") === "success") {
            const notice = document.createElement("p");
            notice.className = "system-message";
            notice.textContent = "Demo payment saved. Project chat is now unlocked.";
            messagesArea.prepend(notice);
        }
    } catch (error) {
        document.getElementById("project-details-card").hidden = true;
        document.getElementById("zoom-button").hidden = true;
        messagesArea.replaceChildren();
        const notice = document.createElement("p"); notice.className = "system-message";
        notice.textContent = error.message || "Sign in to view project conversations.";
        messagesArea.appendChild(notice);
    }
}
loadPersistentConversations();
setInterval(() => { if (serverConversations.has(activeConversationId)) renderServerMessages(activeConversationId, false).catch(() => {}); }, 5000);

let selectedImage = null;


// ======================================
// Add a message to the chat
// ======================================

async function addMessage(text, imageFile = null) {
    const dbConversationId = serverConversations.get(activeConversationId);
    if (!dbConversationId) throw new Error("Choose one of your project conversations to send a message.");
    const result = imageFile
        ? await (() => { const data = new FormData(); data.append("body", text); data.append("file", imageFile); return window.TEAMLY.request(`/api/conversations/${dbConversationId}/messages/attachment`, { method: "POST", body: data }); })()
        : await window.TEAMLY.request(`/api/conversations/${dbConversationId}/messages`, { method: "POST", body: { body: text } });
    if (result.access) conversations[activeConversationId].project.chatAccess = result.access;
    await renderServerMessages(activeConversationId);
}


// ======================================
// Update the message quota
// ======================================

function updateUsage() {
    const conversation = conversations[activeConversationId];
    const access = conversation?.project?.chatAccess;
    const hasConversation = serverConversations.has(activeConversationId);
    const paid = Boolean(access?.isPaid);
    const messageCount = Number(access?.clientMessageCount) || 0;
    const limit = Number(access?.freeClientMessageLimit) || 4;
    const canSend = hasConversation && Boolean(access) && (paid || messageCount < limit);
    messageInput.disabled = !canSend;
    attachButton.disabled = !canSend;
    sendButton.disabled = !canSend;
    if (!isProviderView) {
        usageText.textContent = paid ? "Project chat unlocked" : (limit-messageCount > 0 ? (limit-messageCount)+" free messages left" : "Deposit required");
        usageCount.textContent = paid ? "Unlocked" : `${Math.min(messageCount, limit)} / ${limit}`;
        usageProgress.style.width = paid ? "100%" : `${Math.min(100, messageCount / limit * 100)}%`;
    }
    paymentPrompt.hidden = !hasConversation || paid || canSend;
    if (paymentPrompt.hidden) return;
    const title = paymentPrompt.querySelector(".payment-prompt-text strong");
    const description = paymentPrompt.querySelector(".payment-prompt-text p");
    if (isProviderView) {
        title.textContent = "Chat paused until payment";
        description.textContent = "The client has used the four free messages. They need to pay the required deposits to continue messaging.";
    } else {
        title.textContent = "You've used all four free messages";
        description.textContent = "Pay the required deposits to unlock project chat for you and your provider.";
    }
}

// ======================================
// Send message
// ======================================

messageForm.addEventListener("submit", async function (event) {
    event.preventDefault();


    const text = messageInput.value.trim();

    if (!text && !selectedImage) {
        messageInput.focus({preventScroll:true});
        return;
    }

    // Maximum two lines per message.
    const lineCount = text
        ? text.split(/\r\n|\r|\n/).length
        : 0;

    if (lineCount > 2) {
        window.TEAMLY.showNotice("Each message can contain a maximum of two lines.");
        return;
    }

    try { await addMessage(text, selectedImage); }
    catch (error) {
        await renderServerMessages(activeConversationId).catch(() => {});
        window.TEAMLY.showNotice(error.message);
        return;
    }


    messageInput.value = "";
    characterCount.textContent = "0 / 250";

    selectedImage = null;
    imageInput.value = "";
    messageInput.placeholder = "Write your message...";

    updateUsage();
});


// ======================================
// Message character counter
// ======================================

messageInput.addEventListener("input", function () {
    characterCount.textContent =
        `${messageInput.value.length} / ${MAX_MESSAGE_LENGTH}`;
});


// ======================================
// Attach image
// ======================================

attachButton.addEventListener("click", function () {


    imageInput.click();
});

imageInput.addEventListener("change", function () {
    const file = imageInput.files[0];

    if (!file) return;

    if (!["image/jpeg", "image/png", "image/webp", "image/gif"].includes(file.type)) {
        window.TEAMLY.showNotice("Choose a JPG, PNG, WebP, or GIF image.");
        imageInput.value = "";
        return;
    }

    if (file.size > 5 * 1024 * 1024) {
        window.TEAMLY.showNotice("Images must be 5 MB or smaller.");
        imageInput.value = "";
        return;
    }

    selectedImage = file;

    messageInput.placeholder =
        `Image selected: ${file.name}. Add a message or press Send.`;
});


// ======================================
// Payment page navigation
// ======================================

function goToPayment() {
    const projectId=serverProjectIds.get(activeConversationId);
    window.location.href = `/Client/Payment/Index${projectId ? `?projectId=${projectId}` : ""}`;
}

document.getElementById("project-payment-button")
    .addEventListener("click", goToPayment);

unlockChatButton.addEventListener("click", goToPayment);


// ======================================
// Zoom page navigation
// ======================================

document.getElementById("zoom-button").addEventListener("click", async function () {
        try {
            const projectId=serverProjectIds.get(activeConversationId);
            if(!projectId) throw new Error("Open an accepted project conversation before joining the meeting.");
            const meeting=await window.TEAMLY.request(`/api/projects/${projectId}/meeting`);
            const url=new URL("/Client/Meeting/Index",window.location.origin); url.searchParams.set("room",meeting.roomName); url.searchParams.set("projectId",projectId);
            if(isProviderView) url.searchParams.set("role","provider"); window.location.href=url.href;
        }catch(error){window.TEAMLY.showNotice(error.message);}
    });



// ======================================
// Sidebar loader
// ======================================

async function loadSidebar() {
    const container = document.getElementById("sidebar-container");

    try {
        if (isProviderView) {
            container.id = "provider-sidebar-container";
            container.classList.add("provider-sidebar-container");
            const sidebarCss = document.createElement("link");
            sidebarCss.rel = "stylesheet";
            sidebarCss.href = "../Provider/provider_sidebar.css";
            document.head.appendChild(sidebarCss);
            const providerSidebarScript = document.createElement("script");
            providerSidebarScript.src = "../Provider/provider_sidebar.js";
            document.body.appendChild(providerSidebarScript);
            return;
        }

        const response = await fetch("../sidebar_client/sidbar.html");

        if (!response.ok) {
            throw new Error("Sidebar HTML could not be loaded.");
        }

        container.innerHTML = await response.text();

        const css = document.createElement("link");
        css.rel = "stylesheet";
        css.href = "../sidebar_client/sidbar.css";

        document.head.appendChild(css);

        const script = document.createElement("script");
        script.src = "../sidebar_client/sidbar.js";

        script.onerror = function () {
            console.error("Sidebar JavaScript failed to load.");
        };

        document.body.appendChild(script);

    } catch (error) {
        console.error("Sidebar error:", error);

        container.innerHTML = `
            <p style="padding: 16px;">
                
            </p>
        `;
    }
}


// ======================================
// Initialize
// ======================================

updateUsage();
loadSidebar();
