// OWNER: P1 - Admin Doctors Management & Clinic Doctors Directory

document.addEventListener('DOMContentLoaded', async () => {
    const tableBody = document.getElementById('doctors-table-body');
    const statusEl = document.getElementById('doctors-status');
    const emptyEl = document.getElementById('doctors-empty');
    const searchInput = document.getElementById('doctor-search');
    const statusFilter = document.getElementById('doctor-status-filter');

    const modal = document.getElementById('doctor-modal');
    const modalTitle = document.getElementById('doctor-modal-title');
    const form = document.getElementById('doctor-form');
    const formMsg = document.getElementById('doctor-form-message');
    const saveBtn = document.getElementById('save-doctor-btn');
    const passwordWrap = document.getElementById('doc-password-wrap');
    const passwordInput = document.getElementById('doc-password');
    const viewModal = document.getElementById('doctor-view-modal');

    let isAdmin = false;
    let doctors = [];
    let editingDoctor = null;

    try {
        const user = await window.requireRole(['Admin', 'Staff']);
        isAdmin = user.role === 'Admin';
        configureRoleUi(user.role);
        await loadDoctors();
    } catch (error) {
        statusEl.textContent = error.message || 'Unable to load doctors.';
        statusEl.classList.add('status-message--error');
    }

    searchInput.addEventListener('input', () => renderTable());
    statusFilter.addEventListener('change', () => renderTable());
    document.getElementById('close-doctor-view').addEventListener('click', () => viewModal.close());

    if (isAdmin) {
        document.getElementById('open-create-doctor').addEventListener('click', openCreateModal);
        document.getElementById('close-doctor-modal').addEventListener('click', () => modal.close());
        document.getElementById('cancel-doctor-modal').addEventListener('click', () => modal.close());

        form.addEventListener('submit', async event => {
            event.preventDefault();
            clearFormErrors();

            const payload = {
                fullName: document.getElementById('doc-fullname').value.trim(),
                email: document.getElementById('doc-email').value.trim(),
                specialty: document.getElementById('doc-specialty').value.trim(),
                phone: document.getElementById('doc-phone').value.trim() || null,
                calendarId: document.getElementById('doc-calendar').value.trim() || null,
                bio: document.getElementById('doc-bio').value.trim() || null,
                address: document.getElementById('doc-address').value.trim() || null
            };

            if (!editingDoctor) {
                payload.password = passwordInput.value;
            } else {
                payload.isActive = editingDoctor.isActive;
            }

            const errors = validatePayload(payload, !editingDoctor);
            if (Object.keys(errors).length > 0) {
                displayFormErrors(errors);
                return;
            }

            saveBtn.disabled = true;
            saveBtn.textContent = editingDoctor ? 'Saving changes...' : 'Creating doctor...';

            try {
                if (editingDoctor) {
                    await window.apiFetch(`/api/doctors/${editingDoctor.doctorId}`, {
                        method: 'PUT',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify(payload)
                    });
                    window.showToast('Doctor profile updated.');
                } else {
                    await window.apiFetch('/api/doctors', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify(payload)
                    });
                    window.showToast('Doctor account and profile created.');
                }

                modal.close();
                await loadDoctors();
            } catch (error) {
                if (error.data?.errors) {
                    displayFormErrors(error.data.errors);
                }
                showFormMessage(error.message || 'Unable to save doctor profile.');
            } finally {
                saveBtn.disabled = false;
                saveBtn.textContent = editingDoctor ? 'Save Changes' : 'Create Doctor';
            }
        });
    }

    function configureRoleUi(role) {
        if (role === 'Admin') {
            document.querySelectorAll('[data-admin-nav]').forEach(el => { el.hidden = false; });
            document.querySelectorAll('[data-staff-only-nav]').forEach(el => { el.hidden = true; });
            document.querySelectorAll('[data-doctor-only-nav]').forEach(el => { el.hidden = true; });

            document.getElementById('doctors-brand-link').href = '/pages/admin.html';
            document.getElementById('doctors-brand-subtitle').textContent = 'Admin Portal';
            document.getElementById('doctors-topbar-title').textContent = 'Doctors Management';
            document.getElementById('doctors-eyebrow').innerHTML = 'ADMINISTRATION <span>·</span> DOCTOR PROFILES';
            document.getElementById('doctors-heading').textContent = 'Doctors Management';
            document.getElementById('doctors-subtitle').textContent = 'Create and manage doctor profiles, specialties, and Google Calendar IDs.';
            document.getElementById('open-create-doctor').hidden = false;
            document.getElementById('doctors-admin-stats').hidden = false;
            document.getElementById('doctor-status-filter').hidden = false;
            document.getElementById('th-calendar').hidden = false;
            document.getElementById('view-doc-calendar-wrap').hidden = false;
        } else if (role === 'Doctor') {
            document.querySelectorAll('[data-doctor-only-nav]').forEach(el => { el.hidden = false; });
        }
    }

    async function loadDoctors() {
        statusEl.textContent = 'Loading doctors...';
        statusEl.classList.remove('status-message--error');
        emptyEl.hidden = true;

        try {
            doctors = await window.apiFetch(isAdmin ? '/api/doctors/admin' : '/api/doctors');
            if (isAdmin) {
                updateStats();
            }
            renderTable();
            statusEl.textContent = doctors.length === 1
                ? '1 doctor profile'
                : `${doctors.length} doctor profiles`;
        } catch (error) {
            statusEl.textContent = error.message || 'Unable to load doctors.';
            statusEl.classList.add('status-message--error');
            tableBody.replaceChildren();
        }
    }

    function updateStats() {
        const active = doctors.filter(d => d.isActive).length;
        const inactive = doctors.filter(d => !d.isActive).length;
        const calendars = doctors.filter(d => Boolean(d.calendarId)).length;

        document.getElementById('stat-doc-total').textContent = String(doctors.length);
        document.getElementById('stat-doc-active').textContent = String(active);
        document.getElementById('stat-doc-inactive').textContent = String(inactive);
        document.getElementById('stat-doc-calendars').textContent = String(calendars);
    }

    function renderTable() {
        const term = searchInput.value.trim().toLowerCase();
        const statusVal = statusFilter.value;

        const filtered = doctors.filter(doc => {
            if (isAdmin && statusVal === 'active' && !doc.isActive) return false;
            if (isAdmin && statusVal === 'inactive' && doc.isActive) return false;
            if (!term) return true;
            return (doc.fullName || '').toLowerCase().includes(term)
                || (doc.email || '').toLowerCase().includes(term)
                || (doc.specialty || '').toLowerCase().includes(term);
        });

        tableBody.replaceChildren();
        emptyEl.hidden = filtered.length > 0;

        for (const doc of filtered) {
            const row = document.createElement('tr');
            addTextCell(row, String(doc.doctorId), 'patient-id');

            const nameCell = document.createElement('td');
            const userBox = document.createElement('div');
            userBox.className = 'user-cell';
            const avatar = document.createElement('span');
            avatar.className = 'user-initials';
            avatar.textContent = getInitials(doc.fullName);
            const meta = document.createElement('div');
            meta.className = 'user-cell__meta';
            const strong = document.createElement('strong');
            strong.textContent = doc.fullName;
            const small = document.createElement('small');
            small.textContent = doc.email;
            meta.append(strong, small);
            userBox.append(avatar, meta);
            nameCell.append(userBox);
            row.append(nameCell);

            const specCell = document.createElement('td');
            const specBadge = document.createElement('span');
            specBadge.className = 'badge badge--role';
            specBadge.textContent = doc.specialty;
            specCell.append(specBadge);
            row.append(specCell);

            addTextCell(row, doc.phone || '—');

            if (isAdmin) {
                const calCell = document.createElement('td');
                if (doc.calendarId) {
                    const chip = document.createElement('span');
                    chip.className = 'calendar-chip';
                    chip.title = doc.calendarId;
                    chip.textContent = doc.calendarId;
                    calCell.append(chip);
                } else {
                    calCell.textContent = 'Not linked';
                }
                row.append(calCell);
            }

            const statusCell = document.createElement('td');
            const statusBadge = document.createElement('span');
            statusBadge.className = `badge ${doc.isActive ? 'badge--active' : 'badge--inactive'}`;
            statusBadge.textContent = doc.isActive ? 'Active' : 'Inactive';
            statusCell.append(statusBadge);
            row.append(statusCell);

            const actions = document.createElement('td');
            actions.className = 'row-actions';
            actions.append(createBtn('View', 'button--secondary', () => openViewModal(doc.doctorId)));

            if (isAdmin) {
                actions.append(createBtn('Edit', 'button--secondary', () => openEditModal(doc.doctorId)));
                actions.append(createBtn(
                    doc.isActive ? 'Deactivate' : 'Activate',
                    doc.isActive ? 'button--danger' : 'button--primary',
                    () => toggleDoctorStatus(doc)
                ));
            }

            row.append(actions);
            tableBody.append(row);
        }
    }

    function openCreateModal() {
        editingDoctor = null;
        form.reset();
        clearFormErrors();
        modalTitle.textContent = 'Add Doctor';
        saveBtn.textContent = 'Create Doctor';
        passwordWrap.hidden = false;
        passwordInput.required = true;
        modal.showModal();
    }

    async function openEditModal(doctorId) {
        clearFormErrors();
        try {
            const doc = await window.apiFetch(`/api/doctors/admin/${doctorId}`);
            editingDoctor = doc;
            modalTitle.textContent = `Edit ${doc.fullName}`;
            saveBtn.textContent = 'Save Changes';
            passwordWrap.hidden = true;
            passwordInput.required = false;
            passwordInput.value = '';

            document.getElementById('doc-fullname').value = doc.fullName || '';
            document.getElementById('doc-email').value = doc.email || '';
            document.getElementById('doc-specialty').value = doc.specialty || '';
            document.getElementById('doc-phone').value = doc.phone || '';
            document.getElementById('doc-calendar').value = doc.calendarId || '';
            document.getElementById('doc-bio').value = doc.bio || '';
            document.getElementById('doc-address').value = doc.address || '';

            modal.showModal();
        } catch (error) {
            window.showToast(error.message || 'Unable to load doctor details.', 'error');
        }
    }

    async function openViewModal(doctorId) {
        try {
            const endpoint = isAdmin ? `/api/doctors/admin/${doctorId}` : `/api/doctors/${doctorId}`;
            const doc = await window.apiFetch(endpoint);

            document.getElementById('view-doc-fullname').textContent = doc.fullName || '—';
            document.getElementById('view-doc-specialty').textContent = doc.specialty || '—';
            document.getElementById('view-doc-email').textContent = doc.email || '—';
            document.getElementById('view-doc-phone').textContent = doc.phone || 'Not provided';
            document.getElementById('view-doc-status').textContent = doc.isActive ? 'Active' : 'Inactive';
            document.getElementById('view-doc-address').textContent = doc.address || 'Not provided';
            document.getElementById('view-doc-bio').textContent = doc.bio || 'No bio added yet.';
            if (isAdmin) {
                document.getElementById('view-doc-calendar').textContent = doc.calendarId || 'Not linked';
            }

            viewModal.showModal();
        } catch (error) {
            window.showToast(error.message || 'Unable to load doctor details.', 'error');
        }
    }

    async function toggleDoctorStatus(doc) {
        const nextActive = !doc.isActive;
        const word = nextActive ? 'Activate' : 'Deactivate';
        const confirmed = await window.confirmDialog(
            `${word} Dr. ${doc.fullName}'s account and profile?`,
            word,
            nextActive ? 'primary' : 'danger'
        );
        if (!confirmed) return;

        try {
            await window.apiFetch(`/api/doctors/${doc.doctorId}`, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    fullName: doc.fullName,
                    email: doc.email,
                    phone: doc.phone,
                    address: doc.address,
                    specialty: doc.specialty,
                    bio: doc.bio,
                    calendarId: doc.calendarId,
                    isActive: nextActive
                })
            });
            window.showToast(`Doctor ${nextActive ? 'activated' : 'deactivated'}.`);
            await loadDoctors();
        } catch (error) {
            window.showToast(error.message || 'Unable to update doctor status.', 'error');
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
        if (!payload.specialty || payload.specialty.length > 100) {
            errors.Specialty = 'Specialty is required (max 100 characters).';
        }
        if (requirePassword && (!payload.password || payload.password.length < 8)) {
            errors.Password = 'Password must be at least 8 characters.';
        }
        return errors;
    }

    function displayFormErrors(errors) {
        for (const [key, value] of Object.entries(errors)) {
            const text = Array.isArray(value) ? value.join(' ') : String(value);
            const target = document.querySelector(`[data-doc-error="${CSS.escape(key)}"]`)
                || document.querySelector(`[data-doc-error="${CSS.escape(capitalize(key))}"]`);
            if (target) {
                target.textContent = text;
            } else {
                showFormMessage(text);
            }
        }
    }

    function clearFormErrors() {
        document.querySelectorAll('[data-doc-error]').forEach(el => { el.textContent = ''; });
        formMsg.hidden = true;
        formMsg.textContent = '';
    }

    function showFormMessage(msg) {
        formMsg.textContent = msg;
        formMsg.hidden = false;
    }

    function addTextCell(row, text, className = '') {
        const cell = document.createElement('td');
        cell.textContent = text;
        if (className) cell.className = className;
        row.append(cell);
    }

    function createBtn(label, variantClass, onClick) {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = `button button--small ${variantClass}`;
        btn.textContent = label;
        btn.addEventListener('click', onClick);
        return btn;
    }

    function getInitials(name) {
        return (name || 'D')
            .split(/\s+/)
            .filter(Boolean)
            .slice(0, 2)
            .map(p => p[0].toUpperCase())
            .join('') || 'D';
    }

    function capitalize(str) {
        return str ? str.charAt(0).toUpperCase() + str.slice(1) : str;
    }
});
