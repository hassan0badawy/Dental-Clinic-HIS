// OWNER: P2 - byb3t el login w y-redirect

document.addEventListener('DOMContentLoaded', () => {
    const form = document.getElementById('login-form');
    const errorBox = document.getElementById('error-box');
    const submitBtn = document.getElementById('submit-btn');

    function showError(message) {
        errorBox.textContent = message;
        errorBox.hidden = false;
    }

    function hideError() {
        errorBox.hidden = true;
        errorBox.textContent = '';
    }

    form.addEventListener('submit', async (e) => {
        e.preventDefault();
        hideError();

        const email = document.getElementById('email').value.trim();
        const password = document.getElementById('password').value;

        if (!email || !password) {
            showError('Please enter both email and password.');
            return;
        }

        submitBtn.disabled = true;
        submitBtn.textContent = 'Signing in...';

        try {
            const response = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                credentials: 'include', // لضمان استقبال وحفظ الـ HttpOnly Cookie
                body: JSON.stringify({ email, password })
            });

            if (response.ok) {
                const data = await response.json().catch(() => null);
                const role = data?.user?.role;
                if (role === 'Admin') {
                    window.location.href = '/pages/admin.html';
                    return;
                }
                if (role === 'Doctor') {
                    window.location.href = '/pages/doctor-home.html';
                    return;
                }
                if (role === 'Staff') {
                    window.location.href = '/pages/staff-home.html';
                    return;
                }

                showError(role === 'Patient'
                    ? 'The patient portal is not available yet. Please contact the clinic.'
                    : 'Your account does not have access to the staff dashboard.');
                return;
            }

            // رسالة عامة لأي خطأ في الدخول (أمان ضد تخمين الإيميلات)
            const data = await response.json().catch(() => null);
            showError(data?.message || 'Invalid email or password.');
        } catch (err) {
            showError('Unable to connect to the server. Please try again.');
        } finally {
            submitBtn.disabled = false;
            submitBtn.textContent = 'Log in';
        }
    });
});