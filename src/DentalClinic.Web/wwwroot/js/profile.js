document.addEventListener('DOMContentLoaded', async () => {
    const statusEl = document.getElementById('profile-status');
    const cardEl = document.getElementById('profile-card');

    try {
        const user = await window.requireRole(['Admin', 'Doctor', 'Staff']);
        configureNavigationForRole(user.role);
        renderProfile(user);
        statusEl.textContent = '';
        cardEl.hidden = false;
    } catch (error) {
        statusEl.textContent = error.message || 'Unable to load your profile.';
        statusEl.classList.add('status-message--error');
    }

    function configureNavigationForRole(role) {
        const isAdmin = role === 'Admin';
        document.getElementById('nav-admin-dashboard').hidden = !isAdmin;
        document.getElementById('nav-admin-staff').hidden = !isAdmin;
        document.getElementById('nav-staff-overview').hidden = isAdmin;
        document.getElementById('nav-register-patient').hidden = isAdmin;

        const homeUrl = window.getDashboardUrlForRole(role);
        document.getElementById('profile-brand-link').href = homeUrl;
        document.getElementById('back-to-dashboard').href = homeUrl;
    }

    function renderProfile(user) {
        const fullName = user.fullName || 'User';
        const initials = fullName
            .split(/\s+/)
            .filter(Boolean)
            .slice(0, 2)
            .map(part => part[0].toUpperCase())
            .join('') || 'U';

        document.getElementById('profile-initials').textContent = initials;
        document.getElementById('profile-name').textContent = fullName;
        document.getElementById('profile-role-badge').textContent = user.role || '—';

        const statusBadge = document.getElementById('profile-status-badge');
        const isActive = user.isActive !== false;
        statusBadge.textContent = isActive ? 'Active' : 'Inactive';
        statusBadge.className = `badge ${isActive ? 'badge--active' : 'badge--inactive'}`;

        document.getElementById('profile-fullname').textContent = fullName;
        document.getElementById('profile-email').textContent = user.email || '—';
        document.getElementById('profile-phone').textContent = user.phone || 'Not provided';
        document.getElementById('profile-role').textContent = user.role || '—';
        document.getElementById('profile-address').textContent = user.address || 'Not provided';
        document.getElementById('profile-created').textContent = formatDateTime(user.createdAt);
    }

    function formatDateTime(value) {
        if (!value) {
            return '—';
        }
        const date = new Date(value);
        return Number.isNaN(date.getTime())
            ? value
            : new Intl.DateTimeFormat('en-GB', {
                day: '2-digit',
                month: 'short',
                year: 'numeric'
            }).format(date);
    }
});
