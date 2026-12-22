const FIXED_DURATION_MINUTES = 30;
const PAGE_SIZE = 10;

let selectedSlot = null;
let rescheduleAppointment = null;
let selectedRescheduleSlot = null;
let currentRole = null;
let currentPage = 1;
let filterDoctorId = '';
let filterPatientId = '';
let filterView = 'upcoming';
let filterDate = '';
let pendingFollowUps = [];
let loadSequence = 0;

document.addEventListener('DOMContentLoaded', async () => {
    const user = await requireRole(['Doctor', 'Staff']);
    configureSidebar(user.role);
    currentRole = user.role;

    const urlParams = new URLSearchParams(window.location.search);
    const initialDoctorId = urlParams.get('doctorId') || '';
    const initialPatientId = urlParams.get('patientId') || '';
    const initialDate = urlParams.get('date') || '';

    if (user.role === 'Doctor') {
        document.getElementById('booking-panel').hidden = true;
        document.getElementById('filter-doctor-wrap').hidden = true;
    } else {
        document.getElementById('doctor-select').addEventListener('change', loadSlots);
        document.getElementById('appointment-date').addEventListener('change', loadSlots);
        document.getElementById('book-button').addEventListener('click', bookAppointment);
        setupPatientPicker('patient-search-input', 'patient-select', 'booking-patient-results', () => {
            loadSlots();
        });
    }

    setupPatientPicker('filter-patient-search', 'filter-patient', 'filter-patient-results', selectedId => {
        filterPatientId = selectedId;
        currentPage = 1;
        loadAppointments();
    });

    await loadSelects(user.role, initialDoctorId, initialPatientId, initialDate);

    document.getElementById('filter-view').addEventListener('change', event => {
        filterView = event.target.value || 'upcoming';
        filterDate = '';
        document.getElementById('filter-date').value = '';
        currentPage = 1;
        loadAppointments();
    });
    document.getElementById('filter-date').addEventListener('change', event => {
        filterDate = event.target.value || '';
        currentPage = 1;
        loadAppointments();
    });
    document.getElementById('filter-doctor').addEventListener('change', event => {
        filterDoctorId = event.target.value;
        currentPage = 1;
        loadAppointments();
    });
    document.getElementById('clear-filters-btn').addEventListener('click', () => {
        filterDoctorId = '';
        filterPatientId = '';
        filterView = 'upcoming';
        filterDate = '';
        document.getElementById('filter-view').value = 'upcoming';
        document.getElementById('filter-date').value = '';
        document.getElementById('filter-doctor').value = '';
        document.getElementById('filter-patient').value = '';
        document.getElementById('filter-patient-search').value = '';
        currentPage = 1;
        loadAppointments();
    });

    document.getElementById('reschedule-date').addEventListener('change', loadRescheduleSlots);
    document.getElementById('close-reschedule').addEventListener('click', () => {
        document.getElementById('reschedule-dialog').close();
    });
    document.getElementById('save-reschedule').addEventListener('click', saveReschedule);

    await loadAppointments();
});

function configureSidebar(role) {
    const brandLink = document.getElementById('appointments-brand-link');
    const brandSubtitle = document.getElementById('appointments-brand-subtitle');
    if (role === 'Doctor') {
        document.querySelectorAll('[data-doctor-only-nav]').forEach(link => { link.hidden = false; });
        brandLink.href = '/pages/doctor-home.html';
        brandSubtitle.textContent = 'Doctor Workspace';
        return;
    }

    brandLink.href = '/pages/staff-home.html';
    brandSubtitle.textContent = 'Clinic Workspace';
}

function setupPatientPicker(inputId, hiddenId, resultsId, onSelected) {
    const input = document.getElementById(inputId);
    const hidden = document.getElementById(hiddenId);
    const results = document.getElementById(resultsId);
    if (!input || !hidden || !results) return;

    let timer = 0;
    let seq = 0;

    input.addEventListener('input', () => {
        const term = input.value.trim();
        if (!term) {
            const hadValue = hidden.value !== '';
            hidden.value = '';
            results.hidden = true;
            results.replaceChildren();
            if (hadValue) onSelected('');
            return;
        }
        window.clearTimeout(timer);
        timer = window.setTimeout(async () => {
            const reqId = ++seq;
            try {
                const data = await apiFetch(`/api/patients?search=${encodeURIComponent(term)}&page=1&pageSize=10`);
                if (reqId !== seq) return;
                const items = data.items || [];
                results.replaceChildren();
                if (items.length === 0) {
                    const empty = document.createElement('div');
                    empty.className = 'picker-result picker-result--empty';
                    empty.textContent = 'No matching patients';
                    results.append(empty);
                } else {
                    items.forEach(p => {
                        const btn = document.createElement('button');
                        btn.type = 'button';
                        btn.className = 'picker-result';
                        btn.textContent = `${p.fullName} (${p.phone || 'no phone'})`;
                        btn.addEventListener('click', () => {
                            hidden.value = String(p.patientId);
                            input.value = `${p.fullName} (${p.phone || ''})`;
                            results.hidden = true;
                            onSelected(String(p.patientId));
                        });
                        results.append(btn);
                    });
                }
                results.hidden = false;
            } catch {
                results.hidden = true;
            }
        }, 250);
    });

    document.addEventListener('click', event => {
        if (!input.contains(event.target) && !results.contains(event.target)) {
            results.hidden = true;
        }
    });
}

async function loadSelects(role, initialDoctorId, initialPatientId, initialDate) {
    if (initialPatientId) {
        try {
            const patient = await apiFetch(`/api/patients/${encodeURIComponent(initialPatientId)}`);
            const label = `${patient.fullName} (${patient.phone || ''})`;
            if (role === 'Staff') {
                document.getElementById('patient-select').value = String(patient.patientId);
                document.getElementById('patient-search-input').value = label;
            } else {
                document.getElementById('filter-patient').value = String(patient.patientId);
                document.getElementById('filter-patient-search').value = label;
                filterPatientId = String(patient.patientId);
            }
        } catch {
            // Ignore invalid initial patientId
        }
    }

    if (role === 'Staff') {
        const doctors = await apiFetch('/api/doctors');
        const filterDoctorSelect = document.getElementById('filter-doctor');
        const bookingDoctorSelect = document.getElementById('doctor-select');

        doctors.forEach(doctor => {
            const filterOption = document.createElement('option');
            filterOption.value = String(doctor.doctorId);
            filterOption.textContent = `${doctor.fullName} — ${doctor.specialty}`;
            filterDoctorSelect.append(filterOption);

            const bookingOption = document.createElement('option');
            bookingOption.value = String(doctor.doctorId);
            bookingOption.textContent = `${doctor.fullName} — ${doctor.specialty}`;
            bookingDoctorSelect.append(bookingOption);
        });

        if (initialDoctorId && [...bookingDoctorSelect.options].some(opt => opt.value === initialDoctorId)) {
            bookingDoctorSelect.value = initialDoctorId;
        }
        if (initialDate) {
            document.getElementById('appointment-date').value = initialDate;
        }
        if (bookingDoctorSelect.value && document.getElementById('appointment-date').value) {
            await loadSlots();
        }
    }
}

async function loadSlots() {
    selectedSlot = null;
    const doctorId = document.getElementById('doctor-select').value;
    const date = document.getElementById('appointment-date').value;
    const list = document.getElementById('slot-list');
    list.textContent = '';
    document.getElementById('book-button').disabled = true;
    if (!doctorId || !date) return;

    try {
        const slots = await getAvailableSlots(doctorId, date, FIXED_DURATION_MINUTES);
        renderSlots(slots, list, slot => {
            selectedSlot = slot;
            document.getElementById('book-button').disabled = false;
        });
    } catch (error) {
        showToast(error.message, 'error');
    }
}

async function getAvailableSlots(doctorId, date, duration) {
    const query = new URLSearchParams({ date, durationMinutes: String(duration) });
    return apiFetch(`/api/doctors/${doctorId}/availability?${query}`);
}

function renderSlots(slots, list, onSelect) {
    if (slots.length === 0) {
        const empty = document.createElement('p');
        empty.textContent = 'No available slots for this date.';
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
    const patientId = Number(document.getElementById('patient-select').value);
    if (!patientId) {
        showToast('Please search and select a patient first.', 'error');
        return;
    }
    const button = document.getElementById('book-button');
    button.disabled = true;
    button.textContent = 'Booking...';
    try {
        await apiFetch('/api/appointments', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                patientId,
                doctorId: Number(document.getElementById('doctor-select').value),
                startTime: selectedSlot.start,
                durationMinutes: FIXED_DURATION_MINUTES,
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
    list.textContent = '';
    saveButton.disabled = true;
    if (!date) return;

    try {
        const slots = await getAvailableSlots(rescheduleAppointment.doctorId, date, FIXED_DURATION_MINUTES);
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
                durationMinutes: FIXED_DURATION_MINUTES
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
    const requestId = ++loadSequence;
    const statusEl = document.getElementById('appointments-status');
    const emptyEl = document.getElementById('appointments-empty');
    const paginationEl = document.getElementById('appointments-pagination');
    const body = document.getElementById('appointments-body');

    statusEl.textContent = 'Loading appointments...';
    statusEl.classList.remove('status-message--error');
    emptyEl.hidden = true;
    paginationEl.replaceChildren();

    const query = new URLSearchParams({
        page: String(currentPage),
        pageSize: String(PAGE_SIZE)
    });
    if (filterDate) {
        query.set('date', filterDate);
    } else {
        query.set('view', filterView);
    }
    if (filterDoctorId && currentRole === 'Staff') query.set('doctorId', filterDoctorId);
    if (filterPatientId) query.set('patientId', filterPatientId);

    try {
        const requests = [apiFetch(`/api/appointments?${query.toString()}`)];
        if (currentRole === 'Staff') {
            requests.push(apiFetch('/api/follow-ups').catch(() => []));
        }
        const [data, followUps] = await Promise.all(requests);
        if (requestId !== loadSequence) return;
        pendingFollowUps = Array.isArray(followUps) ? followUps : [];

        const items = data.items || [];
        if (items.length === 0 && currentPage > 1) {
            currentPage -= 1;
            await loadAppointments();
            return;
        }

        const totalCount = data.totalCount ?? items.length;
        const totalPages = Math.max(data.totalPages ?? 1, 1);

        if (totalCount === 0) {
            statusEl.textContent = '0 appointments';
        } else {
            const start = (currentPage - 1) * PAGE_SIZE + 1;
            const end = start + items.length - 1;
            statusEl.textContent = `Showing ${start}–${end} of ${totalCount} appointment${totalCount === 1 ? '' : 's'}`;
        }

        body.replaceChildren();
        emptyEl.hidden = items.length > 0;

        items.forEach(appointment => {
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
            if (currentRole !== 'Doctor' && appointment.calendarSyncStatus === 'Failed') {
                const sync = document.createElement('div');
                sync.className = 'sync-warning';
                sync.textContent = 'Calendar sync failed';
                statusCell.append(sync);
            }
            row.append(statusCell);

            const actions = document.createElement('td');
            actions.className = 'row-actions';
            const visitLink = appointmentVisitLink(appointment, currentRole);
            if (visitLink) actions.append(visitLink);
            if (currentRole === 'Staff' && appointment.status === 'Booked' && !appointment.visitId) {
                const reschedule = document.createElement('button');
                reschedule.className = 'button button--secondary button--small';
                reschedule.type = 'button';
                reschedule.textContent = 'Reschedule';
                reschedule.addEventListener('click', () => openReschedule(appointment));
                actions.append(reschedule);

                const cancel = document.createElement('button');
                cancel.className = 'button button--danger button--small';
                cancel.type = 'button';
                cancel.textContent = 'Cancel';
                cancel.addEventListener('click', () => cancelAppointment(appointment));
                actions.append(cancel);
            }
            if (currentRole === 'Staff') {
                const matchingFollowUp = pendingFollowUps.find(
                    f => f.sourceAppointmentId === appointment.appointmentId
                );
                if (matchingFollowUp) {
                    const followUpBtn = document.createElement('a');
                    followUpBtn.className = 'button button--primary button--small';
                    followUpBtn.href = window.getFollowUpBookingUrl(matchingFollowUp);
                    followUpBtn.textContent = 'Book follow-up';
                    actions.append(followUpBtn);
                }
                if (appointment.calendarSyncStatus === 'Failed') {
                    const retry = document.createElement('button');
                    retry.className = 'button button--secondary button--small';
                    retry.type = 'button';
                    retry.textContent = 'Retry sync';
                    retry.addEventListener('click', () => retryCalendarSync(appointment.appointmentId));
                    actions.append(retry);
                }
            }
            row.append(actions);
            body.append(row);
        });

        renderPagination(totalPages);
    } catch (error) {
        if (requestId !== loadSequence) return;
        body.replaceChildren();
        emptyEl.hidden = true;
        statusEl.textContent = error.message || 'Unable to load appointments.';
        statusEl.classList.add('status-message--error');
    }
}

function renderPagination(totalPages) {
    const paginationEl = document.getElementById('appointments-pagination');
    paginationEl.replaceChildren();

    paginationEl.append(createPageButton('Previous', currentPage - 1, currentPage <= 1));

    const first = Math.max(1, currentPage - 2);
    const last = Math.min(totalPages, currentPage + 2);
    for (let number = first; number <= last; number += 1) {
        paginationEl.append(createPageButton(String(number), number, false, number === currentPage));
    }

    paginationEl.append(createPageButton('Next', currentPage + 1, currentPage >= totalPages));

    const summary = document.createElement('span');
    summary.className = 'pagination__summary';
    summary.textContent = `Page ${currentPage} of ${totalPages}`;
    paginationEl.append(summary);
}

function createPageButton(label, targetPage, disabled, isCurrent = false) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = `pagination__button${isCurrent ? ' is-current' : ''}`;
    button.textContent = label;
    button.disabled = disabled;
    if (isCurrent) button.setAttribute('aria-current', 'page');
    button.addEventListener('click', () => {
        currentPage = targetPage;
        loadAppointments();
    });
    return button;
}

// "Start Diagnosis" (scheduled visit) or "Open visit" for one appointment.
function appointmentVisitLink(appointment, role) {
    if (role !== 'Doctor') return null;
    const link = document.createElement('a');
    link.className = 'button button--primary button--small';
    if (appointment.visitId) {
        link.textContent = 'Open visit';
        link.href = `/pages/visit.html?id=${appointment.visitId}`;
        return link;
    }
    const usable = appointment.status === 'Booked' || appointment.status === 'Completed';
    if (!usable) return null;
    link.textContent = 'Start Diagnosis';
    link.href = `/pages/visit.html?patientId=${appointment.patientId}&appointmentId=${appointment.appointmentId}`;
    return link;
}
