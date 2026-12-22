document.addEventListener('DOMContentLoaded', async () => {
    const loginForm = document.getElementById('patient-login-form');
    const signupForm = document.getElementById('patient-signup-form');
    const message = document.getElementById('portal-message');
    const loginButton = document.getElementById('patient-login-submit');
    const signupButton = document.getElementById('patient-signup-submit');
    const dateInput = document.getElementById('signup-date');

    const now = new Date();
    dateInput.max = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;

    try {
        const response = await fetch('/api/auth/me', { credentials: 'same-origin' });
        if (response.ok) {
            const user = await response.json();
            if (user.role === 'Patient') {
                window.location.replace('/pages/patient-portal.html');
                return;
            }
        }
    } catch {
        showMessage('Unable to verify your current session. You can still sign in below.');
    }

    loginForm.addEventListener('submit', async event => {
        event.preventDefault();
        clearMessage();
        if (!loginForm.reportValidity()) return;
        const email = document.getElementById('login-email').value.trim();
        const phone = document.getElementById('login-phone').value.trim();
        loginButton.disabled = true;
        loginButton.textContent = 'Signing in...';

        try {
            const response = await fetch('/api/patient-auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                credentials: 'same-origin',
                body: JSON.stringify({
                    email,
                    phone,
                    website: document.getElementById('login-website').value
                })
            });
            const data = await response.json().catch(() => null);
            if (response.ok) {
                window.location.assign('/pages/patient-portal.html');
                return;
            }
            if (response.status === 404) {
                showSignup(email, phone);
                return;
            }
            showMessage(formatServerErrors(data, 'Unable to sign in. Please check your details.'));
        } catch {
            showMessage('Unable to connect to the server. Please try again.');
        } finally {
            loginButton.disabled = false;
            loginButton.textContent = 'Sign in';
        }
    });

    signupForm.addEventListener('submit', async event => {
        event.preventDefault();
        clearMessage();
        if (!signupForm.reportValidity()) return;
        if (!validateSignup()) return;

        signupButton.disabled = true;
        signupButton.textContent = 'Creating account...';
        const formData = new FormData(signupForm);
        try {
            const response = await fetch('/api/patient-auth/register', {
                method: 'POST',
                credentials: 'same-origin',
                body: formData
            });
            const data = await response.json().catch(() => null);
            if (response.ok) {
                window.location.assign('/pages/patient-portal.html');
                return;
            }
            showMessage(formatServerErrors(data, 'Unable to create your account.'));
        } catch {
            showMessage('Unable to connect to the server. Please try again.');
        } finally {
            signupButton.disabled = false;
            signupButton.textContent = 'Create account';
        }
    });

    function showSignup(email, phone) {
        loginForm.hidden = true;
        signupForm.hidden = false;
        document.getElementById('portal-title').textContent = 'Create your patient account';
        document.getElementById('portal-description').textContent =
            'Enter your profile details to register and continue to your patient portal.';
        document.getElementById('signup-email').value = email;
        document.getElementById('signup-phone').value = phone;
        message.className = 'portal-info';
        showMessage('We could not verify those details. Complete the form to create your account.');
        window.scrollTo({ top: 0, behavior: 'smooth' });
    }

    function validateSignup() {
        const file = document.getElementById('signup-photo').files[0];
        if (!dateInput.value || dateInput.value > dateInput.max || dateInput.value < '1900-01-01') {
            showMessage('Enter a date of birth between 1900-01-01 and today.');
            return false;
        }
        if (file) {
            const extension = file.name.split('.').pop().toLowerCase();
            const types = { jpg: 'image/jpeg', jpeg: 'image/jpeg', png: 'image/png', webp: 'image/webp' };
            if (types[extension] !== file.type || file.size === 0 || file.size > 2 * 1024 * 1024) {
                showMessage('Choose a JPG, PNG, or WebP photo up to 2 MB.');
                return false;
            }
        }
        return true;
    }

    function showMessage(text) {
        message.textContent = text;
        message.hidden = false;
    }

    function formatServerErrors(data, fallback) {
        const messages = Object.values(data?.errors || {})
            .flatMap(value => Array.isArray(value) ? value : [String(value)]);
        return [data?.message || fallback, ...messages].join(' ');
    }

    function clearMessage() {
        message.hidden = true;
        message.textContent = '';
        message.className = 'error-message';
    }
});
