// OWNER: P1 / P5 - Admin Dashboard Analytics, Contact Messages Inbox & Staff/Doctors Account Management

document.addEventListener('DOMContentLoaded', async () => {
    const tableBody = document.getElementById('staff-table-body');
    const isStaffManagementPage = Boolean(tableBody);

    if (isStaffManagementPage) {
        await initStaffManagementPage(tableBody);
    } else {
        await initAdminDashboardPage();
    }
});

// =========================================================================
// Staff & Doctors Management Page (staff.html — Phase 1 preserved intact)
// =========================================================================
async function initStaffManagementPage(tableBody) {
    const statusEl = document.getElementById('staff-status');
    const emptyEl = document.getElementById('staff-empty');
    const searchInput = document.getElementById('staff-search');

    const modal = document.getElementById('staff-modal');
    const modalTitle = document.getElementById('staff-modal-title');
    const form = document.getElementById('staff-form');
    const formMsg = document.getElementById('staff-form-message');
    const saveBtn = document.getElementById('save-staff-btn');
    const passwordWrap = document.getElementById('staff-password-wrap');
    const passwordInput = document.getElementById('staff-password');

    const viewModal = document.getElementById('staff-view-modal');

    let allStaff = [];
    let editingUserId = null;

    try {
        await window.requireRole(['Admin']);
        await loadStaff();
    } catch (error) {
        if (statusEl) {
            statusEl.textContent = error.message || 'Unable to load staff accounts.';
            statusEl.classList.add('status-message--error');
        }
    }

    document.getElementById('open-create-staff').addEventListener('click', openCreateModal);
    document.getElementById('close-staff-modal').addEventListener('click', () => modal.close());
    document.getElementById('cancel-staff-modal').addEventListener('click', () => modal.close());
    document.getElementById('close-view-modal').addEventListener('click', () => viewModal.close());
    searchInput.addEventListener('input', () => renderTable());

    form.addEventListener('submit', async event => {
        event.preventDefault();
        clearFormErrors();

        const payload = {
            fullName: document.getElementById('staff-fullname').value.trim(),
            email: document.getElementById('staff-email').value.trim(),
            phone: document.getElementById('staff-phone').value.trim() || null,
            address: document.getElementById('staff-address').value.trim() || null,
            role: document.getElementById('staff-role').value
        };

        if (!editingUserId) {
            payload.password = passwordInput.value;
        }

        const errors = validatePayload(payload, !editingUserId);
        if (Object.keys(errors).length > 0) {
            displayFormErrors(errors);
            return;
        }

        saveBtn.disabled = true;
        saveBtn.textContent = editingUserId ? 'Saving changes...' : 'Creating account...';

        try {
            if (editingUserId) {
                await window.apiFetch(`/api/users/${editingUserId}`, {
                    method: 'PUT',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(payload)
                });
                window.showToast('Account updated successfully.');
            } else {
                await window.apiFetch('/api/users', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(payload)
                });
                window.showToast('Staff account created successfully.');
            }

            modal.close();
            await loadStaff();
        } catch (error) {
            if (error.data?.errors) {
                displayFormErrors(error.data.errors);
            }
            showFormMessage(error.message || 'Unable to save account.');
        } finally {
            saveBtn.disabled = false;
            saveBtn.textContent = editingUserId ? 'Save Changes' : 'Create Account';
        }
    });

    async function loadStaff() {
        if (statusEl) {
            statusEl.textContent = 'Loading staff and doctor accounts...';
            statusEl.classList.remove('status-message--error');
        }
        if (emptyEl) {
            emptyEl.hidden = true;
        }

        try {
            allStaff = await window.apiFetch('/api/users');
            renderTable();
            statusEl.textContent = allStaff.length === 1
                ? '1 staff/doctor account'
                : `${allStaff.length} staff/doctor accounts`;
        } catch (error) {
            if (statusEl) {
                statusEl.textContent = error.message || 'Unable to load accounts.';
                statusEl.classList.add('status-message--error');
            }
            tableBody.replaceChildren();
        }
    }

    function renderTable() {
        const term = searchInput.value.trim().toLowerCase();
        const filtered = term
            ? allStaff.filter(u =>
                u.fullName.toLowerCase().includes(term) ||
                u.email.toLowerCase().includes(term) ||
                u.role.toLowerCase().includes(term))
            : allStaff;

        tableBody.replaceChildren();
        emptyEl.hidden = filtered.length > 0;

        for (const user of filtered) {
            const row = document.createElement('tr');
            addTextCell(row, String(user.userId), 'patient-id');
            addTextCell(row, user.fullName, 'patient-name');
            addTextCell(row, user.email, 'patient-contact');
            addTextCell(row, user.phone || '—');

            const roleCell = document.createElement('td');
            const roleBadge = document.createElement('span');
            roleBadge.className = 'badge badge--role';
            roleBadge.textContent = user.role;
            roleCell.append(roleBadge);
            row.append(roleCell);

            const statusCell = document.createElement('td');
            const statusBadge = document.createElement('span');
            statusBadge.className = `badge ${user.isActive ? 'badge--active' : 'badge--inactive'}`;
            statusBadge.textContent = user.isActive ? 'Active' : 'Inactive';
            statusCell.append(statusBadge);
            row.append(statusCell);

            const actions = document.createElement('td');
            actions.className = 'row-actions';

            const viewBtn = createActionBtn('View', 'button--secondary', () => openViewModal(user.userId));
            const editBtn = createActionBtn('Edit', 'button--secondary', () => openEditModal(user.userId));
            const toggleBtn = createActionBtn(
                user.isActive ? 'Deactivate' : 'Activate',
                user.isActive ? 'button--danger' : 'button--primary',
                () => toggleStatus(user)
            );

            actions.append(viewBtn, editBtn, toggleBtn);
            row.append(actions);
            tableBody.append(row);
        }
    }

    function openCreateModal() {
        editingUserId = null;
        form.reset();
        clearFormErrors();
        modalTitle.textContent = 'Add Staff / Doctor';
        saveBtn.textContent = 'Create Account';
        passwordWrap.hidden = false;
        passwordInput.required = true;
        modal.showModal();
    }

    async function openEditModal(userId) {
        clearFormErrors();
        try {
            const user = await window.apiFetch(`/api/users/${userId}`);
            editingUserId = user.userId;
            modalTitle.textContent = `Edit ${user.fullName}`;
            saveBtn.textContent = 'Save Changes';
            passwordWrap.hidden = true;
            passwordInput.required = false;
            passwordInput.value = '';

            document.getElementById('staff-fullname').value = user.fullName || '';
            document.getElementById('staff-email').value = user.email || '';
            document.getElementById('staff-phone').value = user.phone || '';
            document.getElementById('staff-role').value = user.role || '';
            document.getElementById('staff-address').value = user.address || '';

            modal.showModal();
        } catch (error) {
            window.showToast(error.message || 'Unable to load account details.', 'error');
        }
    }

    async function openViewModal(userId) {
        try {
            const user = await window.apiFetch(`/api/users/${userId}`);
            document.getElementById('view-fullname').textContent = user.fullName || '—';
            document.getElementById('view-email').textContent = user.email || '—';
            document.getElementById('view-phone').textContent = user.phone || 'Not provided';
            document.getElementById('view-role').textContent = user.role || '—';
            document.getElementById('view-status').textContent = user.isActive ? 'Active' : 'Inactive';
            document.getElementById('view-address').textContent = user.address || 'Not provided';
            document.getElementById('view-created').textContent = formatDate(user.createdAt);
            viewModal.showModal();
        } catch (error) {
            window.showToast(error.message || 'Unable to load account details.', 'error');
        }
    }

    async function toggleStatus(user) {
        const nextActive = !user.isActive;
        const actionWord = nextActive ? 'Activate' : 'Deactivate';
        const confirmed = await window.confirmDialog(
            `${actionWord} ${user.fullName}'s (${user.role}) account?`,
            actionWord,
            nextActive ? 'primary' : 'danger'
        );
        if (!confirmed) {
            return;
        }

        try {
            await window.apiFetch(`/api/users/${user.userId}/status`, {
                method: 'PATCH',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ isActive: nextActive })
            });
            window.showToast(`Account ${nextActive ? 'activated' : 'deactivated'}.`);
            await loadStaff();
        } catch (error) {
            window.showToast(error.message || 'Unable to update account status.', 'error');
        }
    }

    function validatePayload(payload, requirePassword) {
        const errors = {};
        if (!payload.fullName || payload.fullName.length > 100) {
            errors.FullName = 'Full name is required (max 100 characters).';
        }
        if (!payload.email || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(payload.email)) {
            errors.Email = 'Enter a valid email address.';
        }
        if (payload.phone && !window.isValidEgyptianPhone(payload.phone)) {
            errors.Phone = window.EGYPTIAN_PHONE_ERROR;
        }
        if (payload.role !== 'Doctor' && payload.role !== 'Staff') {
            errors.Role = 'Role must be Doctor or Staff.';
        }
        if (requirePassword && (!payload.password || payload.password.length < 8)) {
            errors.Password = 'Password must be at least 8 characters.';
        }
        return errors;
    }

    function displayFormErrors(errors) {
        for (const [key, value] of Object.entries(errors)) {
            const text = Array.isArray(value) ? value.join(' ') : String(value);
            const target = document.querySelector(`[data-staff-error="${CSS.escape(key)}"]`)
                || document.querySelector(`[data-staff-error="${CSS.escape(capitalize(key))}"]`);
            if (target) {
                target.textContent = text;
            } else {
                showFormMessage(text);
            }
        }
    }

    function clearFormErrors() {
        document.querySelectorAll('[data-staff-error]').forEach(el => {
            el.textContent = '';
        });
        formMsg.hidden = true;
        formMsg.textContent = '';
    }

    function showFormMessage(msg) {
        formMsg.textContent = msg;
        formMsg.hidden = false;
    }
}

// =========================================================================
// Admin Dashboard Page (admin.html — Phase 2 Analytics & Contact Inbox)
// =========================================================================
async function initAdminDashboardPage() {
    const overviewStatusEl = document.getElementById('overview-status');
    const monthsSelect = document.getElementById('months-range');
    const workloadBody = document.getElementById('workload-table-body');
    const workloadEmpty = document.getElementById('workload-empty');

    const messagesFilter = document.getElementById('messages-filter');
    const messagesSearch = document.getElementById('messages-search');
    const refreshMessagesBtn = document.getElementById('refresh-messages-btn');
    const messagesStatusEl = document.getElementById('messages-status');
    const messagesBody = document.getElementById('messages-table-body');
    const messagesEmpty = document.getElementById('messages-empty');
    const messagesPagination = document.getElementById('messages-pagination');
    const prevBtn = document.getElementById('messages-prev-btn');
    const nextBtn = document.getElementById('messages-next-btn');
    const pageInfo = document.getElementById('messages-page-info');

    const msgModal = document.getElementById('message-view-modal');
    const closeMsgModalBtn = document.getElementById('close-message-modal');
    const toggleReadModalBtn = document.getElementById('msg-view-toggle-read');
    const deleteModalBtn = document.getElementById('msg-view-delete');

    let appointmentsChart = null;
    let monthlyVisitsChart = null;

    let currentPage = 1;
    const pageSize = 10;
    let totalPages = 0;
    let currentModalMessage = null;
    let searchTimer = null;

    try {
        await window.requireRole(['Admin']);
    } catch (error) {
        setStatus(overviewStatusEl, error.message || 'Unable to verify admin access.', true);
        return;
    }

    if (monthsSelect) {
        monthsSelect.addEventListener('change', () => loadMonthlyVisits(Number(monthsSelect.value) || 12));
    }

    if (messagesFilter) {
        messagesFilter.addEventListener('change', () => {
            currentPage = 1;
            loadMessages();
        });
    }

    if (messagesSearch) {
        messagesSearch.addEventListener('input', () => {
            window.clearTimeout(searchTimer);
            searchTimer = window.setTimeout(() => {
                currentPage = 1;
                loadMessages();
            }, 250);
        });
    }

    if (refreshMessagesBtn) {
        refreshMessagesBtn.addEventListener('click', () => {
            loadStats();
            loadMessages();
        });
    }

    if (prevBtn) {
        prevBtn.addEventListener('click', () => {
            if (currentPage > 1) {
                currentPage -= 1;
                loadMessages();
            }
        });
    }

    if (nextBtn) {
        nextBtn.addEventListener('click', () => {
            if (currentPage < totalPages) {
                currentPage += 1;
                loadMessages();
            }
        });
    }

    if (closeMsgModalBtn && msgModal) {
        closeMsgModalBtn.addEventListener('click', () => msgModal.close());
    }

    if (toggleReadModalBtn) {
        toggleReadModalBtn.addEventListener('click', async () => {
            if (!currentModalMessage) {
                return;
            }
            const nextRead = !currentModalMessage.isRead;
            await updateMessageReadStatus(currentModalMessage.contactMessageId, nextRead, true);
        });
    }

    if (deleteModalBtn) {
        deleteModalBtn.addEventListener('click', async () => {
            if (!currentModalMessage) {
                return;
            }
            const deleted = await deleteMessage(currentModalMessage);
            if (deleted && msgModal) {
                msgModal.close();
                currentModalMessage = null;
            }
        });
    }

    await Promise.all([loadStats(), loadMessages()]);

    async function loadStats() {
        const months = monthsSelect ? Number(monthsSelect.value) || 12 : 12;
        setStatus(overviewStatusEl, 'Loading clinic analytics...', false);

        try {
            const stats = await window.apiFetch(`/api/admin/stats?months=${encodeURIComponent(months)}`);
            setStat('stat-patients', stats.totalPatients);
            setStat('stat-doctors', stats.totalDoctors);
            setStat('stat-completed-visits', stats.totalCompletedVisits);
            setStat('stat-unread-messages', stats.unreadContactMessages);
            setStat('stat-appointments', stats.totalAppointments);
            setStat('stat-upcoming', stats.upcomingAppointments);
            setStat('stat-cancelled', stats.cancelledAppointments);
            setStat('stat-staff', stats.totalStaff);

            const doctorsSubEl = document.getElementById('stat-doctors-sub');
            if (doctorsSubEl) {
                doctorsSubEl.textContent = `Total Doctors (${stats.activeDoctors} active)`;
            }

            renderAppointmentsChart(stats.appointmentsByStatus || []);
            renderMonthlyVisitsChart(stats.completedVisitsPerMonth || []);
            renderDoctorWorkload(stats.doctorWorkload || []);
            setStatus(overviewStatusEl, '', false);
        } catch (error) {
            setStatus(overviewStatusEl, error.message || 'Unable to load dashboard analytics.', true);
        }
    }

    async function loadMonthlyVisits(months) {
        try {
            const data = await window.apiFetch(`/api/admin/stats/visits/monthly?months=${encodeURIComponent(months)}`);
            renderMonthlyVisitsChart(data || []);
        } catch (error) {
            window.showToast(error.message || 'Unable to refresh monthly visits chart.', 'error');
        }
    }

    function renderAppointmentsChart(items) {
        const canvas = document.getElementById('chart-appointments');
        const fallback = document.getElementById('chart-appointments-fallback');
        const pillsEl = document.getElementById('appointments-status-pills');

        if (pillsEl) {
            pillsEl.replaceChildren();
            for (const item of items) {
                const pill = document.createElement('span');
                pill.className = 'status-pill';
                pill.textContent = `${item.status}: ${item.count}`;
                pillsEl.append(pill);
            }
        }

        if (!canvas || !fallback) {
            return;
        }

        const total = items.reduce((sum, item) => sum + item.count, 0);
        if (typeof window.Chart === 'undefined') {
            canvas.hidden = true;
            fallback.hidden = false;
            fallback.replaceChildren();
            for (const item of items) {
                const line = document.createElement('div');
                line.textContent = `${item.status}: ${item.count}`;
                fallback.append(line);
            }
            return;
        }

        if (total === 0) {
            if (appointmentsChart) {
                appointmentsChart.destroy();
                appointmentsChart = null;
            }
            canvas.hidden = true;
            fallback.hidden = false;
            fallback.textContent = 'No appointments recorded yet.';
            return;
        }

        canvas.hidden = false;
        fallback.hidden = true;

        if (appointmentsChart) {
            appointmentsChart.destroy();
        }

        appointmentsChart = new window.Chart(canvas, {
            type: 'doughnut',
            data: {
                labels: items.map(i => i.status),
                datasets: [{
                    data: items.map(i => i.count),
                    backgroundColor: ['#087bc1', '#10b981', '#ef4444', '#f97316'],
                    borderWidth: 2,
                    borderColor: '#ffffff'
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: {
                        position: 'bottom'
                    }
                }
            }
        });
    }

    function renderMonthlyVisitsChart(items) {
        const canvas = document.getElementById('chart-monthly-visits');
        const fallback = document.getElementById('chart-visits-fallback');

        if (!canvas || !fallback) {
            return;
        }

        if (typeof window.Chart === 'undefined') {
            canvas.hidden = true;
            fallback.hidden = false;
            fallback.replaceChildren();
            for (const item of items) {
                const line = document.createElement('div');
                line.textContent = `${item.label}: ${item.count}`;
                fallback.append(line);
            }
            return;
        }

        canvas.hidden = false;
        fallback.hidden = true;

        if (monthlyVisitsChart) {
            monthlyVisitsChart.destroy();
        }

        monthlyVisitsChart = new window.Chart(canvas, {
            type: 'bar',
            data: {
                labels: items.map(i => i.label),
                datasets: [{
                    label: 'Completed Visits',
                    data: items.map(i => i.count),
                    backgroundColor: '#0ea5e9',
                    borderRadius: 6,
                    maxBarThickness: 36
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                scales: {
                    y: {
                        beginAtZero: true,
                        ticks: {
                            precision: 0
                        }
                    }
                },
                plugins: {
                    legend: {
                        display: false
                    }
                }
            }
        });
    }

    function renderDoctorWorkload(doctors) {
        if (!workloadBody || !workloadEmpty) {
            return;
        }

        workloadBody.replaceChildren();
        workloadEmpty.hidden = doctors.length > 0;

        for (const doctor of doctors) {
            const row = document.createElement('tr');
            addTextCell(row, doctor.doctorName || '—', 'patient-name');
            addTextCell(row, doctor.specialty || 'General Dentistry');

            const statusCell = document.createElement('td');
            const badge = document.createElement('span');
            badge.className = `badge ${doctor.isActive ? 'badge--active' : 'badge--inactive'}`;
            badge.textContent = doctor.isActive ? 'Active' : 'Inactive';
            statusCell.append(badge);
            row.append(statusCell);

            addTextCell(row, String(doctor.totalAppointments));
            addTextCell(row, String(doctor.upcomingAppointments));
            addTextCell(row, String(doctor.inProgressVisits));
            addTextCell(row, String(doctor.completedVisits));
            workloadBody.append(row);
        }
    }

    async function loadMessages() {
        if (!messagesBody) {
            return;
        }

        const params = new URLSearchParams({
            page: String(currentPage),
            pageSize: String(pageSize)
        });

        const filterVal = messagesFilter ? messagesFilter.value : 'all';
        if (filterVal === 'unread') {
            params.set('isRead', 'false');
        } else if (filterVal === 'read') {
            params.set('isRead', 'true');
        }

        const term = messagesSearch ? messagesSearch.value.trim() : '';
        if (term) {
            params.set('search', term);
        }

        setStatus(messagesStatusEl, 'Loading contact messages...', false);

        try {
            const result = await window.apiFetch(`/api/admin/messages?${params.toString()}`);
            const items = result.items || [];
            totalPages = result.totalPages || 0;

            if (items.length === 0 && currentPage > 1 && totalPages > 0) {
                currentPage = totalPages;
                await loadMessages();
                return;
            }

            renderMessagesTable(items);
            setStatus(
                messagesStatusEl,
                result.totalCount === 1
                    ? '1 message'
                    : `${result.totalCount} messages`,
                false
            );

            if (messagesPagination && prevBtn && nextBtn && pageInfo) {
                messagesPagination.hidden = totalPages <= 1;
                prevBtn.disabled = currentPage <= 1;
                nextBtn.disabled = currentPage >= totalPages;
                pageInfo.textContent = `Page ${currentPage} of ${Math.max(totalPages, 1)}`;
            }
        } catch (error) {
            setStatus(messagesStatusEl, error.message || 'Unable to load contact messages.', true);
            messagesBody.replaceChildren();
            if (messagesPagination) {
                messagesPagination.hidden = true;
            }
        }
    }

    function renderMessagesTable(messages) {
        messagesBody.replaceChildren();
        if (messagesEmpty) {
            messagesEmpty.hidden = messages.length > 0;
        }

        for (const msg of messages) {
            const row = document.createElement('tr');

            const statusCell = document.createElement('td');
            const badge = document.createElement('span');
            badge.className = `badge ${msg.isRead ? 'badge--read' : 'badge--unread'}`;
            badge.textContent = msg.isRead ? 'Read' : 'Unread';
            statusCell.append(badge);
            row.append(statusCell);

            const senderCell = document.createElement('td');
            senderCell.className = 'message-sender';
            const nameEl = document.createElement('strong');
            nameEl.textContent = msg.fullName;
            const emailEl = document.createElement('small');
            emailEl.textContent = msg.email;
            senderCell.append(nameEl, emailEl);
            row.append(senderCell);

            const previewCell = document.createElement('td');
            previewCell.className = 'message-preview';
            const subjEl = document.createElement('strong');
            subjEl.textContent = msg.subject || 'General inquiry';
            const bodyPreviewEl = document.createElement('p');
            bodyPreviewEl.textContent = msg.message;
            previewCell.append(subjEl, bodyPreviewEl);
            row.append(previewCell);

            addTextCell(row, formatDateTime(msg.createdAt));

            const actions = document.createElement('td');
            actions.className = 'row-actions';
            actions.append(
                createActionBtn('View', 'button--secondary', () => openMessageModal(msg.contactMessageId)),
                createActionBtn(
                    msg.isRead ? 'Unread' : 'Read',
                    'button--secondary',
                    () => updateMessageReadStatus(msg.contactMessageId, !msg.isRead, false)
                ),
                createActionBtn('Delete', 'button--danger', () => deleteMessage(msg))
            );
            row.append(actions);
            messagesBody.append(row);
        }
    }

    async function openMessageModal(id) {
        if (!msgModal) {
            return;
        }

        try {
            let msg = await window.apiFetch(`/api/admin/messages/${id}`);
            if (!msg.isRead) {
                msg = await window.apiFetch(`/api/admin/messages/${id}/read`, {
                    method: 'PATCH',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ isRead: true })
                });
                await Promise.all([loadMessages(), refreshUnreadCount()]);
            }

            currentModalMessage = msg;
            populateMessageModal(msg);
            msgModal.showModal();
        } catch (error) {
            window.showToast(error.message || 'Unable to load contact message.', 'error');
        }
    }

    function populateMessageModal(msg) {
        document.getElementById('msg-view-name').textContent = msg.fullName || '—';
        document.getElementById('msg-view-email').textContent = msg.email || '—';
        document.getElementById('msg-view-phone').textContent = msg.phone || 'Not provided';
        document.getElementById('msg-view-subject').textContent = msg.subject || 'General inquiry';
        document.getElementById('msg-view-date').textContent = formatDateTime(msg.createdAt);
        document.getElementById('msg-view-status').textContent = msg.isRead ? 'Read' : 'Unread';
        document.getElementById('msg-view-body').textContent = msg.message || '';

        if (toggleReadModalBtn) {
            toggleReadModalBtn.textContent = msg.isRead ? 'Mark as Unread' : 'Mark as Read';
        }
    }

    async function updateMessageReadStatus(id, isRead, updateModal) {
        try {
            const updated = await window.apiFetch(`/api/admin/messages/${id}/read`, {
                method: 'PATCH',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ isRead })
            });

            if (updateModal && currentModalMessage?.contactMessageId === id) {
                currentModalMessage = updated;
                populateMessageModal(updated);
            }

            window.showToast(isRead ? 'Message marked as read.' : 'Message marked as unread.');
            await Promise.all([loadMessages(), refreshUnreadCount()]);
        } catch (error) {
            window.showToast(error.message || 'Unable to update message status.', 'error');
        }
    }

    async function deleteMessage(msg) {
        const confirmed = await window.confirmDialog(
            `Delete the message from ${msg.fullName}? This cannot be undone.`,
            'Delete',
            'danger'
        );
        if (!confirmed) {
            return false;
        }

        try {
            await window.apiFetch(`/api/admin/messages/${msg.contactMessageId}`, {
                method: 'DELETE'
            });
            window.showToast('Contact message deleted.');
            await Promise.all([loadMessages(), refreshUnreadCount()]);
            return true;
        } catch (error) {
            window.showToast(error.message || 'Unable to delete contact message.', 'error');
            return false;
        }
    }

    async function refreshUnreadCount() {
        try {
            const stats = await window.apiFetch('/api/admin/stats?months=12');
            setStat('stat-unread-messages', stats.unreadContactMessages);
        } catch {
            // Non-blocking badge refresh
        }
    }

    function setStat(id, value) {
        const el = document.getElementById(id);
        if (el) {
            el.textContent = String(value);
        }
    }

    function setStatus(el, text, isError) {
        if (!el) {
            return;
        }
        el.textContent = text;
        el.classList.toggle('status-message--error', Boolean(isError));
    }
}

// =========================================================================
// Shared DOM Helpers
// =========================================================================
function addTextCell(row, text, className = '') {
    const cell = document.createElement('td');
    cell.textContent = text;
    if (className) {
        cell.className = className;
    }
    row.append(cell);
}

function createActionBtn(label, variantClass, onClick) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = `button button--small ${variantClass}`;
    btn.textContent = label;
    btn.addEventListener('click', onClick);
    return btn;
}

function capitalize(str) {
    return str ? str.charAt(0).toUpperCase() + str.slice(1) : str;
}

function formatDate(value) {
    if (!value) {
        return '—';
    }
    const date = new Date(value);
    return Number.isNaN(date.getTime())
        ? value
        : new Intl.DateTimeFormat('en-GB', {
            day: '2-digit',
            month: 'short',
            year: 'numeric'
        }).format(date);
}

function formatDateTime(value) {
    if (!value) {
        return '—';
    }
    const date = new Date(value);
    return Number.isNaN(date.getTime())
        ? value
        : new Intl.DateTimeFormat('en-GB', {
            day: '2-digit',
            month: 'short',
            year: 'numeric',
            hour: '2-digit',
            minute: '2-digit'
        }).format(date);
}
