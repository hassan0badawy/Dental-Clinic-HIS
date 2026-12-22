// OWNER: P3 - doctor "My visits" page: every visit recorded under the signed-in doctor's name

document.addEventListener('DOMContentLoaded', async () => {
    const TYPE_LABELS = { Consultation: 'Consultation', Treatment: 'Treatment', FollowUp: 'Follow-up' };
    const STATUS_LABELS = { InProgress: 'In progress', Completed: 'Completed', Cancelled: 'Cancelled' };
    const PAGE_SIZE = 15;

    const $ = id => document.getElementById(id);
    let visits = [];
    let filtered = [];
    let shown = PAGE_SIZE;
    let searchTimer = 0;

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

    function isToday(value) {
        const d = new Date(value);
        const now = new Date();
        return d.getFullYear() === now.getFullYear() && d.getMonth() === now.getMonth() && d.getDate() === now.getDate();
    }

    function renderStats() {
        $('mv-total').textContent = visits.length;
        $('mv-today').textContent = visits.filter(v => isToday(v.visitDate)).length;
        $('mv-progress').textContent = visits.filter(v => v.status === 'InProgress').length;
        $('mv-completed').textContent = visits.filter(v => v.status === 'Completed').length;
    }

    function renderVisit(visit) {
        const status = String(visit.status || '');
        const item = el('li', `visit-card visit-card--${status.toLowerCase()}`);

        const top = el('div', 'visit-card__top');
        const left = el('div');
        const patient = el('a', 'visit-card__patient', visit.patientName || `Patient #${visit.patientId}`);
        patient.href = `/pages/patient-profile.html?id=${visit.patientId}#visits`;
        left.append(el('p', 'visit-card__date', formatDateTime(visit.visitDate)), patient);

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

        if (status === 'InProgress') {
            const complete = el('button', 'button button--primary button--small', 'Mark completed');
            complete.type = 'button';
            complete.addEventListener('click', async () => {
                if (!await window.confirmDialog('Mark this visit as completed? It will be locked for editing.', 'Complete', 'primary')) return;
                complete.disabled = true;
                try {
                    await window.apiFetch(`/api/visits/${visit.visitId}/status`, {
                        method: 'PATCH',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ status: 'Completed' })
                    });
                    visit.status = 'Completed';
                    window.showToast('Visit marked as completed.');
                    renderStats();
                    applyFilters(false);
                } catch (error) {
                    window.showToast(error.message || 'Unable to update the visit.', 'error');
                    complete.disabled = false;
                }
            });
            actions.append(complete);
        }
        item.append(actions);
        return item;
    }

    function applyFilters(resetPaging = true) {
        if (resetPaging) shown = PAGE_SIZE;
        const status = $('mv-status-filter').value;
        const type = $('mv-type-filter').value;
        const term = $('mv-search').value.trim().toLowerCase();

        filtered = visits.filter(v =>
            (!status || v.status === status) &&
            (!type || v.visitType === type) &&
            (!term || `${v.patientName || ''} ${v.diagnosis || ''}`.toLowerCase().includes(term)));
        renderList();
    }

    function renderList() {
        const list = $('mv-list');
        const more = $('mv-more');
        const filtering = filtered.length !== visits.length;
        $('mv-count').textContent = visits.length === 0
            ? ''
            : filtering ? `${filtered.length} of ${visits.length} visits` : `${visits.length} visits`;

        if (filtered.length === 0) {
            const empty = el('div', 'empty-state');
            empty.append(
                el('h3', null, visits.length === 0 ? 'No visits yet' : 'No visits match your filters'),
                el('p', null, visits.length === 0
                    ? 'Open a patient and press "New visit" to start one.'
                    : 'Try a different status, type or search.'));
            if (visits.length === 0) {
                const link = el('a', 'button button--primary', 'Find a patient');
                link.href = '/pages/doctor-home.html';
                empty.append(link);
            }
            list.replaceChildren(empty);
            more.hidden = true;
            return;
        }

        const ul = el('ul', 'visit-list');
        filtered.slice(0, shown).forEach(v => ul.append(renderVisit(v)));
        list.replaceChildren(ul);
        more.hidden = filtered.length <= shown;
        more.textContent = `Show more (${filtered.length - shown} left)`;
    }

    try {
        await window.requireRole(['Doctor']);
        const home = await window.apiFetch('/api/visits/mine');
        visits = (home.visits || []).filter(v => !v.supersededByVisitId);   // replaced versions stay in the patient history only
        if (home.fullName) {
            $('mv-subtitle').textContent = `Dr. ${home.fullName.replace(/^Dr\.?\s*/i, '')} — all your visits, newest first.`;
        }
        renderStats();

        $('mv-status-filter').addEventListener('change', () => applyFilters());
        $('mv-type-filter').addEventListener('change', () => applyFilters());
        $('mv-search').addEventListener('input', () => {
            window.clearTimeout(searchTimer);
            searchTimer = window.setTimeout(() => applyFilters(), 250);
        });
        $('mv-more').addEventListener('click', () => {
            shown += PAGE_SIZE;
            renderList();
        });

        applyFilters();
        $('mv-status').hidden = true;
        $('mv-content').hidden = false;
    } catch (error) {
        if (error.status === 403) return; // requireRole is redirecting
        $('mv-status').textContent = error.message || 'Unable to load your visits.';
        $('mv-status').classList.add('status-message--error');
    }
});
