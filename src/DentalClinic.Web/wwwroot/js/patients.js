```javascript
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

    const viewModal = document.getElementById('patient-view-modal');
    let currentRole = '';
    const closeViewBtn = document.getElementById('close-patient-view');

    if (closeViewBtn && viewModal) {
        closeViewBtn.addEventListener('click', () => viewModal.close());
    }

    try {
        const user = await window.requireRole(['Doctor', 'Staff', 'Admin']);
        currentRole = user.role;

        if (user.role === 'Admin') {
            document.querySelectorAll('[data-admin-nav]').forEach(el => {
                el.hidden = false;
            });

            document.querySelectorAll('[data-staff-only-nav]').forEach(el => {
                el.hidden = true;
                el.classList.remove('is-active');
            });

            const patientsLink = document.getElementById('nav-patients-link');

            if (patientsLink) {
                patientsLink.href = '/pages/patients.html';
                patientsLink.classList.add('is-active');
            }

            const brandLink = document.getElementById('patients-brand-link');
            const brandSub = document.getElementById('patients-brand-subtitle');

            if (brandLink) {
                brandLink.href = '/pages/admin.html';
            }

            if (brandSub) {
                brandSub.textContent = 'Admin Portal';
            }
        } else {
            if (user.role === 'Doctor') {
                document.querySelectorAll('[data-doctor-only-nav]').forEach(el => {
                    el.hidden = false;
                });

                const brandLink = document.getElementById('patients-brand-link');

                if (brandLink) {
                    brandLink.href = window.getDashboardUrlForRole(user.role);
                }
            }

            setupStaffSectionNav();
        }

        await loadPatients();
    } catch (error) {
        status.textContent = error.message || 'Unable to load the patient list.';
        status.classList.add('status-message--error');
    }

    function setupStaffSectionNav() {
        const overviewLink = document.querySelector('[data-nav="overview"]');
        const patientsLink = document.querySelector('[data-nav="patients"]');

        if (!overviewLink || !patientsLink) {
            return;
        }

        const syncActive = () => {
            const onPatients = window.location.hash === '#patients-section';
            overviewLink.classList.toggle('is-active', !onPatients);
            patientsLink.classList.toggle('is-active', onPatients);
        };

        syncActive();
        window.addEventListener('hashchange', syncActive);

        [overviewLink, patientsLink].forEach(link => {
            link.addEventListener('click', () => {
                document.body.classList.remove('sidebar-open');

                const targetNav = link.getAttribute('data-nav');

                overviewLink.classList.toggle('is-active', targetNav === 'overview');
                patientsLink.classList.toggle('is-active', targetNav === 'patients');
            });
        });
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

            const totalStat = document.getElementById('stat-total-patients');
            const showingStat = document.getElementById('stat-showing-patients');

            if (totalStat) {
                totalStat.textContent = String(result.totalCount);
            }

            if (showingStat) {
                showingStat.textContent = String(result.items.length);
            }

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

            const view = document.createElement('button');
            view.className = 'button button--small button--secondary';
            view.type = 'button';
            view.textContent = 'View';
            view.addEventListener('click', () => openViewPatient(patient.patientId));

            const edit = document.createElement('a');
            edit.className = 'button button--small button--secondary';
            edit.href = `/pages/register.html?id=${encodeURIComponent(patient.patientId)}&returnPage=${page}`;
            edit.textContent = 'Edit';

            const remove = document.createElement('button');
            remove.className = 'button button--small button--danger';
            remove.type = 'button';
            remove.textContent = 'Delete';
            remove.addEventListener('click', () => deletePatient(patient));

            // Profile = photo, details and visit history (opens the page that has the visits)
            const profile = document.createElement('a');
            profile.className = 'button button--small button--primary';
            profile.href = `/pages/patient-profile.html?id=${encodeURIComponent(patient.patientId)}&page=${page}`;
            profile.textContent = 'Profile';

            actions.append(profile, view, edit);

            if (currentRole === 'Doctor' || currentRole === 'Admin') {
                const newVisit = document.createElement('a');
                newVisit.className = 'button button--small button--secondary';
                newVisit.href = `/pages/visit.html?patientId=${encodeURIComponent(patient.patientId)}`;
                newVisit.textContent = 'New visit';
                actions.append(newVisit);
            }

            actions.append(remove);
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

        image.addEventListener('error', () => image.replaceWith(fallback), {
            once: true
        });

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
            pagination.append(
                createPageButton(
                    String(number),
                    number,
                    false,
                    number === page
                )
            );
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

    async function openViewPatient(patientId) {
        if (!viewModal) {
            return;
        }

        try {
            const patient = await window.apiFetch(`/api/patients/${patientId}`);

            document.getElementById('view-patient-id').textContent = String(patient.patientId);
            document.getElementById('view-patient-name').textContent = patient.fullName || '—';
            document.getElementById('view-patient-dob').textContent = formatDate(patient.dateOfBirth);
            document.getElementById('view-patient-gender').textContent = patient.gender || 'Not specified';
            document.getElementById('view-patient-phone').textContent = patient.phone || '—';
            document.getElementById('view-patient-email').textContent = patient.email || 'Not provided';
            document.getElementById('view-patient-address').textContent = patient.address || 'Not provided';

            viewModal.showModal();
        } catch (error) {
            window.showToast(error.message || 'Unable to load patient details.', 'error');
        }
    }

    async function deletePatient(patient) {
        const confirmed = await window.confirmDialog(
            `Delete ${patient.fullName}'s record? This cannot be undone.`
        );

        if (!confirmed) {
            return;
        }

        try {
            await window.apiFetch(`/api/patients/${patient.patientId}`, {
                method: 'DELETE'
            });

            window.sessionStorage.setItem('clinicToast', 'Patient record deleted.');

            await loadPatients();

            window.showToast('Patient record deleted.');
            window.sessionStorage.removeItem('clinicToast');
        } catch (error) {
            window.showToast(error.message || 'Unable to delete this patient.', 'error');
        }
    }
});
```