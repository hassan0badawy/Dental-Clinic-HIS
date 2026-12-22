// OWNER: P5 - apiFetch + check el login + sidebar + confirm dialog + toast

(() => {
    class ApiError extends Error {
        constructor(message, status, data) {
            super(message);
            this.name = 'ApiError';
            this.status = status;
            this.data = data;
        }
    }

    async function apiFetch(url, options = {}) {
        let response;
        try {
            response = await fetch(url, {
                ...options,
                credentials: 'same-origin'
            });
        } catch (error) {
            throw new ApiError('Unable to connect to the server. Please try again.', 0, null);
        }

        let data = null;
        if (response.status !== 204) {
            const contentType = response.headers.get('content-type') || '';
            if (contentType.includes('application/json')) {
                data = await response.json().catch(() => null);
            } else {
                const text = await response.text().catch(() => '');
                data = text ? { message: text } : null;
            }
        }

        if (response.status === 401) {
            const signInPage = window.location.pathname.endsWith('/patient-portal.html')
                ? '/pages/register-account.html'
                : '/pages/login.html';
            window.location.assign(signInPage);
            throw new ApiError('Your session has expired. Please sign in again.', 401, data);
        }

        if (!response.ok) {
            throw new ApiError(
                data?.message || `The request failed (${response.status}).`,
                response.status,
                data
            );
        }

        return data;
    }

    function getDashboardUrlForRole(role) {
        if (role === 'Admin') {
            return '/pages/admin.html';
        }
        if (role === 'Doctor') {
            return '/pages/doctor-home.html';
        }
        if (role === 'Staff') {
            return '/pages/staff-home.html';
        }
        if (role === 'Patient') {
            return '/pages/patient-portal.html';
        }
        return '/pages/login.html';
    }

    // Points every "dashboard" link at the signed-in role's own home page and ensures
    // role-appropriate navigation links exist on every workspace page.
    function applyRoleNavigation(user) {
        const home = getDashboardUrlForRole(user.role);
        document.querySelectorAll('[data-dashboard-link]').forEach(link => { link.href = home; });

        const nav = document.querySelector('.sidebar__nav');
        const profileLink = nav ? nav.querySelector('a[href="/pages/profile.html"]') : null;
        const pathname = window.location.pathname;

        const createSidebarLink = (href, label, svgInner, attrName, isActive) => {
            const link = document.createElement('a');
            link.className = 'sidebar__link';
            link.href = href;
            link.setAttribute(attrName, '');
            link.innerHTML = `<svg viewBox="0 0 24 24">${svgInner}</svg><span>${label}</span>`;
            link.classList.toggle('is-active', isActive);
            return link;
        };

        const doctorIconSvg = '<path d="M12 2a5 5 0 0 1 5 5v2a5 5 0 0 1-10 0V7a5 5 0 0 1 5-5z" /><path d="M4 21v-1a7 7 0 0 1 14 0v1" />';
        const staffIconSvg = '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M23 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" />';
        const docProfileIconSvg = '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" /><polyline points="14 2 14 8 20 8" /><line x1="16" y1="13" x2="8" y2="13" /><line x1="16" y1="17" x2="8" y2="17" />';

        if (nav && user.role !== 'Patient') {
            let appointmentsLink = nav.querySelector('a[href="/pages/appointments.html"]');
            if (user.role === 'Admin') {
                if (appointmentsLink) appointmentsLink.remove();
            } else if (!appointmentsLink) {
                appointmentsLink = createSidebarLink(
                    '/pages/appointments.html',
                    'Appointments',
                    '<rect x="3" y="4" width="18" height="17" rx="2" /><line x1="16" y1="2" x2="16" y2="6" /><line x1="8" y1="2" x2="8" y2="6" /><line x1="3" y1="10" x2="21" y2="10" />',
                    'data-appointments-link',
                    pathname.endsWith('/appointments.html')
                );
                const registerLink = nav.querySelector('a[href*="register.html"]');
                const patientsLink = nav.querySelector('a[href^="/pages/patients.html"]');
                if (registerLink) registerLink.before(appointmentsLink);
                else if (patientsLink) patientsLink.after(appointmentsLink);
                else nav.append(appointmentsLink);
            } else {
                appointmentsLink.classList.toggle('is-active', pathname.endsWith('/appointments.html'));
            }
        }

        if (user.role === 'Admin') {
            if (nav) {
                const firstLink = nav.querySelector('a');
                let staffLink = nav.querySelector('a[href="/pages/staff.html"]');
                if (!staffLink) {
                    staffLink = createSidebarLink(
                        '/pages/staff.html',
                        'Staff &amp; Doctors',
                        staffIconSvg,
                        'data-admin-staff-link',
                        pathname.endsWith('/staff.html')
                    );
                    if (firstLink) firstLink.after(staffLink); else nav.prepend(staffLink);
                }
                if (!nav.querySelector('a[href="/pages/doctors.html"]')) {
                    const doctorsLink = createSidebarLink(
                        '/pages/doctors.html',
                        'Doctors Management',
                        doctorIconSvg,
                        'data-admin-doctors-link',
                        pathname.endsWith('/doctors.html')
                    );
                    staffLink.after(doctorsLink);
                }
            }
            return;
        }

        if (user.role !== 'Staff' && user.role !== 'Doctor') {
            return;
        }

        if (user.role === 'Staff' && nav) {
            const dashboardIconSvg = '<rect x="3" y="3" width="7" height="7" rx="1.5" /><rect x="14" y="3" width="7" height="7" rx="1.5" /><rect x="3" y="14" width="7" height="7" rx="1.5" /><rect x="14" y="14" width="7" height="7" rx="1.5" />';
            const apptIconSvg = '<rect x="3" y="4" width="18" height="17" rx="2" /><line x1="16" y1="2" x2="16" y2="6" /><line x1="8" y1="2" x2="8" y2="6" /><line x1="3" y1="10" x2="21" y2="10" />';
            const patientsIconSvg = '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M23 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" />';
            const profileIconSvg = '<path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" /><circle cx="12" cy="7" r="4" />';

            nav.innerHTML = '';
            nav.append(
                createSidebarLink('/pages/staff-home.html', 'Dashboard', dashboardIconSvg, 'data-dashboard-link', pathname.endsWith('/staff-home.html')),
                createSidebarLink('/pages/appointments.html', 'Appointments', apptIconSvg, 'data-appointments-link', pathname.endsWith('/appointments.html')),
                createSidebarLink('/pages/patients.html', 'Patients', patientsIconSvg, 'data-patients-link', pathname.endsWith('/patients.html')),
                createSidebarLink('/pages/doctors.html', 'Doctors', doctorIconSvg, 'data-doctors-dir-link', pathname.endsWith('/doctors.html')),
                createSidebarLink('/pages/profile.html', 'My Profile', profileIconSvg, 'data-profile-link', pathname.endsWith('/profile.html'))
            );
        }

        if (user.role === 'Doctor' && nav) {
            const dashboardIconSvg = '<rect x="3" y="3" width="7" height="7" rx="1.5" /><rect x="14" y="3" width="7" height="7" rx="1.5" /><rect x="3" y="14" width="7" height="7" rx="1.5" /><rect x="14" y="14" width="7" height="7" rx="1.5" />';
            const patientsIconSvg = '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M23 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" />';
            const apptIconSvg = '<rect x="3" y="4" width="18" height="17" rx="2" /><line x1="16" y1="2" x2="16" y2="6" /><line x1="8" y1="2" x2="8" y2="6" /><line x1="3" y1="10" x2="21" y2="10" />';
            const visitsIconSvg = '<rect x="3" y="4" width="18" height="18" rx="2" /><line x1="16" y1="2" x2="16" y2="6" /><line x1="8" y1="2" x2="8" y2="6" /><line x1="3" y1="10" x2="21" y2="10" /><path d="M8 15l2.5 2.5L16 13" />';
            const profileIconSvg = '<path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" /><circle cx="12" cy="7" r="4" />';

            nav.innerHTML = '';
            nav.append(
                createSidebarLink('/pages/doctor-home.html', 'Dashboard', dashboardIconSvg, 'data-dashboard-link', pathname.endsWith('/doctor-home.html')),
                createSidebarLink('/pages/patients.html', 'Patients', patientsIconSvg, 'data-patients-link', pathname.endsWith('/patients.html')),
                createSidebarLink('/pages/appointments.html', 'Appointments', apptIconSvg, 'data-appointments-link', pathname.endsWith('/appointments.html')),
                createSidebarLink('/pages/my-visits.html', 'My Visits', visitsIconSvg, 'data-my-visits-link', pathname.endsWith('/my-visits.html')),
                createSidebarLink('/pages/profile.html', 'My Profile', profileIconSvg, 'data-profile-link', pathname.endsWith('/profile.html'))
            );
        }

        const onPatientsPage = pathname.endsWith('/patients.html');
        document.querySelectorAll('.sidebar__nav a').forEach(link => {
            const label = link.textContent.trim();
            if (label === 'Dashboard / Overview' && !link.hasAttribute('data-admin-nav') && link.id !== 'nav-admin-dashboard') {
                link.href = home;
                link.removeAttribute('data-nav');
                link.classList.toggle('is-active', pathname.endsWith(home));
            } else if (onPatientsPage && (link.id === 'nav-patients-link' || (link.getAttribute('href')?.startsWith('/pages/patients.html') && !link.hidden))) {
                link.classList.add('is-active');
            }
        });
        document.querySelectorAll('.sidebar__brand').forEach(link => {
            if (!link.hasAttribute('data-admin-nav')) link.href = home;
        });
    }

    async function requireLogin() {
        try {
            const user = await apiFetch('/api/auth/me');
            document.querySelectorAll('[data-user-name]').forEach(element => {
                element.textContent = user.fullName || user.email || 'Staff';
            });
            document.querySelectorAll('[data-user-role]').forEach(element => {
                element.textContent = user.role || '';
            });
            document.querySelectorAll('.protected-content').forEach(element => {
                element.hidden = false;
            });
            document.documentElement.classList.remove('auth-pending');
            applyRoleNavigation(user);
            return user;
        } catch (error) {
            if (error.status !== 401) {
                document.querySelectorAll('.protected-content').forEach(element => {
                    element.hidden = false;
                });
                document.documentElement.classList.remove('auth-pending');
            }
            throw error;
        }
    }

    async function requireRole(allowedRoles) {
        const user = await requireLogin();
        if (!Array.isArray(allowedRoles) || !allowedRoles.includes(user.role)) {
            window.location.replace(getDashboardUrlForRole(user.role));
            throw new ApiError('You do not have permission to view this page.', 403, null);
        }
        return user;
    }

    async function logout() {
        try {
            await apiFetch('/api/auth/logout', { method: 'POST' });
        } finally {
            const signInPage = window.location.pathname.endsWith('/patient-portal.html')
                ? '/pages/register-account.html'
                : '/pages/login.html';
            window.location.assign(signInPage);
        }
    }

    function confirmDialog(message, confirmLabel = 'Delete', confirmVariant = 'danger') {
        return new Promise(resolve => {
            const dialog = document.createElement('dialog');
            dialog.className = 'confirm-dialog';
            const content = document.createElement('div');
            content.className = 'confirm-dialog__content';
            const text = document.createElement('p');
            text.textContent = message;
            const actions = document.createElement('div');
            actions.className = 'confirm-dialog__actions';
            const cancel = document.createElement('button');
            cancel.type = 'button';
            cancel.className = 'button button--secondary';
            cancel.textContent = 'Cancel';
            cancel.addEventListener('click', () => dialog.close('cancel'));
            const confirm = document.createElement('button');
            confirm.type = 'button';
            confirm.className = `button button--${confirmVariant}`;
            confirm.textContent = confirmLabel;
            confirm.addEventListener('click', () => dialog.close('confirm'));

            actions.append(cancel, confirm);
            content.append(text, actions);
            dialog.append(content);
            document.body.append(dialog);
            dialog.addEventListener('close', () => {
                resolve(dialog.returnValue === 'confirm');
                dialog.remove();
            }, { once: true });
            dialog.showModal();
        });
    }

    function showToast(message, type = 'success') {
        let region = document.getElementById('toast-region');
        if (!region) {
            region = document.createElement('div');
            region.id = 'toast-region';
            region.className = 'toast-region';
            region.setAttribute('aria-live', 'polite');
            region.setAttribute('aria-atomic', 'true');
            document.body.append(region);
        }

        const toast = document.createElement('div');
        toast.className = `toast toast--${type}`;
        toast.textContent = message;
        region.append(toast);
        window.setTimeout(() => toast.remove(), 4000);
    }

    document.addEventListener('click', event => {
        const logoutBtn = event.target.closest('[data-logout]');
        if (logoutBtn) {
            logoutBtn.disabled = true;
            logout().catch(() => {
                const signInPage = window.location.pathname.endsWith('/patient-portal.html')
                    ? '/pages/register-account.html'
                    : '/pages/login.html';
                window.location.assign(signInPage);
            });
            return;
        }

        const toggleBtn = event.target.closest('[data-sidebar-toggle]');
        if (toggleBtn) {
            document.body.classList.toggle('sidebar-open');
            return;
        }

        if (event.target.closest('[data-sidebar-close]') || event.target.classList.contains('sidebar-backdrop')) {
            document.body.classList.remove('sidebar-open');
        }
    });

    function getCairoTodayKey() {
        return new Intl.DateTimeFormat('en-CA', {
            timeZone: 'Africa/Cairo',
            year: 'numeric',
            month: '2-digit',
            day: '2-digit'
        }).format(new Date());
    }

    function getFollowUpBookingUrl(followUp) {
        const today = getCairoTodayKey();
        let targetDate = followUp.followUpDate && followUp.followUpDate >= today
            ? followUp.followUpDate
            : today;
        const [y, m, d] = targetDate.split('-').map(Number);
        const dt = new Date(Date.UTC(y, m - 1, d));
        if (dt.getUTCDay() === 5) { // Friday is non-working; advance to Saturday
            dt.setUTCDate(dt.getUTCDate() + 1);
            targetDate = dt.toISOString().slice(0, 10);
        }
        const query = new URLSearchParams({
            patientId: String(followUp.patientId),
            doctorId: String(followUp.doctorId),
            date: targetDate
        });
        return `/pages/appointments.html?${query.toString()}`;
    }

    const EGYPTIAN_PHONE_ERROR = 'Enter a valid Egyptian mobile number (11 digits starting with 010, 011, 012, or 015, optionally prefixed with +20 or 0020).';

    function isValidEgyptianPhone(value) {
        if (typeof value !== 'string') return false;
        const trimmed = value.trim();
        if (!trimmed || trimmed.length > 20 || !/^[0-9+() -]+$/.test(trimmed)) return false;
        if (trimmed.lastIndexOf('+') > 0) return false;
        let digits = trimmed.replace(/\D/g, '');
        if (digits.startsWith('0020')) digits = `0${digits.slice(4)}`;
        else if (digits.startsWith('20')) digits = `0${digits.slice(2)}`;
        return /^01[0125]\d{8}$/.test(digits);
    }

    window.EGYPTIAN_PHONE_ERROR = EGYPTIAN_PHONE_ERROR;
    window.isValidEgyptianPhone = isValidEgyptianPhone;
    window.apiFetch = apiFetch;
    window.requireLogin = requireLogin;
    window.requireRole = requireRole;
    window.getDashboardUrlForRole = getDashboardUrlForRole;
    window.getCairoTodayKey = getCairoTodayKey;
    window.getFollowUpBookingUrl = getFollowUpBookingUrl;
    window.logout = logout;
    window.confirmDialog = confirmDialog;
    window.showToast = showToast;
    window.ApiError = ApiError;
})();
