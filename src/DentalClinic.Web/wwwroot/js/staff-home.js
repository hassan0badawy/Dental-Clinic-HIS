document.addEventListener('DOMContentLoaded', async () => {
    const FIXED_DURATION_MINUTES = 30;
    const $ = id => document.getElementById(id);
    const statusMsg = $('staff-home-status');
    const content = $('staff-home-content');
    const appointmentsBody = $('today-appointments-body');
    const appointmentsStatus = $('today-appointments-status');
    const appointmentsEmpty = $('today-appointments-empty');
    const appointmentsSummary = $('today-appointments-summary');
    const followUpsBody = $('followups-body');
    const followUpsStatus = $('followups-status');
    const followUpsEmpty = $('followups-empty');
    const followUpsSummary = $('followups-summary');

    let pendingFollowUps = [];
    let rescheduleTarget = null;
    let selectedRescheduleSlot = null;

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

    function formatDate(value) {
        if (!value) return '—';
        const date = new Date(`${value}T00:00:00`);
        return Number.isNaN(date.getTime())
            ? value
            : new Intl.DateTimeFormat('en-GB', { day: '2-digit', month: 'short', year: 'numeric' }).format(date);
    }

    function formatTodayHeading() {
        const now = new Date();
        const formatted = new Intl.DateTimeFormat('en-GB', {
            weekday: 'long',
            day: '2-digit',
            month: 'short',
            year: 'numeric',
            timeZone: 'Africa/Cairo'
        }).format(now);
        return `${formatted} — Today's clinic overview.`;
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

    function renderFollowUps(items) {
        followUpsBody.replaceChildren();
        const todayKey = window.getCairoTodayKey();
        followUpsSummary.textContent = items.length === 0
            ? 'No pending follow-ups to book.'
            : `${items.length} pending follow-up${items.length === 1 ? '' : 's'}.`;
        followUpsEmpty.hidden = items.length > 0;
        followUpsStatus.textContent = '';

        items.forEach(item => {
            const isOverdue = item.followUpDate < todayKey;
            const row = document.createElement('tr');
            if (isOverdue) {
                row.classList.add('is-overdue');
                row.style.backgroundColor = '#fff4f2';
            }

            const dateCell = document.createElement('td');
            dateCell.textContent = formatDate(item.followUpDate);
            if (isOverdue) {
                const badge = document.createElement('span');
                badge.className = 'badge badge--cancelled';
                badge.style.marginLeft = '8px';
                badge.textContent = 'Overdue';
                dateCell.append(badge);
            }
            row.append(dateCell);

            const patientCell = document.createElement('td');
            const patientLink = document.createElement('a');
            patientLink.className = 'patient-name';
            patientLink.href = `/pages/patient-profile.html?id=${encodeURIComponent(item.patientId)}`;
            patientLink.textContent = item.patientName || `Patient #${item.patientId}`;
            patientCell.append(patientLink);
            row.append(patientCell);

            const phoneCell = document.createElement('td');
            phoneCell.textContent = item.patientPhone || '—';
            row.append(phoneCell);

            const doctorCell = document.createElement('td');
            doctorCell.textContent = item.doctorName || '—';
            row.append(doctorCell);

            const notesCell = document.createElement('td');
            notesCell.textContent = item.followUpNotes || '—';
            row.append(notesCell);

            const actionsCell = document.createElement('td');
            actionsCell.className = 'row-actions';
            const bookBtn = document.createElement('a');
            bookBtn.className = 'button button--primary button--small';
            bookBtn.href = window.getFollowUpBookingUrl(item);
            bookBtn.textContent = 'Book follow-up';
            actionsCell.append(bookBtn);
            row.append(actionsCell);

            followUpsBody.append(row);
        });
    }

    function renderAppointments(items, totalCount) {
        appointmentsBody.replaceChildren();
        const scheduledCount = items.filter(a => a.status === 'Booked').length;
        const completedCount = items.filter(a => a.status === 'Completed').length;
        const cancelledCount = items.filter(a => a.status === 'Cancelled').length;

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

            if (appointment.status === 'Booked' && !appointment.visitId) {
                const rescheduleBtn = document.createElement('button');
                rescheduleBtn.type = 'button';
                rescheduleBtn.className = 'button button--secondary button--small';
                rescheduleBtn.textContent = 'Reschedule';
                rescheduleBtn.addEventListener('click', () => openReschedule(appointment));
                actionsCell.append(rescheduleBtn);

                const cancelBtn = document.createElement('button');
                cancelBtn.type = 'button';
                cancelBtn.className = 'button button--danger button--small';
                cancelBtn.textContent = 'Cancel';
                cancelBtn.addEventListener('click', () => cancelAppointment(appointment));
                actionsCell.append(cancelBtn);
            }

            const matchingFollowUp = pendingFollowUps.find(
                f => f.sourceAppointmentId === appointment.appointmentId
            );
            if (matchingFollowUp) {
                const followUpBtn = document.createElement('a');
                followUpBtn.className = 'button button--primary button--small';
                followUpBtn.href = window.getFollowUpBookingUrl(matchingFollowUp);
                followUpBtn.textContent = 'Book follow-up';
                actionsCell.append(followUpBtn);
            }

            row.append(actionsCell);
            appointmentsBody.append(row);
        });
    }

    async function loadFollowUps() {
        followUpsStatus.textContent = 'Loading follow-ups...';
        followUpsStatus.classList.remove('status-message--error');
        const items = await window.apiFetch('/api/follow-ups');
        pendingFollowUps = Array.isArray(items) ? items : [];
        renderFollowUps(pendingFollowUps);
    }

    async function loadTodayAppointments() {
        appointmentsStatus.textContent = 'Loading today\'s appointments...';
        appointmentsStatus.classList.remove('status-message--error');
        const today = window.getCairoTodayKey();
        const query = new URLSearchParams({ date: today, page: '1', pageSize: '50' });
        const result = await window.apiFetch(`/api/appointments?${query.toString()}`);
        const items = result.items || [];
        renderAppointments(items, result.totalCount ?? items.length);
    }

    async function openReschedule(appointment) {
        rescheduleTarget = appointment;
        selectedRescheduleSlot = null;
        $('reschedule-date').value = getCairoDateKey(appointment.startTime);
        $('save-reschedule').disabled = true;
        $('reschedule-dialog').showModal();
        await loadRescheduleSlots();
    }

    async function loadRescheduleSlots() {
        if (!rescheduleTarget) return;
        selectedRescheduleSlot = null;
        const saveButton = $('save-reschedule');
        const list = $('reschedule-slots');
        const date = $('reschedule-date').value;
        list.textContent = '';
        saveButton.disabled = true;
        if (!date) return;

        try {
            const slots = await window.apiFetch(
                `/api/doctors/${rescheduleTarget.doctorId}/availability?date=${encodeURIComponent(date)}&durationMinutes=${FIXED_DURATION_MINUTES}`
            );
            if (!slots || slots.length === 0) {
                list.textContent = 'No available slots on this date.';
                return;
            }
            slots.forEach(slot => {
                const button = document.createElement('button');
                button.type = 'button';
                button.className = 'slot-button';
                button.textContent = `${formatTime(slot.start)} – ${formatTime(slot.end)}`;
                button.addEventListener('click', () => {
                    list.querySelectorAll('.slot-button').forEach(b => b.classList.remove('is-selected'));
                    button.classList.add('is-selected');
                    selectedRescheduleSlot = slot;
                    saveButton.disabled = false;
                });
                list.append(button);
            });
        } catch (error) {
            window.showToast(error.message || 'Unable to load available slots.', 'error');
        }
    }

    async function saveReschedule() {
        if (!rescheduleTarget || !selectedRescheduleSlot) return;
        try {
            await window.apiFetch(`/api/appointments/${rescheduleTarget.appointmentId}/reschedule`, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    startTime: selectedRescheduleSlot.start,
                    durationMinutes: FIXED_DURATION_MINUTES
                })
            });
            $('reschedule-dialog').close();
            window.showToast('Appointment rescheduled.');
            rescheduleTarget = null;
            await loadTodayAppointments();
        } catch (error) {
            window.showToast(error.message || 'Unable to reschedule appointment.', 'error');
        }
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

    $('reschedule-date').addEventListener('change', loadRescheduleSlots);
    $('close-reschedule').addEventListener('click', () => $('reschedule-dialog').close());
    $('save-reschedule').addEventListener('click', saveReschedule);

    try {
        const user = await window.requireRole(['Staff']);
        $('staff-welcome').textContent = `Welcome, ${user.fullName || 'Staff'}`;
        $('staff-today-date').textContent = formatTodayHeading();

        statusMsg.hidden = true;
        content.hidden = false;

        try {
            await loadFollowUps();
        } catch (err) {
            followUpsBody.replaceChildren();
            followUpsEmpty.hidden = true;
            followUpsStatus.textContent = err?.message || 'Unable to load pending follow-ups.';
            followUpsStatus.classList.add('status-message--error');
        }

        try {
            await loadTodayAppointments();
        } catch (err) {
            appointmentsBody.replaceChildren();
            appointmentsEmpty.hidden = true;
            appointmentsStatus.textContent = err?.message || 'Unable to load today\'s appointments.';
            appointmentsStatus.classList.add('status-message--error');
        }
    } catch (error) {
        if (error.status === 403 || error.status === 401) return;
        statusMsg.textContent = error.message || 'Unable to load your dashboard.';
        statusMsg.classList.add('status-message--error');
    }
});
