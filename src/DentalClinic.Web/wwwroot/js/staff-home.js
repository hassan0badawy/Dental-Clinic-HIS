document.addEventListener('DOMContentLoaded', async () => {
    const $ = id => document.getElementById(id);
    const statusMsg = $('staff-home-status');
    const content = $('staff-home-content');
    const appointmentsBody = $('today-appointments-body');
    const appointmentsStatus = $('today-appointments-status');
    const appointmentsEmpty = $('today-appointments-empty');
    const appointmentsSummary = $('today-appointments-summary');

    function formatTime(value) {
        const date = new Date(value);
        return Number.isNaN(date.getTime())
            ? '—'
            : new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit' }).format(date);
    }

    function formatTodayHeading() {
        const now = new Date();
        const formatted = new Intl.DateTimeFormat('en-GB', {
            weekday: 'long',
            day: '2-digit',
            month: 'short',
            year: 'numeric'
        }).format(now);
        return `${formatted} — Today's clinic overview and front-desk shortcuts.`;
    }

    function todayBoundsUtc() {
        const now = new Date();
        const start = new Date(now.getFullYear(), now.getMonth(), now.getDate(), 0, 0, 0, 0);
        const end = new Date(now.getFullYear(), now.getMonth(), now.getDate(), 23, 59, 59, 999);
        return { from: start.toISOString(), to: end.toISOString() };
    }

    function renderAppointments(items, totalCount) {
        appointmentsBody.replaceChildren();
        const scheduledCount = items.filter(a => a.status === 'Booked').length;
        const completedCount = items.filter(a => a.status === 'Completed').length;
        const cancelledCount = items.filter(a => a.status === 'Cancelled').length;

        $('stat-today-total').textContent = String(totalCount);
        $('stat-today-scheduled').textContent = String(scheduledCount);

        appointmentsSummary.textContent = totalCount === 0
            ? 'No appointments scheduled for today.'
            : `${scheduledCount} scheduled · ${completedCount} completed · ${cancelledCount} cancelled`;

        appointmentsEmpty.hidden = items.length > 0;
        appointmentsStatus.textContent = '';

        items.forEach(appointment => {
            const row = document.createElement('tr');

            const timeCell = document.createElement('td');
            timeCell.textContent = `${formatTime(appointment.startTime)} – ${formatTime(appointment.endTime)}`;
            row.append(timeCell);

            const patientCell = document.createElement('td');
            const patientLink = document.createElement('a');
            patientLink.className = 'patient-name';
            patientLink.href = `/pages/patient-profile.html?id=${encodeURIComponent(appointment.patientId)}`;
            patientLink.textContent = appointment.patientName || `Patient #${appointment.patientId}`;
            patientCell.append(patientLink);
            row.append(patientCell);

            const doctorCell = document.createElement('td');
            doctorCell.textContent = appointment.doctorName || '—';
            row.append(doctorCell);

            const statusCell = document.createElement('td');
            const badge = document.createElement('span');
            badge.className = `status-badge status-badge--${appointment.status}`;
            badge.textContent = appointment.status === 'Booked' ? 'Scheduled' : appointment.status;
            statusCell.append(badge);
            row.append(statusCell);

            const actionsCell = document.createElement('td');
            actionsCell.className = 'row-actions';

            const manageLink = document.createElement('a');
            manageLink.className = 'button button--secondary button--small';
            const query = new URLSearchParams({
                patientId: String(appointment.patientId),
                doctorId: String(appointment.doctorId)
            });
            manageLink.href = `/pages/appointments.html?${query.toString()}`;
            manageLink.textContent = 'Manage';
            actionsCell.append(manageLink);

            if (appointment.status === 'Booked' && !appointment.visitId) {
                const cancelBtn = document.createElement('button');
                cancelBtn.type = 'button';
                cancelBtn.className = 'button button--danger button--small';
                cancelBtn.textContent = 'Cancel';
                cancelBtn.addEventListener('click', () => cancelAppointment(appointment));
                actionsCell.append(cancelBtn);
            }

            row.append(actionsCell);
            appointmentsBody.append(row);
        });
    }

    async function loadTodayAppointments() {
        appointmentsStatus.textContent = 'Loading today\'s appointments...';
        appointmentsStatus.classList.remove('status-message--error');
        const { from, to } = todayBoundsUtc();
        const query = new URLSearchParams({ from, to, page: '1', pageSize: '50' });
        const result = await window.apiFetch(`/api/appointments?${query.toString()}`);
        const items = result.items || [];
        renderAppointments(items, result.totalCount ?? items.length);
    }

    async function cancelAppointment(appointment) {
        const confirmed = await window.confirmDialog(
            `Cancel ${appointment.patientName}'s appointment with ${appointment.doctorName}? Its calendar event will also be removed.`,
            'Cancel appointment',
            'danger'
        );
        if (!confirmed) return;

        try {
            await window.apiFetch(`/api/appointments/${appointment.appointmentId}/cancel`, { method: 'POST' });
            window.showToast('Appointment cancelled.');
            await loadTodayAppointments();
        } catch (error) {
            window.showToast(error.message || 'Unable to cancel this appointment.', 'error');
        }
    }

    try {
        const user = await window.requireRole(['Staff']);
        $('staff-welcome').textContent = `Welcome, ${user.fullName || 'Staff'}`;
        $('staff-today-date').textContent = formatTodayHeading();

        statusMsg.hidden = true;
        content.hidden = false;

        const [appointmentsResult, patientsResult, doctorsResult] = await Promise.allSettled([
            loadTodayAppointments(),
            window.apiFetch('/api/patients?page=1&pageSize=1'),
            window.apiFetch('/api/doctors')
        ]);

        if (appointmentsResult.status === 'rejected') {
            appointmentsBody.replaceChildren();
            appointmentsEmpty.hidden = true;
            appointmentsStatus.textContent = appointmentsResult.reason?.message || 'Unable to load today\'s appointments.';
            appointmentsStatus.classList.add('status-message--error');
            $('stat-today-total').textContent = '—';
            $('stat-today-scheduled').textContent = '—';
        }

        if (patientsResult.status === 'fulfilled') {
            $('stat-total-patients').textContent = String(patientsResult.value.totalCount ?? 0);
        } else {
            $('stat-total-patients').textContent = '—';
        }

        if (doctorsResult.status === 'fulfilled') {
            const list = Array.isArray(doctorsResult.value) ? doctorsResult.value : [];
            $('stat-active-doctors').textContent = String(list.length);
        } else {
            $('stat-active-doctors').textContent = '—';
        }
    } catch (error) {
        if (error.status === 403 || error.status === 401) return;
        statusMsg.textContent = error.message || 'Unable to load your dashboard.';
        statusMsg.classList.add('status-message--error');
    }
});
