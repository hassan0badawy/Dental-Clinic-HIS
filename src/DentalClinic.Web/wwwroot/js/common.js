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
            window.location.assign('/pages/login.html');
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
        if (role === 'Doctor' || role === 'Staff') {
            return '/pages/patients.html';
        }
        return '/pages/login.html';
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
            window.location.assign('/pages/login.html');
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
            logout().catch(() => window.location.assign('/pages/login.html'));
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

    window.apiFetch = apiFetch;
    window.requireLogin = requireLogin;
    window.requireRole = requireRole;
    window.getDashboardUrlForRole = getDashboardUrlForRole;
    window.logout = logout;
    window.confirmDialog = confirmDialog;
    window.showToast = showToast;
    window.ApiError = ApiError;
})();
