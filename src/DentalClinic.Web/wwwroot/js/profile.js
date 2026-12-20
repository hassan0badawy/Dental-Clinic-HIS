document.addEventListener('DOMContentLoaded', async () => {
    const statusEl = document.getElementById('profile-status');
    const cardEl = document.getElementById('profile-card');
    const gridEl = cardEl.querySelector('.profile-grid');
    const editBtn = document.getElementById('edit-profile-btn');
    const editForm = document.getElementById('profile-edit-form');
    const cancelBtn = document.getElementById('cancel-profile-edit');
    const saveBtn = document.getElementById('save-profile-btn');
    const formMsg = document.getElementById('profile-form-message');

    let currentUser = null;

    try {
        currentUser = await window.requireRole(['Admin', 'Doctor', 'Staff']);
        configureNavigationForRole(currentUser.role);
        renderProfile(currentUser);
        if (currentUser.role === 'Admin') {
            editBtn.hidden = false;
            document.getElementById('profile-eyebrow').innerHTML = 'PERSONAL ACCOUNT <span>·</span> ADMIN PROFILE';
            document.getElementById('profile-subtitle').textContent = 'View and update your Admin name, phone number, and address.';
        }
        statusEl.textContent = '';
        cardEl.hidden = false;
    } catch (error) {
        statusEl.textContent = error.message || 'Unable to load your profile.';
        statusEl.classList.add('status-message--error');
    }

    editBtn.addEventListener('click', () => {
        if (!currentUser) {
            return;
        }
        clearErrors();
        document.getElementById('edit-profile-fullname').value = currentUser.fullName || '';
        document.getElementById('edit-profile-phone').value = currentUser.phone || '';
        document.getElementById('edit-profile-address').value = currentUser.address || '';
        gridEl.hidden = true;
        editForm.hidden = false;
        editBtn.hidden = true;
    });

    cancelBtn.addEventListener('click', () => {
        clearErrors();
        editForm.hidden = true;
        gridEl.hidden = false;
        editBtn.hidden = false;
    });

    editForm.addEventListener('submit', async event => {
        event.preventDefault();
        clearErrors();

        const fullName = document.getElementById('edit-profile-fullname').value.trim();
        const phone = document.getElementById('edit-profile-phone').value.trim() || null;
        const address = document.getElementById('edit-profile-address').value.trim() || null;

        if (!fullName || fullName.length > 100) {
            setError('FullName', 'Full name is required (max 100 characters).');
            return;
        }

        saveBtn.disabled = true;
        saveBtn.textContent = 'Saving...';

        try {
            const updated = await window.apiFetch('/api/auth/me', {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ fullName, phone, address })
            });

            currentUser = updated;
            renderProfile(currentUser);
            document.querySelectorAll('[data-user-name]').forEach(el => {
                el.textContent = currentUser.fullName || currentUser.email || 'Admin';
            });

            editForm.hidden = true;
            gridEl.hidden = false;
            editBtn.hidden = false;
            window.showToast('Profile updated successfully.');
        } catch (error) {
            if (error.data?.errors) {
                for (const [key, val] of Object.entries(error.data.errors)) {
                    const text = Array.isArray(val) ? val.join(' ') : String(val);
                    setError(key.charAt(0).toUpperCase() + key.slice(1), text);
                }
            }
            formMsg.textContent = error.message || 'Unable to update profile.';
            formMsg.hidden = false;
        } finally {
            saveBtn.disabled = false;
            saveBtn.textContent = 'Save Changes';
        }
    });

    function setError(field, text) {
        const el = document.querySelector(`[data-profile-error="${CSS.escape(field)}"]`);
        if (el) {
            el.textContent = text;
        }
    }

    function clearErrors() {
        document.querySelectorAll('[data-profile-error]').forEach(el => {
            el.textContent = '';
        });
        formMsg.hidden = true;
        formMsg.textContent = '';
    }

    function configureNavigationForRole(role) {
        const isAdmin = role === 'Admin';
        document.getElementById('nav-admin-dashboard').hidden = !isAdmin;
        document.getElementById('nav-admin-staff').hidden = !isAdmin;
        document.getElementById('nav-admin-doctors').hidden = !isAdmin;
        document.getElementById('nav-staff-overview').hidden = isAdmin;
        document.getElementById('nav-register-patient').hidden = isAdmin;
        document.getElementById('nav-staff-doctors').hidden = isAdmin;
        document.getElementById('nav-doctor-profile').hidden = role !== 'Doctor';

        const homeUrl = window.getDashboardUrlForRole(role);
        document.getElementById('profile-brand-link').href = homeUrl;
        document.getElementById('back-to-dashboard').href = homeUrl;
    }

    function renderProfile(user) {
        const fullName = user.fullName || 'User';
        const initials = fullName
            .split(/\s+/)
            .filter(Boolean)
            .slice(0, 2)
            .map(part => part[0].toUpperCase())
            .join('') || 'U';

        document.getElementById('profile-initials').textContent = initials;
        document.getElementById('profile-name').textContent = fullName;
        document.getElementById('profile-role-badge').textContent = user.role || '—';

        const statusBadge = document.getElementById('profile-status-badge');
        const isActive = user.isActive !== false;
        statusBadge.textContent = isActive ? 'Active' : 'Inactive';
        statusBadge.className = `badge ${isActive ? 'badge--active' : 'badge--inactive'}`;

        document.getElementById('profile-fullname').textContent = fullName;
        document.getElementById('profile-email').textContent = user.email || '—';
        document.getElementById('profile-phone').textContent = user.phone || 'Not provided';
        document.getElementById('profile-role').textContent = user.role || '—';
        document.getElementById('profile-address').textContent = user.address || 'Not provided';
        document.getElementById('profile-created').textContent = formatDateTime(user.createdAt);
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
                year: 'numeric'
            }).format(date);
    }
});
