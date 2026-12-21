// OWNER: P3 - doctor dashboard: stats, quick patient search, and the doctor's visits

document.addEventListener('DOMContentLoaded', async () => {
    const TYPE_LABELS = { Consultation: 'Consultation', Treatment: 'Treatment', FollowUp: 'Follow-up' };
    const STATUS_LABELS = { InProgress: 'In progress', Completed: 'Completed', Cancelled: 'Cancelled' };

    const $ = id => document.getElementById(id);
    const statusMsg = $('home-status');
    const visitsBody = $('home-visits');
    const appointmentsBody = $('home-appointments');
    const appointmentsStatus = $('home-appointments-status');
    const patientsBody = $('home-patients-body');
    const patientsStatus = $('home-patients-status');
    let visits = [];
    let searchTimer = 0;
    let patientRequest = 0;

    function el(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = text;
        return node;
    }

    function formatTimestampDate(value) {
        const date = new Date(value);
        return Number.isNaN(date.getTime())
            ? '—'
            : new Intl.DateTimeFormat('en-GB', {
                day: '2-digit', month: 'short', year: 'numeric'
            }).format(date);
    }

    function formatTime(value) {
        const date = new Date(value);
        return Number.isNaN(date.getTime())
            ? '—'
            : new Intl.DateTimeFormat('en-GB', {
                hour: '2-digit',
                minute: '2-digit'
            }).format(date);
    }

    function formatDate(value) {
        if (!value) return '—';
        const date = new Date(`${value}T00:00:00`);
        return Number.isNaN(date.getTime())
            ? value
            : new Intl.DateTimeFormat('en-GB', { day: '2-digit', month: 'short', year: 'numeric' }).format(date);
    }

    function isToday(value) {
        const d = new Date(value);
        const now = new Date();
        return d.getFullYear() === now.getFullYear() && d.getMonth() === now.getMonth() && d.getDate() === now.getDate();
    }

    function renderStats() {
        $('stat-today').textContent = visits.filter(v => isToday(v.visitDate)).length;
        $('stat-progress').textContent = visits.filter(v => v.status === 'InProgress').length;
        $('stat-completed').textContent = visits.filter(v => v.status === 'Completed').length;
    }

    // ---------- patients (quick access) ----------
    async function loadPatients() {
        const requestId = ++patientRequest;
        patientsStatus.textContent = 'Loading patients...';
        patientsStatus.classList.remove('status-message--error');
        try {
            const query = new URLSearchParams({ page: '1', pageSize: '8' });
            const term = $('home-patient-search').value.trim();
            if (term) query.set('search', term);
            const result = await window.apiFetch(`/api/patients?${query}`);
            if (requestId !== patientRequest) return;
            if (!term) $('stat-patients').textContent = result.totalCount ?? (result.items || []).length;
            renderPatients(result.items || []);
            patientsStatus.textContent = (result.items || []).length === 0 ? 'No patients found.' : '';
        } catch (error) {
            if (requestId !== patientRequest) return;
            patientsBody.replaceChildren();
            patientsStatus.textContent = error.message || 'Unable to load patients.';
            patientsStatus.classList.add('status-message--error');
        }
    }

    function renderPatients(patients) {
        patientsBody.replaceChildren();
        patients.forEach(patient => {
            const row = document.createElement('tr');
            [String(patient.patientId), patient.fullName, formatDate(patient.dateOfBirth), patient.email || patient.phone || '—']
                .forEach(text => row.append(el('td', null, text)));

            const actions = el('td', 'row-actions');
            const profile = el('a', 'button button--small button--primary', 'Profile');
            profile.href = `/pages/patient-profile.html?id=${patient.patientId}`;
            const newVisit = el('a', 'button button--small button--secondary', 'New visit');
            newVisit.href = `/pages/visit.html?patientId=${patient.patientId}`;
            actions.append(profile, newVisit);
            row.append(actions);
            patientsBody.append(row);
        });
    }

    // ---------- visits ----------
    function renderVisit(visit) {
        const status = String(visit.status || '');
        const item = el('li', `visit-card visit-card--${status.toLowerCase()}`);

        const top = el('div', 'visit-card__top');
        const left = el('div');
        const patient = el('a', 'visit-card__patient', visit.patientName || `Patient #${visit.patientId}`);
        patient.href = `/pages/patient-profile.html?id=${visit.patientId}#visits`;
        const dateTime = el('div', 'visit-card__datetime');
        dateTime.append(
            el('span', 'visit-card__date', formatTimestampDate(visit.visitDate)),
            el('span', 'visit-card__time', formatTime(visit.visitDate)));
        left.append(dateTime, patient);

        const badges = el('div', 'visit-card__badges');
        badges.append(
            el('span', 'badge badge--type', visit.visitSource === 'Scheduled' ? 'Scheduled' : 'Walk-in'),
                el('span', 'badge badge--type', TYPE_LABELS[visit.visitType] || visit.visitType),
            el('span', `badge badge--${status.toLowerCase()}`, STATUS_LABELS[status] || status));
        if (visit.version > 1) badges.append(el('span', 'badge badge--amended', `Amended · v${visit.version}`));
        top.append(left, badges);
        item.append(top);

        const details = el('dl');
        const addDetail = (label, value) => {
            if (!value) return;
            const wrap = el('div');
            wrap.append(el('dt', null, label), el('dd', null, value));
            details.append(wrap);
        };
        addDetail('Diagnosis', visit.diagnosis);
        if (visit.procedureCount) addDetail('Procedures', String(visit.procedureCount));
        if (visit.followUpDate) addDetail('Follow-up', formatDate(visit.followUpDate));
        if (details.children.length) item.append(details);

        const actions = el('div', 'visit-card__actions');
        const open = el('a', 'button button--secondary button--small', status === 'InProgress' ? 'Edit visit' : 'View visit');
        open.href = `/pages/visit.html?id=${visit.visitId}`;
        const profile = el('a', 'button button--secondary button--small', 'Patient profile');
        profile.href = `/pages/patient-profile.html?id=${visit.patientId}#visits`;
        actions.append(open, profile);
        item.append(actions);
        return item;
    }

    function renderVisitList() {
        const shown = visits.slice(0, 5);
        if (shown.length === 0) {
            const empty = el('div', 'empty-state');
            empty.append(
                el('h3', null, 'No visits yet'),
                el('p', null, 'Pick a patient above and press "New visit" to start one.'));
            visitsBody.replaceChildren(empty);
            return;
        }
        const list = el('ul', 'visit-list');
        shown.forEach(v => list.append(renderVisit(v)));
        visitsBody.replaceChildren(list);
    }

    function renderAppointment(appointment) {
        const item = el('li', 'visit-card appointment-card');
        const top = el('div', 'visit-card__top');
        const identity = el('div', 'visit-card__identity');
        const patient = el('a', 'visit-card__patient', appointment.patientName || `Patient #${appointment.patientId}`);
        patient.href = `/pages/patient-profile.html?id=${appointment.patientId}#appointments`;

        const dateTime = el('div', 'appointment-card__datetime');
        dateTime.append(
            el('div', null, `Date: ${formatTimestampDate(appointment.startTime)}`),
            el('div', null, `Time: ${formatTime(appointment.startTime)} – ${formatTime(appointment.endTime)}`));
        identity.append(patient, dateTime);

        const badges = el('div', 'visit-card__badges');
        badges.append(el('span', 'badge badge--inprogress', 'Booked'));
        if (appointment.calendarSyncStatus === 'Failed') {
            badges.append(el('span', 'badge badge--cancelled', 'Calendar sync failed'));
        }
        top.append(identity, badges);
        item.append(top);

        const actions = el('div', 'visit-card__actions');
        const profile = el('a', 'button button--secondary button--small', 'Patient profile');
        profile.href = `/pages/patient-profile.html?id=${appointment.patientId}#appointments`;
        const manage = el('a', 'button button--secondary button--small', 'Reschedule or cancel');
        manage.href = '/pages/appointments.html';
        actions.append(profile, manage);
        item.append(actions);
        return item;
    }

    async function loadAppointments() {
        appointmentsStatus.textContent = 'Loading upcoming appointments...';
        appointmentsStatus.classList.remove('status-message--error');
        try {
            const query = new URLSearchParams({
                from: new Date().toISOString(),
                status: 'Booked',
                page: '1',
                pageSize: '5'
            });
            const result = await window.apiFetch(`/api/appointments?${query}`);
            const items = result.items || [];
            appointmentsBody.replaceChildren();
            if (items.length === 0) {
                appointmentsStatus.textContent = 'No upcoming appointments.';
                return;
            }

            appointmentsStatus.textContent = '';
            const list = el('ul', 'visit-list');
            items.forEach(appointment => list.append(renderAppointment(appointment)));
            appointmentsBody.append(list);
        } catch (error) {
            appointmentsBody.replaceChildren();
            appointmentsStatus.textContent = error.message || 'Unable to load appointments.';
            appointmentsStatus.classList.add('status-message--error');
        }
    }

    try {
        await window.requireRole(['Doctor']);
        const home = await window.apiFetch('/api/visits/mine');
        visits = (home.visits || []).filter(v => !v.supersededByVisitId);   // replaced versions stay in the patient history only
        const name = (home.fullName || '').replace(/^Dr\.?\s*/i, '');
        $('home-title').textContent = `Welcome, Dr. ${name}`;
        if (home.specialty) $('home-subtitle').textContent = home.specialty;
        renderStats();
        renderVisitList();
        await loadAppointments();
        $('home-patient-search').addEventListener('input', () => {
            window.clearTimeout(searchTimer);
            searchTimer = window.setTimeout(loadPatients, 300);
        });
        statusMsg.hidden = true;
        $('home-content').hidden = false;
        await loadPatients();
    } catch (error) {
        if (error.status === 403) return; // requireRole is redirecting
        statusMsg.textContent = error.message || 'Unable to load your dashboard.';
        statusMsg.classList.add('status-message--error');
    }
});
