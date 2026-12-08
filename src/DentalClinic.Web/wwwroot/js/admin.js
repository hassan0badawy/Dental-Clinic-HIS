// OWNER: P1 - Admin Dashboard & Staff/Doctors Account Management

document.addEventListener('DOMContentLoaded', async () => {
    const tableBody = document.getElementById('staff-table-body');
    const isStaffManagementPage = Boolean(tableBody);
    const statusEl = document.getElementById(isStaffManagementPage ? 'staff-status' : 'overview-status');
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

    if (isStaffManagementPage) {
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
    }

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
            updateStats();
            if (isStaffManagementPage) {
                renderTable();
                statusEl.textContent = allStaff.length === 1
                    ? '1 staff/doctor account'
                    : `${allStaff.length} staff/doctor accounts`;
            } else if (statusEl) {
                statusEl.textContent = '';
            }
        } catch (error) {
            if (statusEl) {
                statusEl.textContent = error.message || 'Unable to load accounts.';
                statusEl.classList.add('status-message--error');
            }
            if (tableBody) {
                tableBody.replaceChildren();
            }
        }
    }

    function updateStats() {
        const doctors = allStaff.filter(u => u.role === 'Doctor').length;
        const staff = allStaff.filter(u => u.role === 'Staff').length;
        const active = allStaff.filter(u => u.isActive).length;
        const inactive = allStaff.filter(u => !u.isActive).length;

        const setStat = (id, value) => {
            const el = document.getElementById(id);
            if (el) {
                el.textContent = String(value);
            }
        };

        setStat('stat-doctors', doctors);
        setStat('stat-staff', staff);
        setStat('stat-active', active);
        setStat('stat-inactive', inactive);
        setStat('overview-total-accounts', allStaff.length);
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
});
