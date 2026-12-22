// OWNER: P3 - (Phase 2) visit form: create (?patientId=&appointmentId=) / edit or view (?id=)

document.addEventListener('DOMContentLoaded', async () => {
    const WRITE_ROLES = ['Admin', 'Doctor'];
    const params = new URLSearchParams(window.location.search);
    const visitId = toId(params.get('id'));
    let patientId = toId(params.get('patientId'));
    const appointmentId = toId(params.get('appointmentId'));
    const amendId = visitId ? null : toId(params.get('amendId'));   // ?amendId= -> create a new version of that visit

    const $ = id => document.getElementById(id);
    const statusMsg = $('visit-status-msg');
    const panel = $('visit-panel');
    const form = $('visit-form');
    const formMessage = $('form-message');
    const rows = $('procedure-rows');
    let readOnly = false;
    const amending = amendId !== null;

    function toId(raw) {
        return /^[1-9]\d*$/.test(raw || '') ? Number(raw) : null;
    }

    function showError(message) {
        statusMsg.textContent = message;
        statusMsg.classList.add('status-message--error');
        statusMsg.hidden = false;
    }

    function toLocalInput(date) {
        const pad = n => String(n).padStart(2, '0');
        return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
    }

    // ---------- procedures rows ----------
    function addRow(procedure = {}) {
        const row = document.createElement('div');
        row.className = 'procedure-row';

        const name = document.createElement('input');
        name.type = 'text'; name.maxLength = 100; name.placeholder = 'Procedure (e.g. Filling)';
        name.setAttribute('aria-label', 'Procedure name'); name.dataset.field = 'name';
        name.value = procedure.name || '';

        const tooth = document.createElement('input');
        tooth.type = 'number'; tooth.min = 1; tooth.max = 85; tooth.placeholder = 'Tooth #';
        tooth.setAttribute('aria-label', 'Tooth number'); tooth.dataset.field = 'toothNumber';
        tooth.value = procedure.toothNumber ?? '';

        const notes = document.createElement('input');
        notes.type = 'text'; notes.maxLength = 500; notes.placeholder = 'Notes (optional)';
        notes.setAttribute('aria-label', 'Procedure notes'); notes.dataset.field = 'notes';
        notes.value = procedure.notes || '';

        const remove = document.createElement('button');
        remove.type = 'button'; remove.className = 'button button--secondary button--small';
        remove.textContent = 'Remove';
        remove.addEventListener('click', () => row.remove());

        row.append(name, tooth, notes, remove);
        rows.append(row);
    }

    function collectProcedures() {
        return [...rows.querySelectorAll('.procedure-row')].map(row => {
            const get = field => row.querySelector(`[data-field="${field}"]`).value.trim();
            return {
                name: get('name'),
                toothNumber: get('toothNumber') === '' ? null : Number(get('toothNumber')),
                notes: get('notes') || null
            };
        });
    }

    $('add-procedure').addEventListener('click', () => addRow());

    // ---------- start ----------
    let user;
    try {
        user = await window.requireRole(['Admin', 'Doctor']);
    } catch {
        return;
    }
    const canWrite = WRITE_ROLES.includes(user.role);
    const isDoctor = user.role === 'Doctor';

    // A doctor records visits under their own name only; an admin can choose any doctor.
    let myDoctorId = null;
    if (isDoctor) {
        try {
            myDoctorId = (await window.apiFetch('/api/visits/my-doctor')).doctorId;
        } catch {
            myDoctorId = null;
        }
    }

    try {
        let visit = null;
        let source = null;   // the completed/cancelled visit that is being amended
        if (visitId) {
            visit = await window.apiFetch(`/api/visits/${visitId}`);
            patientId = visit.patientId;
        } else if (amendId) {
            source = await window.apiFetch(`/api/visits/${amendId}`);
            patientId = source.patientId;
        }
        // Scheduled visit: the appointment decides the patient and the doctor (no manual typing)
        let appointment = null;
        if (!visitId && !amendId && appointmentId) {
            appointment = await window.apiFetch(`/api/appointments/${appointmentId}`);
            if (appointment.visitId) {
                window.location.replace(`/pages/visit.html?id=${appointment.visitId}`);
                return;
            }
            if (appointment.status === 'Cancelled' || appointment.status === 'NoShow') {
                showError('A visit cannot be created from a cancelled or no-show appointment.');
                return;
            }
            patientId = appointment.patientId;
        }
        if (!patientId) {
            showError('A valid patient or visit is required.');
            return;
        }
        if (!visit && !canWrite) {
            showError('You do not have permission to create visits.');
            return;
        }

        const patient = await window.apiFetch(`/api/patients/${patientId}`);
        const backUrl = `/pages/patient-profile.html?id=${patientId}#visits`;
        $('back-link').href = backUrl;
        $('cancel-link').href = backUrl;
        $('visit-subtitle').textContent = `Patient: ${patient.fullName} (#${patient.patientId})`;

        const subject = visit || source;
        await loadDoctors(subject ? subject.doctorId : appointment ? appointment.doctorId : myDoctorId);

        // Admin can edit/amend any visit; a doctor only their own
        const ownsSubject = !subject
            ? canWrite
            : user.role === 'Admin' || (isDoctor && myDoctorId !== null && subject.doctorId === myDoctorId);
        if (isDoctor && myDoctorId !== null && ownsSubject) {
            // locked to the signed-in doctor (the server enforces this too)
            $('doctor').disabled = true;
            $('doctor-hint').textContent = 'Visits are recorded under your name.';
            $('doctor-hint').hidden = false;
        }

        if (subject?.appointmentId || appointment) {
            $('doctor').disabled = true;
            $('doctor-hint').textContent = 'Set by the appointment.';
            $('doctor-hint').hidden = false;
        }
        const visitSource = subject ? subject.visitSource : appointment ? 'Scheduled' : 'WalkIn';
        const sourceBadge = document.createElement('span');
        sourceBadge.className = 'badge badge--type';
        sourceBadge.textContent = visitSource === 'Scheduled' ? 'Scheduled' : 'Walk-in';

        if (source) {
            if (!ownsSubject) {
                showError('Only the treating doctor can amend this visit.');
                return;
            }
            if (source.status === 'InProgress') {
                showError('This visit is still in progress. Edit it directly instead of amending it.');
                return;
            }
            if (source.supersededByVisitId) {
                showError(`This visit was already amended (newer version: visit #${source.supersededByVisitId}). Amend the latest version instead.`);
                return;
            }
        }

        // values shown in the form: the visit itself, or (when amending) a copy of the visit being amended
        const base = visit || source;
        if (base) {
            $('visit-type').value = base.visitType;
            $('visit-date').value = toLocalInput(new Date(base.visitDate));
            $('diagnosis').value = base.diagnosis || '';
            $('clinical-notes').value = base.clinicalNotes || '';
            $('follow-up-date').value = base.followUpDate || '';
            $('follow-up-notes').value = base.followUpNotes || '';
            (base.procedures || []).forEach(addRow);
            if (base.appointmentId) {
                $('appointment-field').hidden = false;
                $('appointment-id').value = `#${base.appointmentId}`;
            }
        }

        if (visit) {
            $('visit-title').textContent = visit.version > 1 ? `Visit #${visit.visitId} · version ${visit.version}` : `Visit #${visit.visitId}`;
            const badges = $('visit-badges');
            const status = String(visit.status);
            const badge = document.createElement('span');
            badge.className = `badge badge--${status.toLowerCase()}`;
            badge.textContent = status === 'InProgress' ? 'In progress' : status;
            badges.append(badge);
            if (visit.version > 1) {
                const v = document.createElement('span');
                v.className = 'badge badge--amended';
                v.textContent = `Amended · v${visit.version}`;
                badges.append(v);
            }

            readOnly = !ownsSubject || status !== 'InProgress';
            if (readOnly) {
                const note = $('visit-lock-note');
                note.textContent = status !== 'InProgress'
                    ? `This visit is ${status.toLowerCase()} and cannot be edited. To correct it, amend it: a new version is created and this one stays in the history.`
                    : isDoctor
                        ? 'This visit belongs to another doctor. You can read it, but only the treating doctor can edit it.'
                        : 'You have read-only access to visits.';
                note.hidden = false;
            }
            if (visit.previousVisitId) {
                $('amend-banner').textContent = `This version replaces visit #${visit.previousVisitId}.${visit.amendmentReason ? ` Reason: ${visit.amendmentReason}` : ''}`;
                $('amend-banner').hidden = false;
                $('older-link').href = `/pages/visit.html?id=${visit.previousVisitId}`;
                $('older-link').hidden = false;
            }
            if (visit.supersededByVisitId) {
                $('visit-lock-note').textContent = `This version was replaced by a newer one (visit #${visit.supersededByVisitId}). It is kept for the record and cannot be changed.`;
                $('visit-lock-note').hidden = false;
                $('newer-link').href = `/pages/visit.html?id=${visit.supersededByVisitId}`;
                $('newer-link').hidden = false;
            } else if (status !== 'InProgress' && ownsSubject) {
                $('amend-link').href = `/pages/visit.html?amendId=${visit.visitId}`;
                $('amend-link').hidden = false;
            }
        } else if (source) {
            $('visit-title').textContent = `Amend visit #${source.visitId}`;
            $('visit-eyebrow').textContent = `NEW VERSION ${source.version + 1}`;
            const badge = document.createElement('span');
            badge.className = 'badge badge--amended';
            badge.textContent = `Amended · v${source.version + 1}`;
            $('visit-badges').append(badge);
            $('amend-banner').textContent = `You are creating version ${source.version + 1} of visit #${source.visitId}. The original stays exactly as it is, and both remain in the patient's history.`;
            $('amend-banner').hidden = false;
            $('amend-reason-field').hidden = false;
            if ($('procedure-rows').children.length === 0) addRow();
        } else {
            $('visit-date').value = toLocalInput(new Date());
            if (appointmentId) {
                $('appointment-field').hidden = false;
                $('appointment-id').value = `#${appointmentId}`;
            }
            addRow();
        }

        if (readOnly) {
            form.querySelectorAll('input, select, textarea, button').forEach(c => { c.disabled = true; });
            $('add-procedure').hidden = true;
            $('save-btn').hidden = true;
            $('complete-btn').hidden = true;
            rows.querySelectorAll('button').forEach(b => { b.hidden = true; });
            $('cancel-link').textContent = 'Back';
        }

        $('visit-badges').prepend(sourceBadge);
        $('save-btn').textContent = amending ? 'Save new version' : 'Save visit';
        $('complete-btn').textContent = amending ? 'Save version & complete' : 'Save & complete';
        $('visit-flow-hint').hidden = readOnly;
        statusMsg.hidden = true;
        panel.hidden = false;
    } catch (error) {
        showError(error.status === 404 ? 'This visit or patient could not be found.' : error.message || 'Unable to load the page.');
        return;
    }

    async function loadDoctors(selectedId) {
        const select = $('doctor');
        try {
            const data = await window.apiFetch('/api/doctors');
            const doctors = Array.isArray(data) ? data : (data.items || []);
            doctors.forEach(d => {
                const option = document.createElement('option');
                option.value = d.doctorId;
                option.textContent = d.fullName || d.name || `Doctor #${d.doctorId}`;
                select.append(option);
            });
        } catch {
            // /api/doctors (Person 1) not ready yet: fall back to typing the doctor id
            const input = document.createElement('input');
            input.type = 'number'; input.min = 1; input.id = 'doctor'; input.name = 'DoctorId';
            input.placeholder = 'Doctor ID'; input.required = true;
            select.replaceWith(input);
        }
        if (selectedId) $('doctor').value = selectedId;
    }

    // ---------- submit ----------
    function clearErrors() {
        formMessage.hidden = true;
        formMessage.textContent = '';
        form.querySelectorAll('[data-error-for]').forEach(s => { s.textContent = ''; });
    }

    function showErrors(message, errors) {
        const general = [];
        Object.entries(errors || {}).forEach(([key, messages]) => {
            const slotKey = key.startsWith('Procedures') ? 'Procedures' : key;   // e.g. "Procedures[0].Name"
            const slot = form.querySelector(`[data-error-for="${slotKey}"]`);
            if (slot) slot.textContent = [slot.textContent, ...messages].filter(Boolean).join(' ');
            else general.push(`${key}: ${messages.join(' ')}`);
        });
        formMessage.textContent = [message, ...general].join(' ');
        formMessage.hidden = false;
        formMessage.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }

    form.addEventListener('submit', event => {
        event.preventDefault();
        save(false);
    });

    $('complete-btn').addEventListener('click', async () => {
        if (readOnly) return;
        if (!validate()) return;
        const ok = await window.confirmDialog(
            'Save this visit and mark it as completed? It will be locked for editing.',
            'Save & complete',
            'primary');
        if (ok) save(true);
    });

    // returns the cleaned procedures list, or null when the form has errors (they are shown on screen)
    function validate() {
        clearErrors();
        const procedures = collectProcedures().filter(p => p.name || p.toothNumber !== null || p.notes);
        const clientErrors = {};
        if (!$('doctor').value) clientErrors.DoctorId = ['Please choose a doctor.'];
        if (!$('visit-date').value) clientErrors.VisitDate = ['Please choose the visit date.'];
        if (amending && $('amend-reason').value.trim().length < 5) clientErrors.AmendmentReason = ['Please explain why this visit is being amended (at least 5 characters).'];
        if (procedures.some(p => p.name.length < 2)) clientErrors.Procedures = ['Every procedure needs a name (at least 2 characters).'];
        if (procedures.some(p => p.toothNumber !== null && (!Number.isInteger(p.toothNumber) || p.toothNumber < 1 || p.toothNumber > 85))) {
            clientErrors.Procedures = [...(clientErrors.Procedures || []), 'Tooth number must be between 1 and 85.'];
        }
        if (Object.keys(clientErrors).length) {
            showErrors('Please correct the highlighted fields.', clientErrors);
            return null;
        }
        return procedures;
    }

    async function save(complete) {
        if (readOnly) return;
        const procedures = validate();
        if (!procedures) return;

        const payload = {
            doctorId: Number($('doctor').value),
            visitType: $('visit-type').value,
            visitDate: new Date($('visit-date').value).toISOString(),
            diagnosis: $('diagnosis').value.trim() || null,
            clinicalNotes: $('clinical-notes').value.trim() || null,
            followUpDate: $('follow-up-date').value || null,
            followUpNotes: $('follow-up-notes').value.trim() || null,
            procedures
        };
        if (amending) {
            payload.amendmentReason = $('amend-reason').value.trim();
        } else if (!visitId) {
            payload.patientId = patientId;
            payload.appointmentId = appointmentId;
            payload.visitSource = appointmentId ? 'Scheduled' : 'WalkIn';
        }

        const buttons = [$('save-btn'), $('complete-btn')];
        buttons.forEach(b => { b.disabled = true; });
        try {
            const saveUrl = amending ? `/api/visits/${amendId}/amend` : visitId ? `/api/visits/${visitId}` : '/api/visits';
            const saved = await window.apiFetch(saveUrl, {
                method: visitId ? 'PUT' : 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(payload)
            });
            const savedId = saved?.visitId || visitId;

            if (complete) {
                try {
                    await window.apiFetch(`/api/visits/${savedId}/status`, {
                        method: 'PATCH',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ status: 'Completed' })
                    });
                    window.showToast('Visit saved and completed.');
                } catch (error) {
                    window.showToast(error.message || 'Visit saved, but it could not be completed.', 'error');
                }
            } else {
                window.showToast(amending ? 'New version saved. The previous version is kept in the history.' : visitId ? 'Visit updated.' : 'Visit created.');
            }
            // Back to the patient's Visit history tab, with the visit highlighted
            window.setTimeout(() => window.location.assign(
                `/pages/patient-profile.html?id=${patientId}&highlight=${savedId}#visits`), 500);
        } catch (error) {
            showErrors(error.message || 'Unable to save the visit.', error.data?.errors);
            buttons.forEach(b => { b.disabled = false; });
        }
    }
});
