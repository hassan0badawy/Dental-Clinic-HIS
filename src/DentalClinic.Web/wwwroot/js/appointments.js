let selectedSlot = null;
let rescheduleAppointment = null;
let selectedRescheduleSlot = null;
let currentRole = null;

document.addEventListener('DOMContentLoaded', async () => {
    const user = await requireRole(['Admin', 'Doctor', 'Staff']);
    configureSidebar(user.role);
    currentRole = user.role;
    {
        await loadSelects();
        if (user.role === 'Doctor') {
            // a doctor books on their own calendar only (the server enforces this too)
            const select = document.getElementById('doctor-select');
            try {
                select.value = (await apiFetch('/api/visits/my-doctor')).doctorId;
                select.disabled = true;
            } catch (error) {
                document.getElementById('booking-panel').hidden = true;
            }
        }
        document.getElementById('doctor-select').addEventListener('change', loadSlots);
        document.getElementById('appointment-date').addEventListener('change', loadSlots);
        document.getElementById('duration-select').addEventListener('change', loadSlots);
        document.getElementById('book-button').addEventListener('click', bookAppointment);
    }

    document.getElementById('reschedule-date').addEventListener('change', loadRescheduleSlots);
    document.getElementById('reschedule-duration').addEventListener('change', loadRescheduleSlots);
    document.getElementById('close-reschedule').addEventListener('click', () => {
        document.getElementById('reschedule-dialog').close();
    });
    document.getElementById('save-reschedule').addEventListener('click', saveReschedule);
    await loadAppointments();
});

function configureSidebar(role) {
    if (role === 'Admin') {
        document.querySelectorAll('[data-admin-nav]').forEach(link => { link.hidden = false; });
        document.querySelectorAll('[data-staff-only-nav], [data-doctor-only-nav]').forEach(link => { link.hidden = true; });
        document.getElementById('appointments-brand-link').href = '/pages/admin.html';
        document.getElementById('appointments-brand-subtitle').textContent = 'Admin Portal';
        return;
    }

    if (role === 'Doctor') {
        document.querySelectorAll('[data-doctor-only-nav]').forEach(link => { link.hidden = false; });
        document.getElementById('appointments-brand-link').href = '/pages/doctor-home.html';
        document.getElementById('appointments-brand-subtitle').textContent = 'Doctor Workspace';
    }
}

async function loadSelects() {
    const [patients, doctors] = await Promise.all([
        apiFetch('/api/patients?pageSize=50'),
        apiFetch('/api/doctors')
    ]);
    // the list is paged: load the remaining pages so every patient can be booked
    for (let page = 2; page <= (patients.totalPages || 1); page++) {
        patients.items.push(...(await apiFetch(`/api/patients?pageSize=50&page=${page}`)).items);
    }

    const patientSelect = document.getElementById('patient-select');
    patients.items.forEach(patient => {
        const option = document.createElement('option');
        option.value = patient.patientId;
        option.textContent = patient.fullName;
        patientSelect.append(option);
    });

    const doctorSelect = document.getElementById('doctor-select');
    doctors.forEach(doctor => {
        const option = document.createElement('option');
        option.value = doctor.doctorId;
        option.textContent = `${doctor.fullName} — ${doctor.specialty}`;
        doctorSelect.append(option);
    });
}

async function loadSlots() {
    selectedSlot = null;
    const doctorId = document.getElementById('doctor-select').value;
    const date = document.getElementById('appointment-date').value;
    const duration = document.getElementById('duration-select').value;
    const list = document.getElementById('slot-list');
    list.textContent = '';
    document.getElementById('book-button').disabled = true;
    if (!doctorId || !date) return;

    try {
        const slots = await getAvailableSlots(doctorId, date, duration);
        renderSlots(slots, list, slot => {
            selectedSlot = slot;
            document.getElementById('book-button').disabled = false;
        });
    } catch (error) {
        showToast(error.message, 'error');
    }
}

async function getAvailableSlots(doctorId, date, duration) {
    const query = new URLSearchParams({ date, durationMinutes: duration });
    return apiFetch(`/api/doctors/${doctorId}/availability?${query}`);
}

function renderSlots(slots, list, onSelect) {
    if (slots.length === 0) {
        const empty = document.createElement('p');
        empty.textContent = 'No available slots for this date and duration.';
        list.append(empty);
        return;
    }

    slots.forEach(slot => {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'slot-button';
        button.textContent = new Date(slot.start).toLocaleTimeString([], {
            hour: '2-digit',
            minute: '2-digit'
        });
        button.addEventListener('click', () => {
            list.querySelectorAll('button').forEach(item => item.classList.remove('is-selected'));
            button.classList.add('is-selected');
            onSelect(slot);
        });
        list.append(button);
    });
}

async function bookAppointment() {
    if (!selectedSlot) return;
    const button = document.getElementById('book-button');
    button.disabled = true;
    button.textContent = 'Booking...';
    try {
        await apiFetch('/api/appointments', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                patientId: Number(document.getElementById('patient-select').value),
                doctorId: Number(document.getElementById('doctor-select').value),
                startTime: selectedSlot.start,
                durationMinutes: Number(document.getElementById('duration-select').value),
                notes: document.getElementById('appointment-notes').value
            })
        });
        showToast('Appointment booked.');
        await loadSlots();
        await loadAppointments();
    } catch (error) {
        showToast(error.message, 'error');
        button.disabled = false;
    } finally {
        button.textContent = 'Book appointment';
    }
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
    const saveButton = document.getElementById('save-reschedule');
    const list = document.getElementById('reschedule-slots');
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
        showToast(error.message, 'error');
    }
}

async function saveReschedule() {
    if (!rescheduleAppointment || !selectedRescheduleSlot) return;
    try {
        await apiFetch(`/api/appointments/${rescheduleAppointment.appointmentId}/reschedule`, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                startTime: selectedRescheduleSlot.start,
                durationMinutes: Number(document.getElementById('reschedule-duration').value)
            })
        });
        document.getElementById('reschedule-dialog').close();
        showToast('Appointment rescheduled.');
        rescheduleAppointment = null;
        await loadAppointments();
    } catch (error) {
        showToast(error.message, 'error');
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

async function cancelAppointment(appointment) {
    if (!await confirmDialog('Cancel this appointment? Its calendar event will also be removed.', 'Cancel appointment', 'danger')) {
        return;
    }
    try {
        await apiFetch(`/api/appointments/${appointment.appointmentId}/cancel`, { method: 'POST' });
        showToast('Appointment cancelled.');
        await loadAppointments();
    } catch (error) {
        showToast(error.message, 'error');
    }
}

async function retryCalendarSync(appointmentId) {
    try {
        await apiFetch(`/api/appointments/${appointmentId}/resync`, { method: 'POST' });
        showToast('Calendar synchronization retried.');
        await loadAppointments();
    } catch (error) {
        showToast(error.message, 'error');
    }
}

async function loadAppointments() {
    const data = await apiFetch('/api/appointments?pageSize=50');
    const body = document.getElementById('appointments-body');
    body.textContent = '';

    data.items.forEach(appointment => {
        const row = document.createElement('tr');
        [appointment.patientName, appointment.doctorName, new Date(appointment.startTime).toLocaleString()]
            .forEach(value => {
                const cell = document.createElement('td');
                cell.textContent = value;
                row.append(cell);
            });

        const statusCell = document.createElement('td');
        const status = document.createElement('span');
        status.className = `status-badge status-badge--${appointment.status}`;
        status.textContent = appointment.status === 'Booked' ? 'Scheduled' : appointment.status;
        statusCell.append(status);
        const sync = document.createElement('div');
        sync.className = appointment.calendarSyncStatus === 'Failed' ? 'sync-warning' : 'muted';
        sync.textContent = { Synced: 'Calendar: synced', NotSynced: 'Calendar: not synced', Failed: 'Calendar sync failed' }
            [appointment.calendarSyncStatus] || appointment.calendarSyncStatus;
        statusCell.append(sync);
        row.append(statusCell);

        const actions = document.createElement('td');
        const visitLink = appointmentVisitLink(appointment, currentRole);
        if (visitLink) actions.append(visitLink);
        if (appointment.status === 'Booked' && !appointment.visitId) {
            const reschedule = document.createElement('button');
            reschedule.className = 'button button--secondary';
            reschedule.type = 'button';
            reschedule.textContent = 'Reschedule';
            reschedule.addEventListener('click', () => openReschedule(appointment));
            actions.append(reschedule);

            const cancel = document.createElement('button');
            cancel.className = 'button button--secondary';
            cancel.type = 'button';
            cancel.textContent = 'Cancel';
            cancel.addEventListener('click', () => cancelAppointment(appointment));
            actions.append(cancel);
        }
        if (appointment.calendarSyncStatus === 'Failed') {
            const retry = document.createElement('button');
            retry.className = 'button button--secondary';
            retry.type = 'button';
            retry.textContent = 'Retry sync';
            retry.addEventListener('click', () => retryCalendarSync(appointment.appointmentId));
            actions.append(retry);
        }
        row.append(actions);
        body.append(row);
    });
}

// "Start visit" (Scheduled visit) or "Open visit" for one appointment.
function appointmentVisitLink(appointment, role) {
    const link = document.createElement('a');
    link.className = 'button button--primary';
    if (appointment.visitId) {
        link.textContent = 'Open visit';
        link.href = `/pages/visit.html?id=${appointment.visitId}`;
        return link;
    }
    const usable = appointment.status === 'Booked' || appointment.status === 'Completed';
    if (!usable || (role !== 'Admin' && role !== 'Doctor')) return null;
    link.textContent = 'Start visit';
    link.href = `/pages/visit.html?patientId=${appointment.patientId}&appointmentId=${appointment.appointmentId}`;
    return link;
}
