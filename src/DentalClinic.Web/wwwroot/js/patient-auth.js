document.addEventListener('DOMContentLoaded', async () => {
    const loginForm = document.getElementById('patient-login-form');
    const signupForm = document.getElementById('patient-signup-form');
    const tabSignin = document.getElementById('tab-signin');
    const tabSignup = document.getElementById('tab-signup');
    const message = document.getElementById('portal-message');
    const loginButton = document.getElementById('patient-login-submit');
    const signupButton = document.getElementById('patient-signup-submit');
    const dateInput = document.getElementById('signup-date');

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

    const now = new Date();
    dateInput.max = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;

    tabSignin.addEventListener('click', () => switchTab('signin'));
    tabSignup.addEventListener('click', () => switchTab('signup'));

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

    function switchTab(mode) {
        clearMessage();
        const isSignin = mode === 'signin';
        loginForm.hidden = !isSignin;
        signupForm.hidden = isSignin;
        tabSignin.classList.toggle('is-active', isSignin);
        tabSignin.setAttribute('aria-selected', String(isSignin));
        tabSignup.classList.toggle('is-active', !isSignin);
        tabSignup.setAttribute('aria-selected', String(!isSignin));
        document.getElementById('portal-title').textContent = isSignin
            ? 'Welcome back'
            : 'Create your patient account';
        document.getElementById('portal-description').textContent = isSignin
            ? 'Sign in with the email and phone number registered with the clinic.'
            : 'Enter your profile details to register and continue to your patient portal.';
    }

    loginForm.addEventListener('submit', async event => {
        event.preventDefault();
        clearMessage();
        if (!loginForm.reportValidity()) return;
        const email = document.getElementById('login-email').value.trim();
        const phone = document.getElementById('login-phone').value.trim();
        if (!isValidEgyptianPhone(phone)) {
            showMessage(EGYPTIAN_PHONE_ERROR);
            return;
        }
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
            if (response.status === 429) {
                showMessage('Too many sign-in attempts. Please wait a minute and try again.');
                return;
            }
            if (response.status === 401 || response.status === 404) {
                showMessage('Email or phone number is incorrect. Check them, or create an account.');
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
            if (response.status === 429) {
                showMessage('Too many attempts. Please wait a minute and try again.');
                return;
            }
            if (response.status === 409) {
                showMessage('Unable to create an account with those details. If you already have an account, please sign in.');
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

    function validateSignup() {
        const file = document.getElementById('signup-photo').files[0];
        const phone = document.getElementById('signup-phone').value.trim();
        if (!dateInput.value || dateInput.value > dateInput.max || dateInput.value < '1900-01-01') {
            showMessage('Enter a date of birth between 1900-01-01 and today.');
            return false;
        }
        if (!isValidEgyptianPhone(phone)) {
            showMessage(EGYPTIAN_PHONE_ERROR);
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
