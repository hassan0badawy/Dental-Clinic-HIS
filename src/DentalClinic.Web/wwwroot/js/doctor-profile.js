// OWNER: P1 - Doctor Self-Profile Page (GET/PUT /api/doctors/me)

document.addEventListener('DOMContentLoaded', async () => {
    const statusEl = document.getElementById('doc-profile-status');
    const missingBanner = document.getElementById('doc-missing-banner');
    const cardEl = document.getElementById('doc-profile-card');
    const gridEl = document.getElementById('doc-profile-grid');
    const editBtn = document.getElementById('edit-doc-profile-btn');
    const editForm = document.getElementById('doc-profile-edit-form');
    const cancelBtn = document.getElementById('cancel-doc-profile-edit');
    const saveBtn = document.getElementById('save-doc-profile-btn');
    const formMsg = document.getElementById('doc-profile-form-message');

    let currentDoctor = null;

    try {
        await window.requireRole(['Doctor']);
        currentDoctor = await window.apiFetch('/api/doctors/me');
        renderProfile(currentDoctor);
        statusEl.textContent = '';
        cardEl.hidden = false;
        editBtn.hidden = false;
    } catch (error) {
        if (error.status === 404) {
            statusEl.textContent = '';
            missingBanner.textContent = error.message || 'Doctor profile not found. Please contact an administrator.';
            missingBanner.hidden = false;
        } else {
            statusEl.textContent = error.message || 'Unable to load your doctor profile.';
            statusEl.classList.add('status-message--error');
        }
    }

    editBtn.addEventListener('click', () => {
        if (!currentDoctor) return;
        clearErrors();
        document.getElementById('edit-doc-specialty').value = currentDoctor.specialty || '';
        document.getElementById('edit-doc-bio').value = currentDoctor.bio || '';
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

        const specialty = document.getElementById('edit-doc-specialty').value.trim();
        const bio = document.getElementById('edit-doc-bio').value.trim() || null;

        if (!specialty || specialty.length > 100) {
            setError('Specialty', 'Specialty is required (max 100 characters).');
            return;
        }
        if (bio && bio.length > 1000) {
            setError('Bio', 'Bio cannot exceed 1000 characters.');
            return;
        }

        saveBtn.disabled = true;
        saveBtn.textContent = 'Saving...';

        try {
            const updated = await window.apiFetch('/api/doctors/me', {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ specialty, bio })
            });

            currentDoctor = updated;
            renderProfile(currentDoctor);
            editForm.hidden = true;
            gridEl.hidden = false;
            editBtn.hidden = false;
            window.showToast('Doctor profile updated.');
        } catch (error) {
            if (error.data?.errors) {
                for (const [key, val] of Object.entries(error.data.errors)) {
                    const text = Array.isArray(val) ? val.join(' ') : String(val);
                    setError(key.charAt(0).toUpperCase() + key.slice(1), text);
                }
            }
            formMsg.textContent = error.message || 'Unable to update doctor profile.';
            formMsg.hidden = false;
        } finally {
            saveBtn.disabled = false;
            saveBtn.textContent = 'Save Changes';
        }
    });

    function renderProfile(doc) {
        const fullName = doc.fullName || 'Doctor';
        const initials = fullName
            .split(/\s+/)
            .filter(Boolean)
            .slice(0, 2)
            .map(p => p[0].toUpperCase())
            .join('') || 'DR';

        document.getElementById('doc-profile-initials').textContent = initials;
        document.getElementById('doc-profile-name').textContent = fullName;
        document.getElementById('doc-profile-specialty-badge').textContent = doc.specialty || 'Not specified';

        const statusBadge = document.getElementById('doc-profile-status-badge');
        const active = doc.isActive !== false;
        statusBadge.textContent = active ? 'Active' : 'Inactive';
        statusBadge.className = `badge ${active ? 'badge--active' : 'badge--inactive'}`;

        document.getElementById('doc-profile-fullname').textContent = fullName;
        document.getElementById('doc-profile-specialty').textContent = doc.specialty || 'Not specified';
        document.getElementById('doc-profile-email').textContent = doc.email || '—';
        document.getElementById('doc-profile-phone').textContent = doc.phone || 'Not provided';
        document.getElementById('doc-profile-address').textContent = doc.address || 'Not provided';
        document.getElementById('doc-profile-bio').textContent = doc.bio || 'No bio added yet.';
    }

    function setError(field, text) {
        const el = document.querySelector(`[data-doc-profile-error="${CSS.escape(field)}"]`);
        if (el) el.textContent = text;
    }

    function clearErrors() {
        document.querySelectorAll('[data-doc-profile-error]').forEach(el => { el.textContent = ''; });
        formMsg.hidden = true;
        formMsg.textContent = '';
    }
});
