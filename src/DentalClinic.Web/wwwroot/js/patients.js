// OWNER: P4 - byrsm el table w el pagination w el edit/delete

document.addEventListener('DOMContentLoaded', async () => {
    const body = document.getElementById('patients-table-body');
    const status = document.getElementById('patients-status');
    const emptyState = document.getElementById('patients-empty');
    const pagination = document.getElementById('pagination');
    const searchInput = document.getElementById('patient-search');
    const pageSize = 10;
    const query = new URLSearchParams(window.location.search);
    let page = Math.max(
        1,
        Number.parseInt(query.get('page'), 10) ||
        Number.parseInt(sessionStorage.getItem('patientsPage'), 10) ||
        1
    );
    let search = '';
    let searchTimer;
    let requestSequence = 0;

    const savedToast = sessionStorage.getItem('clinicToast');
    if (savedToast) {
        sessionStorage.removeItem('clinicToast');
        window.showToast(savedToast);
    }

    try {
        await window.requireLogin();
        await loadPatients();
    } catch (error) {
        status.textContent = error.message || 'Unable to load the patient list.';
        status.classList.add('status-message--error');
    }

    searchInput.addEventListener('input', () => {
        window.clearTimeout(searchTimer);
        searchTimer = window.setTimeout(() => {
            search = searchInput.value.trim();
            page = 1;
            loadPatients();
        }, 300);
    });

    async function loadPatients() {
        const requestId = ++requestSequence;
        status.textContent = 'Loading patients...';
        status.classList.remove('status-message--error');
        emptyState.hidden = true;
        pagination.replaceChildren();

        const parameters = new URLSearchParams({
            page: String(page),
            pageSize: String(pageSize)
        });
        if (search) {
            parameters.set('search', search);
        }

        try {
            const result = await window.apiFetch(`/api/patients?${parameters.toString()}`);
            if (requestId !== requestSequence) {
                return;
            }
            if (result.items.length === 0 && page > 1) {
                page -= 1;
                await loadPatients();
                return;
            }

            sessionStorage.setItem('patientsPage', String(page));
            renderRows(result.items);
            renderPagination(result.totalPages);
            status.textContent = result.totalCount === 1
                ? '1 patient'
                : `${result.totalCount} patients`;
            emptyState.hidden = result.items.length > 0;
        } catch (error) {
            if (requestId !== requestSequence) {
                return;
            }
            status.textContent = error.message || 'Unable to load patients.';
            status.classList.add('status-message--error');
            body.replaceChildren();
        }
    }

    function renderRows(patients) {
        body.replaceChildren();
        for (const patient of patients) {
            const row = document.createElement('tr');
            addCell(row, String(patient.patientId), 'patient-id');

            const photoCell = document.createElement('td');
            photoCell.append(createAvatar(patient));
            row.append(photoCell);

            addCell(row, patient.fullName, 'patient-name');
            addCell(row, formatDate(patient.dateOfBirth));
            addCell(row, patient.email || patient.phone, 'patient-contact');

            const actions = document.createElement('td');
            actions.className = 'row-actions';
            const view = document.createElement('a');
            view.className = 'button button--small button--secondary';
            view.href = `/pages/patient-profile.html?id=${encodeURIComponent(patient.patientId)}&page=${page}`;
            view.textContent = 'View';
            const edit = document.createElement('a');
            edit.className = 'button button--small button--secondary';
            edit.href = `/pages/register.html?id=${encodeURIComponent(patient.patientId)}&returnPage=${page}`;
            edit.textContent = 'Edit';
            const remove = document.createElement('button');
            remove.className = 'button button--small button--danger';
            remove.type = 'button';
            remove.textContent = 'Delete';
            remove.addEventListener('click', () => deletePatient(patient));
            actions.append(view, edit, remove);
            row.append(actions);
            body.append(row);
        }
    }

    function addCell(row, value, className = '') {
        const cell = document.createElement('td');
        cell.textContent = value || '—';
        if (className) {
            cell.className = className;
        }
        row.append(cell);
    }

    function createAvatar(patient) {
        const fallback = document.createElement('span');
        fallback.className = 'avatar-placeholder';
        fallback.setAttribute('aria-label', 'No patient photo');
        fallback.textContent = '—';

        if (!patient.photoUrl || !patient.photoUrl.startsWith('/uploads/patients/')) {
            return fallback;
        }

        const image = document.createElement('img');
        image.className = 'patient-avatar';
        image.alt = `${patient.fullName} photo`;
        image.src = `${patient.photoUrl}?v=${Date.now()}`;
        image.addEventListener('error', () => image.replaceWith(fallback), { once: true });
        return image;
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
                month: 'short',
                year: 'numeric'
            }).format(date);
    }

    function renderPagination(totalPages) {
        pagination.replaceChildren();
        const visiblePages = Math.max(totalPages, 1);
        const label = document.createElement('span');
        label.className = 'pagination__summary';
        label.textContent = `Page ${page} of ${visiblePages}`;

        const previous = createPageButton('Previous', page - 1, page <= 1);
        pagination.append(previous);
        const first = Math.max(1, page - 2);
        const last = Math.min(visiblePages, page + 2);
        for (let number = first; number <= last; number += 1) {
            pagination.append(createPageButton(String(number), number, false, number === page));
        }
        pagination.append(createPageButton('Next', page + 1, page >= visiblePages));
        pagination.append(label);
    }

    function createPageButton(text, targetPage, disabled, current = false) {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = `pagination__button${current ? ' is-current' : ''}`;
        button.textContent = text;
        button.disabled = disabled;
        if (current) {
            button.setAttribute('aria-current', 'page');
        }
        button.addEventListener('click', () => {
            page = targetPage;
            const url = new URL(window.location.href);
            url.searchParams.set('page', String(page));
            window.history.replaceState(null, '', url);
            loadPatients();
        });
        return button;
    }

    async function deletePatient(patient) {
        const confirmed = await window.confirmDialog(`Delete ${patient.fullName}'s record? This cannot be undone.`);
        if (!confirmed) {
            return;
        }

        try {
            await window.apiFetch(`/api/patients/${patient.patientId}`, { method: 'DELETE' });
            window.sessionStorage.setItem('clinicToast', 'Patient record deleted.');
            await loadPatients();
            window.showToast('Patient record deleted.');
            window.sessionStorage.removeItem('clinicToast');
        } catch (error) {
            window.showToast(error.message || 'Unable to delete this patient.', 'error');
        }
    }
});
