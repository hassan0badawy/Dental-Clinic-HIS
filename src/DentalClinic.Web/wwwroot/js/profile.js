document.addEventListener('DOMContentLoaded', async () => {
    const statusEl = document.getElementById('profile-status');
    const cardEl = document.getElementById('profile-card');
    const gridEl = cardEl.querySelector('.profile-grid');
    const editBtn = document.getElementById('edit-profile-btn');
    const editForm = document.getElementById('profile-edit-form');
    const cancelBtn = document.getElementById('cancel-profile-edit');
    const saveBtn = document.getElementById('save-profile-btn');
    const formMsg = document.getElementById('profile-form-message');

    const doctorEditForm = document.getElementById('doctor-edit-form');
    const cancelDoctorBtn = document.getElementById('cancel-doctor-edit');
    const saveDoctorBtn = document.getElementById('save-doctor-btn');
    const doctorFormMsg = document.getElementById('doctor-form-message');

    let currentUser = null;
    let currentDoctor = null;

    try {
        currentUser = await window.requireRole(['Admin', 'Doctor', 'Staff']);
        configureNavigationForRole(currentUser.role);
        renderProfile(currentUser);
        if (currentUser.role === 'Admin') {
            editBtn.hidden = false;
            document.getElementById('profile-eyebrow').innerHTML = 'PERSONAL ACCOUNT <span>·</span> ADMIN PROFILE';
            document.getElementById('profile-subtitle').textContent = 'View and update your Admin name, phone number, and address.';
        } else if (currentUser.role === 'Doctor') {
            document.getElementById('profile-eyebrow').innerHTML = 'PERSONAL ACCOUNT <span>·</span> DOCTOR PROFILE';
            document.getElementById('profile-subtitle').textContent = 'Account details are read-only. You can update your specialty and bio.';
            try {
                currentDoctor = await window.apiFetch('/api/doctors/me');
                renderDoctorProfile(currentDoctor);
                document.getElementById('doctor-specialty-field').hidden = false;
                document.getElementById('doctor-bio-field').hidden = false;
                editBtn.hidden = false;
            } catch (docErr) {
                if (docErr.status !== 404) {
                    throw docErr;
                }
            }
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
        if (currentUser.role === 'Doctor' && currentDoctor) {
            document.getElementById('edit-doctor-specialty').value = currentDoctor.specialty || '';
            document.getElementById('edit-doctor-bio').value = currentDoctor.bio || '';
            gridEl.hidden = true;
            doctorEditForm.hidden = false;
            editBtn.hidden = true;
            return;
        }
        document.getElementById('edit-profile-fullname').value = currentUser.fullName || '';
        document.getElementById('edit-profile-phone').value = currentUser.phone || '';
        document.getElementById('edit-profile-address').value = currentUser.address || '';
        gridEl.hidden = true;
        editForm.hidden = false;
        editBtn.hidden = true;
    });

    cancelDoctorBtn.addEventListener('click', () => {
        clearErrors();
        doctorEditForm.hidden = true;
        gridEl.hidden = false;
        editBtn.hidden = false;
    });

    doctorEditForm.addEventListener('submit', async event => {
        event.preventDefault();
        clearErrors();

        const specialty = document.getElementById('edit-doctor-specialty').value.trim();
        const bio = document.getElementById('edit-doctor-bio').value.trim() || null;

        if (!specialty || specialty.length > 100) {
            setDoctorError('Specialty', 'Specialty is required (max 100 characters).');
            return;
        }
        if (bio && bio.length > 1000) {
            setDoctorError('Bio', 'Bio cannot exceed 1000 characters.');
            return;
        }

        saveDoctorBtn.disabled = true;
        saveDoctorBtn.textContent = 'Saving...';

        try {
            const updated = await window.apiFetch('/api/doctors/me', {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ specialty, bio })
            });

            currentDoctor = updated;
            renderDoctorProfile(currentDoctor);
            doctorEditForm.hidden = true;
            gridEl.hidden = false;
            editBtn.hidden = false;
            window.showToast('Doctor profile updated.');
        } catch (error) {
            if (error.data?.errors) {
                for (const [key, val] of Object.entries(error.data.errors)) {
                    const text = Array.isArray(val) ? val.join(' ') : String(val);
                    setDoctorError(key.charAt(0).toUpperCase() + key.slice(1), text);
                }
            }
            doctorFormMsg.textContent = error.message || 'Unable to update doctor profile.';
            doctorFormMsg.hidden = false;
        } finally {
            saveDoctorBtn.disabled = false;
            saveDoctorBtn.textContent = 'Save Changes';
        }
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
        if (phone && !window.isValidEgyptianPhone(phone)) {
            setError('Phone', window.EGYPTIAN_PHONE_ERROR);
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

    function setDoctorError(field, text) {
        const el = document.querySelector(`[data-doctor-error="${CSS.escape(field)}"]`);
        if (el) {
            el.textContent = text;
        }
    }

    function clearErrors() {
        document.querySelectorAll('[data-profile-error], [data-doctor-error]').forEach(el => {
            el.textContent = '';
        });
        formMsg.hidden = true;
        formMsg.textContent = '';
        doctorFormMsg.hidden = true;
        doctorFormMsg.textContent = '';
    }

    function configureNavigationForRole(role) {
        const isAdmin = role === 'Admin';
        const setHidden = (id, hidden) => {
            const el = document.getElementById(id);
            if (el) el.hidden = hidden;
        };
        setHidden('nav-admin-dashboard', !isAdmin);
        setHidden('nav-admin-staff', !isAdmin);
        setHidden('nav-admin-doctors', !isAdmin);
        setHidden('nav-staff-overview', isAdmin);
        setHidden('nav-register-patient', isAdmin || role === 'Doctor');
        setHidden('nav-staff-doctors', isAdmin || role === 'Doctor');

        const homeUrl = window.getDashboardUrlForRole(role);
        const brandLink = document.getElementById('profile-brand-link');
        if (brandLink) brandLink.href = homeUrl;
        const backBtn = document.getElementById('back-to-dashboard');
        if (backBtn) backBtn.href = homeUrl;
    }

    function renderDoctorProfile(doc) {
        document.getElementById('profile-specialty').textContent = doc.specialty || 'Not specified';
        document.getElementById('profile-bio').textContent = doc.bio || 'No bio provided';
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
