// OWNER: P3 - (Phase 2) visit history section inside the patient profile page.
// Usage: <section id="visit-history" data-patient-id="5"></section> + <script src="/js/visits.js">
// (if data-patient-id is missing it reads ?id= from the URL, like patient-profile.js does)

(() => {
    const WRITE_ROLES = ['Admin', 'Doctor'];

    const TYPE_LABELS = { Consultation: 'Consultation', Treatment: 'Treatment', FollowUp: 'Follow-up' };
    const STATUS_LABELS = { InProgress: 'In progress', Completed: 'Completed', Cancelled: 'Cancelled' };

    function el(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = text;
        return node;
    }

    function formatDateTime(value) {
        const date = new Date(value);
        return Number.isNaN(date.getTime())
            ? '—'
            : new Intl.DateTimeFormat('en-GB', {
                day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit'
            }).format(date);
    }

    function formatDate(value) {
        if (!value) return '—';
        const date = new Date(`${value}T00:00:00`);
        return Number.isNaN(date.getTime())
            ? value
            : new Intl.DateTimeFormat('en-GB', { day: '2-digit', month: 'short', year: 'numeric' }).format(date);
    }

    function addDetail(list, label, value) {
        if (!value) return;
        const wrap = el('div');
        wrap.append(el('dt', null, label), el('dd', null, value));
        list.append(wrap);
    }

    document.addEventListener('DOMContentLoaded', async () => {
        const root = document.getElementById('visit-history');
        if (!root) return;

        const rawId = root.dataset.patientId || new URLSearchParams(window.location.search).get('id') || '';
        const patientId = /^[1-9]\d*$/.test(rawId) ? Number(rawId) : null;
        if (patientId === null) return;

        const highlightId = Number(new URLSearchParams(window.location.search).get('highlight')) || null;

        let role = '';
        let myDoctorId = null;
        try {
            const me = await (window.patientProfileUser || window.apiFetch('/api/auth/me'));
            role = me.role;
        } catch {
            return; // not signed in: common.js already redirects
        }
        const canWrite = WRITE_ROLES.includes(role);
        if (role === 'Doctor') {
            try {
                myDoctorId = (await window.apiFetch('/api/visits/my-doctor')).doctorId;
            } catch {
                myDoctorId = null;
            }
        }
        // Admin can edit any visit. A doctor can edit only the visits recorded under their own name.
        const canEditVisit = visit => role === 'Admin' || (role === 'Doctor' && myDoctorId !== null && visit.doctorId === myDoctorId);

        root.replaceChildren();

        const heading = el('div', 'visit-history__heading');
        heading.append(
            el('h2', null, 'Visit history'),
            el('span', 'muted', 'Consultations, treatments and follow-ups, newest first.'));
        const body = el('div');
        root.append(heading, body);

        let initialLoad = true;
        await load();

        async function load() {
            body.replaceChildren(el('p', 'status-message', 'Loading visits...'));
            try {
                const useProfile = initialLoad && window.patientProfilePromise;
                initialLoad = false;
                const visits = useProfile
                    ? (await window.patientProfilePromise).visits
                    : await window.apiFetch(`/api/patients/${patientId}/visits`);
                const latest = render(visits);
                document.dispatchEvent(new CustomEvent('visits:loaded', { detail: { count: latest } }));
            } catch (error) {
                const message = el('p', 'status-message status-message--error', error.message || 'Unable to load visits.');
                body.replaceChildren(message);
            }
        }

        function render(visits) {
            if (!visits || visits.length === 0) {
                const empty = el('div', 'empty-state');
                empty.append(el('h3', null, 'No visits yet'), el('p', null, canWrite
                    ? 'Start the first visit for this patient.'
                    : 'No visits have been recorded for this patient.'));
                if (canWrite) {
                    const start = el('a', 'button button--primary', '+ New visit');
                    start.href = `/pages/visit.html?patientId=${patientId}`;
                    empty.append(start);
                }
                body.replaceChildren(empty);
                return 0;
            }
            // Every visit appears once (its latest version). Older, replaced versions are folded under it.
            const byId = new Map(visits.map(v => [v.visitId, v]));
            const olderVersions = head => {
                const older = [];
                let current = head;
                while (current.previousVisitId && byId.has(current.previousVisitId)) {
                    current = byId.get(current.previousVisitId);
                    older.push(current);
                }
                return older;
            };
            const heads = visits.filter(v => !v.supersededByVisitId);

            const list = el('ul', 'visit-list');
            heads.forEach(visit => list.append(renderVisit(visit, olderVersions(visit))));
            body.replaceChildren(list);
            const fresh = highlightId && list.querySelector(`[data-visit-id="${highlightId}"]`);
            if (fresh) {
                fresh.classList.add('is-new');
                fresh.scrollIntoView({ block: 'center', behavior: 'smooth' });
            }
            return heads.length;
        }

        function renderVisit(visit, older = []) {
            const status = String(visit.status || '');
            const item = el('li', `visit-card visit-card--${status.toLowerCase()}`);
            item.dataset.visitId = visit.visitId;
            const editable = canEditVisit(visit) && status === 'InProgress';
            const mine = role === 'Doctor' && myDoctorId !== null && visit.doctorId === myDoctorId;

            const top = el('div', 'visit-card__top');
            const left = el('div');
            left.append(
                el('p', 'visit-card__date', formatDateTime(visit.visitDate)),
                el('p', 'visit-card__doctor', `${visit.doctorName ? `Dr. ${visit.doctorName.replace(/^Dr\.?\s*/i, '')}` : `Doctor #${visit.doctorId}`}${mine ? ' (you)' : ''}`));
            const badges = el('div', 'visit-card__badges');
            badges.append(
                el('span', 'badge badge--type', visit.visitSource === 'Scheduled' ? 'Scheduled' : 'Walk-in'),
                el('span', 'badge badge--type', TYPE_LABELS[visit.visitType] || visit.visitType),
                el('span', `badge badge--${status.toLowerCase()}`, STATUS_LABELS[status] || status));
            if (visit.version > 1) badges.append(el('span', 'badge badge--amended', `Amended · v${visit.version}`));
            top.append(left, badges);
            item.append(top);

            const details = el('dl');
            if (visit.version > 1) addDetail(details, 'Amendment reason', visit.amendmentReason);
            addDetail(details, 'Diagnosis', visit.diagnosis);
            addDetail(details, 'Clinical notes', visit.clinicalNotes);
            if (visit.followUpDate) {
                addDetail(details, 'Follow-up', `${formatDate(visit.followUpDate)}${visit.followUpNotes ? ' — ' + visit.followUpNotes : ''}`);
            }
            if (visit.procedures && visit.procedures.length) {
                const wrap = el('div');
                wrap.append(el('dt', null, 'Procedures'));
                const procs = el('ul', 'visit-procedures');
                visit.procedures.forEach(p => {
                    const li = el('li', null, p.name);
                    if (p.toothNumber) li.append(' ', el('small', null, `· tooth ${p.toothNumber}`));
                    procs.append(li);
                });
                const dd = el('dd');
                dd.append(procs);
                wrap.append(dd);
                details.append(wrap);
            }
            if (details.children.length) item.append(details);

            const actions = el('div', 'visit-card__actions');
            const open = el('a', 'button button--secondary button--small', editable ? 'Edit' : 'View');
            open.href = `/pages/visit.html?id=${visit.visitId}`;
            actions.append(open);

            if (editable) {
                const complete = el('button', 'button button--primary button--small', 'Mark completed');
                complete.type = 'button';
                complete.addEventListener('click', () => changeStatus(visit, 'Completed', 'Mark this visit as completed? It will be locked for editing.', 'Complete', 'primary', complete));
                const cancel = el('button', 'button button--danger button--small', 'Cancel visit');
                cancel.type = 'button';
                cancel.addEventListener('click', () => changeStatus(visit, 'Cancelled', 'Cancel this visit? It will be locked for editing.', 'Cancel visit', 'danger', cancel));
                actions.append(complete, cancel);
            }
            // a locked visit is corrected by creating a new version (the old one stays in the history)
            if (canEditVisit(visit) && status !== 'InProgress') {
                const amend = el('a', 'button button--secondary button--small', 'Amend');
                amend.href = `/pages/visit.html?amendId=${visit.visitId}`;
                amend.title = 'Create a corrected version. The current one is kept in the history.';
                actions.append(amend);
            }
            item.append(actions);

            if (older.length) {
                const versions = el('details', 'visit-versions');
                versions.append(el('summary', null, `Previous version${older.length > 1 ? 's' : ''} (${older.length})`));
                older.forEach(old => versions.append(renderOlder(old)));
                item.append(versions);
            }
            return item;
        }

        // compact, read-only card for a replaced (older) version
        function renderOlder(old) {
            const box = el('div', 'visit-version');
            const head = el('div', 'visit-version__head');
            head.append(
                el('strong', null, `Version ${old.version}`),
                el('span', 'muted', ` · ${formatDateTime(old.visitDate)}`),
                el('span', `badge badge--${String(old.status).toLowerCase()}`, STATUS_LABELS[old.status] || old.status),
                el('span', 'badge badge--superseded', 'Replaced'));
            box.append(head);

            const dl = el('dl');
            addDetail(dl, 'Diagnosis', old.diagnosis);
            addDetail(dl, 'Clinical notes', old.clinicalNotes);
            if (old.procedures && old.procedures.length) {
                addDetail(dl, 'Procedures', old.procedures.map(p => p.toothNumber ? `${p.name} (tooth ${p.toothNumber})` : p.name).join(', '));
            }
            if (old.version > 1) addDetail(dl, 'Amendment reason', old.amendmentReason);
            if (dl.children.length) box.append(dl);

            const open = el('a', 'button button--secondary button--small', 'View');
            open.href = `/pages/visit.html?id=${old.visitId}`;
            box.append(open);
            return box;
        }

        async function changeStatus(visit, status, message, label, variant, button) {
            if (!await window.confirmDialog(message, label, variant)) return;
            button.disabled = true;
            try {
                await window.apiFetch(`/api/visits/${visit.visitId}/status`, {
                    method: 'PATCH',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ status })
                });
                window.showToast(`Visit marked as ${STATUS_LABELS[status].toLowerCase()}.`);
                await load();
            } catch (error) {
                window.showToast(error.message || 'Unable to update the visit.', 'error');
                button.disabled = false;
            }
        }
    });
})();
