// OWNER: P3 - doctor dashboard: stats and today's appointments

document.addEventListener('DOMContentLoaded', async () => {
    const $ = id => document.getElementById(id);
    const statusMsg = $('home-status');
    const appointmentsBody = $('home-appointments');
    const appointmentsStatus = $('home-appointments-status');
    let visits = [];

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
                day: '2-digit', month: 'short', year: 'numeric', timeZone: 'Africa/Cairo'
            }).format(date);
    }

    function formatTime(value) {
        const date = new Date(value);
        return Number.isNaN(date.getTime())
            ? '—'
            : new Intl.DateTimeFormat('en-GB', {
                hour: '2-digit',
                minute: '2-digit',
                timeZone: 'Africa/Cairo'
            }).format(date);
    }

    function getCairoDateKey(value) {
        const date = value instanceof Date ? value : new Date(value);
        if (Number.isNaN(date.getTime())) return '';
        return new Intl.DateTimeFormat('en-CA', {
            timeZone: 'Africa/Cairo',
            year: 'numeric',
            month: '2-digit',
            day: '2-digit'
        }).format(date);
    }

    function getCairoDayBoundsUtc() {
        const now = new Date();
        const cairoDateStr = getCairoDateKey(now);
        const parts = new Intl.DateTimeFormat('en-US', {
            timeZone: 'Africa/Cairo',
            timeZoneName: 'shortOffset'
        }).formatToParts(now);
        const tzPart = parts.find(p => p.type === 'timeZoneName')?.value || 'GMT+2';
        const match = tzPart.match(/GMT([+-])(\d{1,2})(?::?(\d{2}))?/);
        let offsetMinutes = 120;
        if (match) {
            const sign = match[1] === '-' ? -1 : 1;
            offsetMinutes = sign * (parseInt(match[2], 10) * 60 + parseInt(match[3] || '0', 10));
        }
        const [y, m, d] = cairoDateStr.split('-').map(Number);
        const startUtcMs = Date.UTC(y, m - 1, d, 0, 0, 0, 0) - offsetMinutes * 60000;
        const endUtcMs = startUtcMs + 24 * 60 * 60 * 1000 - 1;
        return {
            from: new Date(startUtcMs).toISOString(),
            to: new Date(endUtcMs).toISOString()
        };
    }

    function renderStats() {
        const todayKey = getCairoDateKey(new Date());
        $('stat-today').textContent = visits.filter(v => getCairoDateKey(v.visitDate) === todayKey).length;
        $('stat-completed').textContent = visits.filter(v => v.status === 'Completed').length;
    }

    async function loadPatientCount() {
        try {
            const result = await window.apiFetch('/api/patients?page=1&pageSize=1');
            $('stat-patients').textContent = result.totalCount ?? (result.items || []).length;
        } catch {
            $('stat-patients').textContent = '—';
        }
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
        const isCompleted = appointment.status === 'Completed';
        badges.append(el('span', `badge ${isCompleted ? 'badge--completed' : 'badge--inprogress'}`, appointment.status));
        top.append(identity, badges);
        item.append(top);

        const actions = el('div', 'visit-card__actions');
        const btn = el('a', 'button button--primary button--small', appointment.visitId ? 'Open visit' : 'Start Diagnosis');
        btn.href = appointment.visitId
            ? `/pages/visit.html?id=${appointment.visitId}`
            : `/pages/visit.html?patientId=${appointment.patientId}&appointmentId=${appointment.appointmentId}`;
        actions.append(btn);
        item.append(actions);
        return item;
    }

    async function loadAppointments() {
        appointmentsStatus.textContent = "Loading today's appointments...";
        appointmentsStatus.classList.remove('status-message--error');
        try {
            const { from, to } = getCairoDayBoundsUtc();
            const query = new URLSearchParams({
                from,
                to,
                page: '1',
                pageSize: '50'
            });
            const result = await window.apiFetch(`/api/appointments?${query}`);
            const items = (result.items || []).filter(a => a.status === 'Booked' || a.status === 'Completed');
            appointmentsBody.replaceChildren();
            if (items.length === 0) {
                appointmentsStatus.textContent = 'No appointments scheduled for today.';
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
        visits = (home.visits || []).filter(v => !v.supersededByVisitId);
        const name = (home.fullName || '').replace(/^Dr\.?\s*/i, '');
        $('home-title').textContent = `Welcome, Dr. ${name}`;
        if (home.specialty) $('home-subtitle').textContent = home.specialty;
        renderStats();
        await Promise.all([loadAppointments(), loadPatientCount()]);
        statusMsg.hidden = true;
        $('home-content').hidden = false;
    } catch (error) {
        if (error.status === 403) return;
        statusMsg.textContent = error.message || 'Unable to load your dashboard.';
        statusMsg.classList.add('status-message--error');
    }
});
