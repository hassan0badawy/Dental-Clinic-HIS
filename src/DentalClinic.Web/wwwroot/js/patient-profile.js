// OWNER: P4 - Patient Profile Page

document.addEventListener('DOMContentLoaded', async () => {
    const WRITE_ROLES = ['Admin', 'Doctor'];
    const status = document.getElementById('patient-status');
    const profileCard = document.getElementById('patient-profile-card');
    const photo = document.getElementById('patient-photo');
    const photoPlaceholder = document.getElementById('patient-photo-placeholder');
    const search = new URLSearchParams(window.location.search);
    const rawId = search.get('id') || '';
    const patientId = /^[1-9]\d*$/.test(rawId) ? Number(rawId) : null;
    const requestedPage = Number.parseInt(search.get('page'), 10);
    const returnPage = Number.isSafeInteger(requestedPage) && requestedPage > 0
        ? requestedPage
        : 1;

    document.getElementById('back-to-patients').href =
        `/pages/patients.html?page=${returnPage}`;

    // Tabs support #visits and #files deep links.
    const tabs = [...document.querySelectorAll('.tabs__tab')];
    function showTab(name, updateHash = true) {
        tabs.forEach(tab => {
            const active = tab.dataset.tab === name;
            tab.classList.toggle('is-active', active);
            tab.setAttribute('aria-selected', String(active));
            tab.tabIndex = active ? 0 : -1;
            document.getElementById(tab.getAttribute('aria-controls')).hidden = !active;
        });
        if (updateHash) {
            history.replaceState(null, '', name === 'overview'
                ? `${location.pathname}${location.search}`
                : `${location.pathname}${location.search}#${name}`);
        }
    }
    tabs.forEach((tab, index) => {
        tab.addEventListener('click', () => showTab(tab.dataset.tab));
        tab.addEventListener('keydown', event => {
            if (event.key !== 'ArrowRight' && event.key !== 'ArrowLeft') return;
            const next = tabs[(index + (event.key === 'ArrowRight' ? 1 : tabs.length - 1)) % tabs.length];
            next.focus();
            showTab(next.dataset.tab);
        });
    });
    function tabFromHash() {
        return location.hash === '#appointments' ? 'appointments'
            : location.hash === '#visits' ? 'visits'
                : location.hash === '#files' ? 'files'
                    : 'overview';
    }
    window.addEventListener('hashchange', () => showTab(tabFromHash(), false));
    // visits.js tells us how many visits there are (shown as a small counter on the tab)
    document.addEventListener('visits:loaded', event => {
        const badge = document.getElementById('visit-count');
        badge.textContent = event.detail.count;
        badge.hidden = false;
    });
    if (location.hash === '#appointments' || location.hash === '#visits' || location.hash === '#files' || search.get('highlight')) {
        showTab(location.hash === '#appointments' ? 'appointments' : location.hash === '#files' ? 'files' : 'visits', false);
    }

    let user;
    try {
        window.patientProfileUser = window.requireLogin();
        window.patientProfilePromise = patientId !== null && Number.isSafeInteger(patientId)
            ? window.apiFetch(`/api/patients/${patientId}/profile`)
            : Promise.resolve(null);
        const results = await Promise.all([window.patientProfileUser, window.patientProfilePromise]);
        user = results[0];
        if (patientId === null || !Number.isSafeInteger(patientId)) {
            showError('A valid patient ID is required.');
            return;
        }

        const patient = results[1].patient;
        renderAppointments(results[1].appointments || []);
        document.title = `${patient.fullName || 'Patient details'} — Dental Clinic HIS`;
        document.getElementById('patient-name').textContent = patient.fullName || 'Patient';
        document.getElementById('patient-id').textContent = `Patient ID #${patient.patientId}`;
        setField('patient-date-of-birth', formatDate(patient.dateOfBirth));
        setField('patient-gender', patient.gender);
        setField('patient-phone', patient.phone);
        setField('patient-email', patient.email);
        setField('patient-address', patient.address);
        const newVisit = document.getElementById('new-visit');
        if (WRITE_ROLES.includes(user.role)) {
            newVisit.href = `/pages/visit.html?patientId=${encodeURIComponent(patient.patientId)}`;
            newVisit.textContent = '+ Walk-in visit';
            newVisit.hidden = false;
        }
        document.getElementById('edit-patient').href =
            `/pages/register.html?id=${encodeURIComponent(patient.patientId)}&returnPage=${returnPage}`;

        if (typeof patient.photoUrl === 'string' &&
            patient.photoUrl.startsWith('/uploads/patients/')) {
            photo.src = `${patient.photoUrl}?v=${Date.now()}`;
            photo.alt = `Photo of ${patient.fullName || 'patient'}`;
            photo.addEventListener('error', () => {
                photo.hidden = true;
                photoPlaceholder.hidden = false;
            }, { once: true });
            photo.hidden = false;
            photoPlaceholder.hidden = true;
        }

        status.hidden = true;
        profileCard.hidden = false;
    } catch (error) {
        showError(error.status === 404
            ? 'This patient could not be found.'
            : error.message || 'Unable to load patient details.');
    }

    function setField(id, value) {
        document.getElementById(id).textContent = value || '—';
    }

    function renderAppointments(appointments) {
        const badge = document.getElementById('appointment-count');
        const empty = document.getElementById('patient-appointments-empty');
        const body = document.getElementById('patient-appointments');
        badge.textContent = String(appointments.length);
        badge.hidden = false;
        empty.hidden = appointments.length > 0;
        body.replaceChildren();

        appointments.forEach(appointment => {
            const row = document.createElement('tr');
            const dateCell = document.createElement('td');
            dateCell.textContent = new Date(appointment.startTime).toLocaleString();
            const doctorCell = document.createElement('td');
            doctorCell.textContent = appointment.doctorName || '—';
            const statusCell = document.createElement('td');
            statusCell.textContent = appointment.status === 'Booked' ? 'Scheduled' : appointment.status;
            const syncCell = document.createElement('td');
            syncCell.textContent = appointment.calendarSyncStatus;
            const visitCell = document.createElement('td');
            const usable = appointment.status === 'Booked' || appointment.status === 'Completed';
            if (appointment.visitId || (usable && WRITE_ROLES.includes(user?.role))) {
                const link = document.createElement('a');
                link.className = 'button button--secondary button--small';
                link.textContent = appointment.visitId ? 'Open visit' : 'Start Diagnosis';
                link.href = appointment.visitId
                    ? `/pages/visit.html?id=${appointment.visitId}`
                    : `/pages/visit.html?patientId=${appointment.patientId}&appointmentId=${appointment.appointmentId}`;
                visitCell.append(link);
            }
            row.append(dateCell, doctorCell, statusCell, syncCell, visitCell);
            body.append(row);
        });
    }

    function formatDate(value) {
        if (!value) {
            return '—';
        }

        const date = new Date(`${value}T00:00:00`);
        return Number.isNaN(date.getTime())
            ? value
            : new Intl.DateTimeFormat('en-GB', {
                day: '2-digit',
                month: 'long',
                year: 'numeric'
            }).format(date);
    }

    function showError(message) {
        status.textContent = message;
        status.classList.add('status-message--error');
    }
});
