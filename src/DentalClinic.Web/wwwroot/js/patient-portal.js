let selectedSlot = null;
let rescheduleAppointment = null;
let selectedRescheduleSlot = null;
let patientProfile = null;
let photoPreviewUrl = null;

document.addEventListener('DOMContentLoaded', async () => {
    try {
        await window.requireRole(['Patient']);
        document.getElementById('doctor-select').addEventListener('change', loadSlots);
        document.getElementById('appointment-date').addEventListener('change', loadSlots);
        document.getElementById('duration-select').addEventListener('change', loadSlots);
        document.getElementById('book-button').addEventListener('click', bookAppointment);
        document.getElementById('reschedule-date').addEventListener('change', loadRescheduleSlots);
        document.getElementById('reschedule-duration').addEventListener('change', loadRescheduleSlots);
        document.getElementById('close-reschedule').addEventListener('click', () => {
            document.getElementById('reschedule-dialog').close();
        });
        document.getElementById('save-reschedule').addEventListener('click', saveReschedule);
        document.getElementById('edit-profile').addEventListener('click', openProfileEditor);
        document.getElementById('close-profile-dialog').addEventListener('click', closeProfileEditor);
        document.getElementById('cancel-profile-edit').addEventListener('click', closeProfileEditor);
        document.getElementById('profile-form').addEventListener('submit', saveProfile);
        document.getElementById('edit-profile-photo').addEventListener('change', previewSelectedPhoto);
        document.getElementById('remove-profile-photo').addEventListener('click', removeProfilePhoto);
        document.getElementById('profile-dialog').addEventListener('close', clearPhotoPreviewUrl);
        setDateMinimums();
        await Promise.all([
            loadProfile(),
            loadDoctors(),
            loadAppointments(),
            loadVisits(),
            loadPatientFiles()
        ]);
    } catch (error) {
        if (error.status !== 401 && error.status !== 403) {
            showMessage(error.message || 'Unable to load your patient portal.');
        }
    }
});

function setDateMinimums() {
    const today = clinicDate(new Date());
    document.getElementById('appointment-date').min = today;
    document.getElementById('reschedule-date').min = today;
    document.getElementById('edit-profile-dob').max = today;
}

async function loadProfile() {
    patientProfile = await window.apiFetch('/api/patient-portal/me');
    renderProfile(patientProfile);
}

function renderProfile(profile) {
    const name = profile.fullName || 'Patient';
    const initials = name.trim().split(/\s+/).slice(0, 2).map(part => part[0]).join('').toUpperCase();
    document.getElementById('patient-name').textContent = name;
    document.getElementById('profile-full-name').textContent = name;
    document.getElementById('profile-email').textContent = profile.email || '—';
    document.getElementById('profile-phone').textContent = profile.phone || '—';
    document.getElementById('profile-dob').textContent = profile.dateOfBirth || '—';
    document.getElementById('profile-gender').textContent = profile.gender || '—';
    document.getElementById('profile-address').textContent = profile.address || '—';
    document.getElementById('patient-photo-placeholder').textContent = initials || 'DC';

    const image = document.getElementById('patient-photo');
    image.hidden = !profile.photoUrl;
    image.src = profile.photoUrl || '';
    document.getElementById('patient-photo-placeholder').hidden = Boolean(profile.photoUrl);
    document.querySelectorAll('[data-user-name]').forEach(element => {
        element.textContent = name;
    });
}

function openProfileEditor() {
    const form = document.getElementById('profile-form');
    form.reset();
    clearProfileErrors();
    document.getElementById('profile-form-message').hidden = true;
    document.getElementById('edit-profile-fullname').value = patientProfile.fullName || '';
    document.getElementById('edit-profile-dob').value = patientProfile.dateOfBirth || '';
    document.getElementById('edit-profile-email').value = patientProfile.email || '';
    document.getElementById('edit-profile-phone').value = patientProfile.phone || '';
    document.getElementById('edit-profile-gender').value = patientProfile.gender || '';
    document.getElementById('edit-profile-address').value = patientProfile.address || '';
    document.getElementById('remove-photo-value').value = 'false';
    document.getElementById('edit-profile-photo').value = '';
    setPhotoPreview(patientProfile.photoUrl || null);
    document.getElementById('remove-profile-photo').hidden = !patientProfile.photoUrl;
    document.getElementById('profile-dialog').showModal();
}

function closeProfileEditor() {
    document.getElementById('profile-dialog').close();
}

function previewSelectedPhoto(event) {
    const file = event.target.files[0];
    if (!file) return;

    const allowedTypes = ['image/jpeg', 'image/png', 'image/webp'];
    const allowedExtensions = /\.(jpe?g|png|webp)$/i;
    if (!allowedTypes.includes(file.type) || !allowedExtensions.test(file.name) || file.size > 2 * 1024 * 1024) {
        setProfileFieldError('Photo', 'Choose a JPG, PNG or WebP image up to 2 MB.');
        event.target.value = '';
        return;
    }

    clearProfileFieldError('Photo');
    document.getElementById('remove-photo-value').value = 'false';
    setPhotoPreview(file);
    document.getElementById('remove-profile-photo').hidden = false;
}

function setPhotoPreview(source) {
    clearPhotoPreviewUrl();
    const image = document.getElementById('profile-photo-preview');
    const placeholder = document.getElementById('profile-photo-preview-placeholder');
    if (!source) {
        image.removeAttribute('src');
        image.hidden = true;
        placeholder.hidden = false;
        return;
    }

    if (source instanceof File) {
        photoPreviewUrl = URL.createObjectURL(source);
        image.src = photoPreviewUrl;
    } else {
        image.src = source;
    }
    image.hidden = false;
    placeholder.hidden = true;
}

function removeProfilePhoto() {
    document.getElementById('edit-profile-photo').value = '';
    document.getElementById('remove-photo-value').value = patientProfile.photoUrl ? 'true' : 'false';
    setPhotoPreview(null);
    document.getElementById('remove-profile-photo').hidden = true;
}

function clearPhotoPreviewUrl() {
    if (photoPreviewUrl) {
        URL.revokeObjectURL(photoPreviewUrl);
        photoPreviewUrl = null;
    }
}

async function saveProfile(event) {
    event.preventDefault();
    clearProfileErrors();
    const form = event.currentTarget;
    if (!form.reportValidity()) return;

    const formData = new FormData(form);
    if (!document.getElementById('edit-profile-photo').files.length) {
        formData.delete('Photo');
    }
    const button = document.getElementById('save-profile');
    const summary = document.getElementById('profile-form-message');
    button.disabled = true;
    button.textContent = 'Saving...';
    summary.hidden = true;

    try {
        patientProfile = await window.apiFetch('/api/patient-portal/me', {
            method: 'PUT',
            body: formData
        });
        renderProfile(patientProfile);
        closeProfileEditor();
        window.showToast('Your profile has been updated.');
    } catch (error) {
        showProfileErrors(error);
    } finally {
        button.disabled = false;
        button.textContent = 'Save changes';
    }
}

function showProfileErrors(error) {
    const errors = error.data && error.data.errors;
    let hasFieldErrors = false;
    if (errors && typeof errors === 'object') {
        Object.entries(errors).forEach(([field, messages]) => {
            const target = Array.from(document.querySelectorAll('[data-profile-error]'))
                .find(element => element.dataset.profileError.toLowerCase() === field.toLowerCase());
            if (target) {
                target.textContent = Array.isArray(messages) ? messages.join(' ') : String(messages);
                hasFieldErrors = true;
            }
        });
    }

    const summary = document.getElementById('profile-form-message');
    summary.textContent = error.message || 'Unable to update your profile.';
    summary.hidden = hasFieldErrors;
    if (!hasFieldErrors) summary.hidden = false;
}

function clearProfileErrors() {
    document.querySelectorAll('[data-profile-error]').forEach(element => {
        element.textContent = '';
    });
    document.getElementById('profile-form-message').textContent = '';
}

function setProfileFieldError(field, message) {
    const target = Array.from(document.querySelectorAll('[data-profile-error]'))
        .find(element => element.dataset.profileError === field);
    if (target) target.textContent = message;
}

function clearProfileFieldError(field) {
    const target = Array.from(document.querySelectorAll('[data-profile-error]'))
        .find(element => element.dataset.profileError === field);
    if (target) target.textContent = '';
}

async function loadDoctors() {
    const doctors = await window.apiFetch('/api/patient-portal/doctors');
    const select = document.getElementById('doctor-select');
    doctors.forEach(doctor => {
        const option = document.createElement('option');
        option.value = doctor.doctorId;
        option.textContent = `${doctor.fullName} — ${doctor.specialty}`;
        select.append(option);
    });
}

async function loadSlots() {
    selectedSlot = null;
    const doctorId = document.getElementById('doctor-select').value;
    const date = document.getElementById('appointment-date').value;
    const duration = document.getElementById('duration-select').value;
    const list = document.getElementById('slot-list');
    const button = document.getElementById('book-button');
    list.textContent = '';
    button.disabled = true;
    if (!doctorId || !date) return;

    try {
        const slots = await getAvailableSlots(doctorId, date, duration);
        renderSlots(slots, list, slot => {
            selectedSlot = slot;
            button.disabled = false;
        });
    } catch (error) {
        showMessage(error.message);
    }
}

async function getAvailableSlots(doctorId, date, duration) {
    const query = new URLSearchParams({ date, durationMinutes: duration });
    return window.apiFetch(`/api/patient-portal/doctors/${doctorId}/availability?${query}`);
}

function renderSlots(slots, list, onSelect) {
    list.textContent = '';
    if (slots.length === 0) {
        const empty = document.createElement('p');
        empty.className = 'portal-muted';
        empty.textContent = 'No available times for this date and duration.';
        list.append(empty);
        return;
    }

    slots.forEach(slot => {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'portal-slot';
        button.textContent = formatTime(slot.start);
        button.addEventListener('click', () => {
            list.querySelectorAll('.portal-slot').forEach(item => item.classList.remove('is-selected'));
            button.classList.add('is-selected');
            onSelect(slot);
        });
        list.append(button);
    });
}

async function bookAppointment() {
    if (!selectedSlot) return;
    try {
        await window.apiFetch('/api/patient-portal/appointments', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                doctorId: Number(document.getElementById('doctor-select').value),
                startTime: selectedSlot.start,
                durationMinutes: Number(document.getElementById('duration-select').value)
            })
        });
        window.showToast('Appointment booked.');
        await Promise.all([loadSlots(), loadAppointments()]);
    } catch (error) {
        showMessage(error.message);
    }
}

async function loadAppointments() {
    const appointments = await window.apiFetch('/api/patient-portal/appointments');
    const list = document.getElementById('appointments-list');
    list.textContent = '';
    if (appointments.length === 0) {
        const empty = document.createElement('p');
        empty.className = 'portal-muted';
        empty.textContent = 'You do not have any appointments yet.';
        list.append(empty);
        return;
    }

    appointments.forEach(appointment => {
        const card = document.createElement('article');
        card.className = 'portal-appointment';
        const details = document.createElement('div');
        const doctor = document.createElement('h3');
        doctor.textContent = appointment.doctorName;
        const specialty = document.createElement('p');
        specialty.className = 'portal-muted';
        specialty.textContent = appointment.specialty;
        const date = document.createElement('p');
        date.className = 'portal-appointment__date';
        date.textContent = formatDateTime(appointment.startTime);
        details.append(doctor, specialty, date);

        const status = document.createElement('span');
        status.className = `portal-status portal-status--${appointment.status.toLowerCase()}`;
        status.textContent = appointment.status;
        const content = document.createElement('div');
        content.className = 'portal-appointment__top';
        content.append(details, status);
        card.append(content);

        if (appointment.status === 'Booked') {
            const actions = document.createElement('div');
            actions.className = 'portal-appointment__actions';
            const reschedule = document.createElement('button');
            reschedule.type = 'button';
            reschedule.className = 'button button--secondary button--small';
            reschedule.textContent = 'Reschedule';
            reschedule.addEventListener('click', () => openReschedule(appointment));
            const cancel = document.createElement('button');
            cancel.type = 'button';
            cancel.className = 'button button--secondary button--small';
            cancel.textContent = 'Cancel';
            cancel.addEventListener('click', () => cancelAppointment(appointment));
            actions.append(reschedule, cancel);
            card.append(actions);
        }
        list.append(card);
    });
}

async function loadVisits() {
    const list = document.getElementById('patient-visits-list');
    try {
        const visits = await window.apiFetch('/api/patient-portal/visits');
        document.getElementById('visits-count').textContent = String(visits.length);
        document.getElementById('visits-count').hidden = false;
        list.replaceChildren();

        if (visits.length === 0) {
            list.append(recordMessage('No visits have been recorded yet.'));
            return;
        }

        visits.forEach(visit => list.append(renderVisit(visit)));
    } catch (error) {
        if (error.status !== 401) {
            list.replaceChildren(recordMessage(error.message || 'Unable to load your visit history.', true));
        }
    }
}

function renderVisit(visit) {
    const status = String(visit.status || '');
    const typeLabels = { Consultation: 'Consultation', Treatment: 'Treatment', FollowUp: 'Follow-up' };
    const statusLabels = { InProgress: 'In progress', Completed: 'Completed', Cancelled: 'Cancelled' };
    const card = createPortalElement('article', `visit-card visit-card--${status.toLowerCase()}`);
    const top = createPortalElement('div', 'visit-card__top');
    const identity = createPortalElement('div', 'visit-card__identity');
    identity.append(
        createPortalElement('p', 'visit-card__date', formatDateTime(visit.visitDate)),
        createPortalElement('p', 'visit-card__doctor', formatDoctorName(visit.doctorName)));

    const badges = createPortalElement('div', 'visit-card__badges');
    badges.append(
        createPortalElement('span', 'badge badge--type', typeLabels[visit.visitType] || visit.visitType),
        createPortalElement('span', `badge badge--${status.toLowerCase()}`,
            statusLabels[status] || status));
    top.append(identity, badges);
    card.append(top);

    const details = createPortalElement('dl');
    addVisitDetail(details, 'Diagnosis', visit.diagnosis);
    if (visit.followUpDate) {
        addVisitDetail(details, 'Follow-up date', formatDate(visit.followUpDate));
    }
    if (visit.procedures && visit.procedures.length) {
        const row = createPortalElement('div');
        row.append(createPortalElement('dt', null, 'Procedures'));
        const procedureList = createPortalElement('ul', 'visit-procedures');
        visit.procedures.forEach(procedure => {
            const label = procedure.toothNumber
                ? `${procedure.name} · tooth ${procedure.toothNumber}`
                : procedure.name;
            procedureList.append(createPortalElement('li', null, label));
        });
        const value = createPortalElement('dd');
        value.append(procedureList);
        row.append(value);
        details.append(row);
    }
    if (details.children.length) card.append(details);
    return card;
}

function addVisitDetail(list, label, value) {
    if (!value) return;
    const row = createPortalElement('div');
    row.append(
        createPortalElement('dt', null, label),
        createPortalElement('dd', null, value));
    list.append(row);
}

async function loadPatientFiles() {
    const list = document.getElementById('patient-files-list');
    try {
        const files = await window.apiFetch('/api/patient-portal/files');
        document.getElementById('files-count').textContent = String(files.length);
        document.getElementById('files-count').hidden = false;
        list.replaceChildren();

        if (files.length === 0) {
            list.append(recordMessage('No files have been shared with you yet.'));
            return;
        }

        files.forEach(file => list.append(renderPatientFile(file)));
    } catch (error) {
        if (error.status !== 401) {
            list.replaceChildren(recordMessage(error.message || 'Unable to load your files.', true));
        }
    }
}

function renderPatientFile(file) {
    const row = createPortalElement('article', 'patient-files__item');
    const details = createPortalElement('div');
    details.append(createPortalElement('strong', null, file.fileName));
    details.append(createPortalElement('p', 'muted',
        `${file.category} · ${formatFileSize(file.sizeBytes)} · ${formatDateTime(file.uploadedAt)}`));
    if (file.description) details.append(createPortalElement('p', null, file.description));

    const actions = createPortalElement('div', 'patient-files__actions');
    const view = createPortalElement('a', 'button button--secondary button--small', 'View');
    view.href = `/api/patient-portal/files/${encodeURIComponent(file.fileId)}/download?inline=true`;
    view.target = '_blank';
    view.rel = 'noopener';
    const download = createPortalElement('a', 'button button--secondary button--small', 'Download');
    download.href = `/api/patient-portal/files/${encodeURIComponent(file.fileId)}/download`;
    actions.append(view, download);
    row.append(details, actions);
    return row;
}

function createPortalElement(tag, className, text) {
    const element = document.createElement(tag);
    if (className) element.className = className;
    if (text !== undefined && text !== null) element.textContent = text;
    return element;
}

function recordMessage(message, isError = false) {
    return createPortalElement(
        'p',
        isError ? 'patient-record-empty patient-record-error' : 'patient-record-empty',
        message);
}

function formatDoctorName(name) {
    if (!name) return 'Doctor';
    return /^Dr\.?\s/i.test(name) ? name : `Dr. ${name}`;
}

function formatFileSize(sizeBytes) {
    if (sizeBytes < 1024) return `${sizeBytes} B`;
    if (sizeBytes < 1024 * 1024) return `${Math.ceil(sizeBytes / 1024)} KB`;
    return `${(sizeBytes / (1024 * 1024)).toFixed(1)} MB`;
}

function formatDate(value) {
    if (!value) return '—';
    const date = new Date(`${value}T00:00:00`);
    return Number.isNaN(date.getTime())
        ? value
        : new Intl.DateTimeFormat([], {
            timeZone: 'Africa/Cairo',
            dateStyle: 'medium'
        }).format(date);
}

async function openReschedule(appointment) {
    rescheduleAppointment = appointment;
    selectedRescheduleSlot = null;
    document.getElementById('reschedule-date').value = clinicDate(appointment.startTime);
    document.getElementById('reschedule-duration').value =
        String((new Date(appointment.endTime) - new Date(appointment.startTime)) / 60000);
    document.getElementById('save-reschedule').disabled = true;
    document.getElementById('reschedule-dialog').showModal();
    await loadRescheduleSlots();
}

async function loadRescheduleSlots() {
    if (!rescheduleAppointment) return;
    selectedRescheduleSlot = null;
    const list = document.getElementById('reschedule-slots');
    const saveButton = document.getElementById('save-reschedule');
    const date = document.getElementById('reschedule-date').value;
    const duration = document.getElementById('reschedule-duration').value;
    list.textContent = '';
    saveButton.disabled = true;
    if (!date) return;

    try {
        const slots = await getAvailableSlots(rescheduleAppointment.doctorId, date, duration);
        renderSlots(slots, list, slot => {
            selectedRescheduleSlot = slot;
            saveButton.disabled = false;
        });
    } catch (error) {
        showMessage(error.message);
    }
}

async function saveReschedule() {
    if (!rescheduleAppointment || !selectedRescheduleSlot) return;
    try {
        await window.apiFetch(
            `/api/patient-portal/appointments/${rescheduleAppointment.appointmentId}/reschedule`,
            {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    startTime: selectedRescheduleSlot.start,
                    durationMinutes: Number(document.getElementById('reschedule-duration').value)
                })
            });
        document.getElementById('reschedule-dialog').close();
        rescheduleAppointment = null;
        window.showToast('Appointment rescheduled.');
        await loadAppointments();
    } catch (error) {
        showMessage(error.message);
    }
}

async function cancelAppointment(appointment) {
    if (!await window.confirmDialog('Cancel this appointment?', 'Cancel appointment', 'danger')) return;
    try {
        await window.apiFetch(
            `/api/patient-portal/appointments/${appointment.appointmentId}/cancel`,
            { method: 'POST' });
        window.showToast('Appointment cancelled.');
        await loadAppointments();
    } catch (error) {
        showMessage(error.message);
    }
}

function clinicDate(value) {
    const parts = new Intl.DateTimeFormat('en', {
        timeZone: 'Africa/Cairo',
        year: 'numeric',
        month: '2-digit',
        day: '2-digit'
    }).formatToParts(new Date(value));
    const part = type => parts.find(item => item.type === type).value;
    return `${part('year')}-${part('month')}-${part('day')}`;
}

function formatTime(value) {
    return new Intl.DateTimeFormat([], {
        timeZone: 'Africa/Cairo',
        hour: '2-digit',
        minute: '2-digit'
    }).format(new Date(value));
}

function formatDateTime(value) {
    return new Intl.DateTimeFormat([], {
        timeZone: 'Africa/Cairo',
        dateStyle: 'medium',
        timeStyle: 'short'
    }).format(new Date(value));
}

function showMessage(message) {
    const alert = document.getElementById('portal-toast');
    alert.textContent = message;
    alert.hidden = false;
    window.scrollTo({ top: 0, behavior: 'smooth' });
}
