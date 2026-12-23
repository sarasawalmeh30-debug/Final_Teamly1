(() => {
    "use strict";
    const employeesNode = document.getElementById("employee-list");
    const requestsNode = document.getElementById("company-request-list");
    const feedback = document.getElementById("team-feedback");
    const employeeForm = document.getElementById("employee-form");
    const queryRequestId = new URLSearchParams(location.search).get("requestId");
    let employees = [];
    let requests = [];
    const esc = value => String(value ?? "").replace(/[&<>"']/g, ch => ({ "&":"&amp;", "<":"&lt;", ">":"&gt;", '"':"&quot;", "'":"&#39;" })[ch]);
    const fmtDate = value => value ? new Date(value).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true }) : "Not provided";
    function show(message, error = false) { feedback.textContent = message; feedback.hidden = false; feedback.classList.toggle("is-error", error); }
    function renderEmployees() {
        const active = employees.filter(row => row.isActive);
        employeesNode.innerHTML = active.length ? active.map(row => `<article class="employee-card"><span class="employee-avatar">${esc(row.name.trim().charAt(0).toUpperCase())}</span><span class="employee-info"><strong>${esc(row.name)}</strong><span>${esc(row.position)} · ${esc(row.email)}</span></span><button class="assign-button" type="button" data-task-email="${row.id}">Send task email</button><button class="remove-employee" data-remove="${row.id}" type="button" aria-label="Remove ${esc(row.name)}">Remove</button></article>`).join("") : `<p class="company-only-note">Add your first employee to assign them to requests.</p>`;
    }
    const taskDialog = document.getElementById("direct-task");
    const taskForm = taskDialog.querySelector("form");
    const taskStatus = taskForm.querySelector("[role=status]");
    employeesNode.addEventListener("click", event => {
        const button = event.target.closest("[data-task-email]");
        if (!button) return;
        const employee = employees.find(row => row.id === Number(button.dataset.taskEmail));
        if (!employee) return;
        taskForm.reset();
        taskForm.dataset.employee = employee.id;
        taskForm.elements.role.value = employee.position;
        taskForm.querySelector("[data-recipient]").textContent = employee.name + " · " + employee.email;
        taskStatus.textContent = "";
        taskDialog.showModal();
    });
    taskForm.querySelector("[data-close]").onclick = () => taskDialog.close();
    taskDialog.onclose = () => taskForm.reset();
    taskForm.addEventListener("submit", async event => {
        event.preventDefault();
        const submit = taskForm.querySelector("[type=submit]");
        submit.disabled = true;
        taskForm.querySelector("[data-close]").disabled = true;
        taskDialog.oncancel = event => event.preventDefault();
        taskStatus.textContent = "Sending…";
        try {
            await window.TEAMLY.request("/api/company/me/employees/" + taskForm.dataset.employee + "/task-email", {
                method: "POST", body: Object.fromEntries(new FormData(taskForm))
            });
            show("Task email sent to " + taskForm.querySelector("[data-recipient]").textContent + ".");
            taskDialog.close();
            void loadReplies();
        } catch (error) {
            taskStatus.textContent = error.message;
        } finally {
            submit.disabled = false;
            taskForm.querySelector("[data-close]").disabled = false;
            taskDialog.oncancel = null;
        }
    });
    function renderRequests() {
        const pending = requests.filter(row => row.status === "Pending" && new Date(row.responseDueAt || 0) > new Date());
        document.getElementById("requests-empty").hidden = pending.length > 0;
        requestsNode.innerHTML = pending.map(row => {
            const assigned = row.assignments || [];
            const allApproved = assigned.length > 0 && assigned.every(item => item.status === "Approved");
            const selected = new Set(assigned.map(item => Number(item.companyEmployeeId)));
            const selectedTeam = employees.filter(employee => selected.has(Number(employee.id)));
            const queryFocus = queryRequestId && String(row.id) === String(queryRequestId) ? "id=\"focus-request\"" : "";
            return `<article class="company-request-card" data-request="${row.id}" ${queryFocus}>
                <header class="request-top"><div><h3>${esc(row.project)}</h3><p>${esc(row.client)} · ${esc(row.service)}</p></div><span class="request-deadline">Respond by ${esc(fmtDate(row.responseDueAt))}</span></header>
                <div class="request-detail-grid">
                    <div class="request-detail"><small>Location</small><strong>${esc(row.location || "Not provided")}</strong></div>
                    <div class="request-detail"><small>Event date</small><strong>${esc(fmtDate(row.eventDate))}</strong></div>
                    <div class="request-detail"><small>Requested time</small><strong>${esc(fmtDate(row.scheduledFor))}</strong></div>
                    <div class="request-detail"><small>Duration</small><strong>${esc(row.scheduledDurationHours)} hours</strong></div>
                    <div class="request-detail"><small>Budget</small><strong>${row.budget == null ? "Not specified" : `${esc(row.budget)} JOD`}</strong></div>
                    <div class="request-detail"><small>Service</small><strong>${esc(row.service)}</strong></div>
                </div>
                <p class="client-message"><b>Client's request:</b> ${esc(row.message || row.description || "No message supplied.")}</p>
                <div class="team-assignment"><h4>Choose employees for this project</h4>
                    <div class="employee-checks">${employees.filter(employee => employee.isActive).map(employee => `<div class="employee-assignment"><label class="employee-check"><input type="checkbox" name="team-${row.id}" value="${employee.id}" ${selected.has(Number(employee.id)) ? "checked" : ""}> ${esc(employee.name)} · ${esc(employee.position)}</label><label class="employee-task">Instructions for ${esc(employee.name)}<textarea class="company-note" maxlength="1000" data-task="${employee.id}" placeholder="Optional details for this employee">${esc(assigned.find(item => Number(item.companyEmployeeId) === Number(employee.id))?.companyNote || "")}</textarea></label></div>`).join("") || "<span class=\"company-only-note\">Add employees above before assigning this request.</span>"}</div>
                    <div class="assignment-actions"><button class="assign-button" type="button" data-assign="${row.id}" ${employees.filter(e => e.isActive).length ? "" : "disabled"}><i class="fa fa-send" aria-hidden="true"></i> Send individual invitations</button><span class="assignment-hint">Selecting a new team replaces previous pending approvals.</span></div>
                    ${assigned.length ? `<div class="assignment-statuses">${assigned.map(item => `<span class="assignment-status ${item.status === "Approved" ? "approved" : item.status === "Declined" ? "declined" : ""}">${esc(item.employee)}: ${esc(item.status)}${item.invitationEmailSent ? " · emailed" : " · email not sent"} ${!item.invitationEmailSent && item.status === "Pending" ? `<button class="resend-button" type="button" data-resend="${item.id}">Resend email</button>` : ""}</span>`).join("")}</div>${assigned.some(item => !item.invitationEmailSent) ? `<span class="email-state">Use Resend email to retry delivery.</span>` : ""}` : ""}
                    ${allApproved ? `<p class="ready-copy"><i class="fa fa-check-circle" aria-hidden="true"></i> Every selected employee approved. You can now confirm the request with the client.</p><button class="accept-company-button" type="button" data-company-accept="${row.id}"><i class="fa fa-check" aria-hidden="true"></i> Accept for client and open chat</button>` : ""}
                </div></article>`;
        }).join("");
        if (queryRequestId) document.getElementById("focus-request")?.scrollIntoView({ behavior: "smooth", block: "center" });
    }
    const repliesNode = document.getElementById("task-replies");
    let fetchingReplies = false;
    async function loadReplies() {
        if (fetchingReplies || document.hidden) return;
        fetchingReplies = true;
        try {
            const rows = await window.TEAMLY.request("/api/company/me/task-replies");
            repliesNode.innerHTML = rows.length ? rows.map(row => {
                const status = row.available === true ? "Available" : row.available === false ? "Unavailable"
                    : !row.emailSent ? "Email not sent" : new Date(row.expiresAt) <= new Date() ? "Expired" : "Awaiting reply";
                const tone = {"Available":"yes","Unavailable":"no","Email not sent":"no","Expired":"closed","Awaiting reply":"waiting"}[status];
                return `<article class="task-response">
                    <header class="response-head">
                        <span class="response-avatar" aria-hidden="true">${esc(Array.from((row.employee || "").trim())[0])}</span>
                        <div class="response-person"><h4 dir="auto">${esc(row.employee)}</h4><small dir="auto">${esc(row.role)}</small></div>
                        <span class="response-status ${tone}">${status}</span>
                    </header>
                    <div class="response-project"><i class="fa fa-folder-open-o" aria-hidden="true"></i> <bdi>${esc(row.project)}</bdi></div>
                    ${row.responseNote ? '<blockquote dir="auto">' + esc(row.responseNote) + '</blockquote>' : ''}
                    ${row.respondedAt ? '<footer><i class="fa fa-clock-o" aria-hidden="true"></i> ' + esc(new Date(row.respondedAt).toLocaleString("en-US", { dateStyle: "medium", timeStyle: "short", hour12: true })) + '</footer>' : ''}
                </article>`;
            }).join("") : '<p class="response-empty">No direct tasks sent yet.</p>';
        } catch { if (!repliesNode.childElementCount) repliesNode.textContent = "Could not load employee replies."; }
        finally { fetchingReplies = false; }
    }
    void loadReplies();
    window.setInterval(loadReplies, 30000);
    document.addEventListener("visibilitychange", loadReplies);

    async function load() {
        try {
            const provider = await window.TEAMLY.request("/api/providers/me");
            if (provider.providerType !== "Company") { location.replace("/Provider/Dashboard/Index"); return; }
            const [memberRows, requestRows] = await Promise.all([
                window.TEAMLY.request("/api/company/me/employees"),
                window.TEAMLY.request("/api/company/me/requests")
            ]);

            employees = memberRows;
            requests = requestRows;
            renderEmployees(); renderRequests();
        } catch (error) { show(error.message || "Could not load company information.", true); }
    }
    employeeForm.addEventListener("submit", async event => {
        event.preventDefault();
        const button = employeeForm.querySelector("button[type=submit]"); button.disabled = true;
        const values = new FormData(employeeForm);
        try {
            await window.TEAMLY.request("/api/company/me/employees", { method: "POST", body: { name: values.get("name"), email: values.get("email"), position: values.get("position") } });
            employeeForm.reset(); show("Employee added to your company team."); await load();
        } catch (error) { show(error.message || "Could not add employee.", true); }
        finally { button.disabled = false; }
    });
    employeesNode.addEventListener("click", async event => {
        const button = event.target.closest("[data-remove]"); if (!button) return;
        button.disabled = true;
        try { await window.TEAMLY.request(`/api/company/me/employees/${button.dataset.remove}`, { method: "DELETE" }); show("Employee removed from active assignments."); await load(); }
        catch (error) { show(error.message || "Could not remove employee.", true); button.disabled = false; }
    });
    requestsNode.addEventListener("click", async event => {
        const resendButton = event.target.closest("[data-resend]");
        if (resendButton) {
            resendButton.disabled = true;
            try { const result = await window.TEAMLY.request(`/api/company/me/assignments/${resendButton.dataset.resend}/resend`, { method: "POST", body: {} }); show(result.message); await load(); }
            catch (error) { show(error.message || "Could not resend the invitation email.", true); resendButton.disabled = false; }
            return;
        }
        const assignButton = event.target.closest("[data-assign]");
        if (assignButton) {
            const id = assignButton.dataset.assign;
            const selected = [...requestsNode.querySelectorAll(`input[name="team-${CSS.escape(id)}"]:checked`)].map(input => Number(input.value));
            if (!selected.length) { show("Select at least one employee for this request.", true); return; }
            assignButton.disabled = true;
            const card = assignButton.closest("[data-request]");
            const employeeNotes = Object.fromEntries(selected.map(employeeId => [employeeId, card.querySelector(`[data-task="${employeeId}"]`).value.trim()]));
            try {
                const result = await window.TEAMLY.request(`/api/company/me/requests/${id}/assignments`, { method: "POST", body: { employeeIds: selected, employeeNotes } });
                show(result.message, !result.emailConfigured); await load();
            } catch (error) { show(error.message || "Could not assign employees.", true); assignButton.disabled = false; }
            return;
        }
        const acceptButton = event.target.closest("[data-company-accept]"); if (!acceptButton) return;
        const id = acceptButton.dataset.companyAccept; acceptButton.disabled = true;
        try {
            await window.TEAMLY.request(`/api/requests/${id}/decision`, { method: "POST", body: { accept: true } });
            show("All employees approved. The client request is accepted and the project chat is ready.");
            const inbox = await window.TEAMLY.request("/api/requests/inbox");
            const item = inbox.find(row => Number(row.id) === Number(id));
            if (item?.conversationId) {
                const chat = new URL("/Client/Conversation/Index", window.location.origin);
                chat.searchParams.set("role", "provider");
                chat.searchParams.set("conversation", item.conversationId);
                if (item.projectId) chat.searchParams.set("projectId", item.projectId);
                location.assign(chat.href);
            }
            else await load();
        } catch (error) { show(error.message || "Could not accept the client request.", true); acceptButton.disabled = false; }
    });
    load();
})();
