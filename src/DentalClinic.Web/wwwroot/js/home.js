// OWNER: P5 - (Phase 2) Public landing page contact form

document.addEventListener('DOMContentLoaded', () => {
    const form = document.getElementById('contact-form');
    if (!form) {
        return;
    }

    const submitBtn = document.getElementById('contact-submit-btn');
    const feedbackEl = document.getElementById('contact-feedback');
    const fullNameInput = document.getElementById('contact-fullname');
    const emailInput = document.getElementById('contact-email');
    const phoneInput = document.getElementById('contact-phone');
    const subjectInput = document.getElementById('contact-subject');
    const messageInput = document.getElementById('contact-message');

    form.addEventListener('submit', async event => {
        event.preventDefault();
        clearErrors();

        const payload = {
            fullName: fullNameInput.value.trim(),
            email: emailInput.value.trim(),
            phone: phoneInput.value.trim() || null,
            subject: subjectInput.value.trim() || null,
            message: messageInput.value.trim()
        };

        const errors = validatePayload(payload);
        if (Object.keys(errors).length > 0) {
            displayFieldErrors(errors);
            showFeedback('Please correct the highlighted fields and try again.', 'error');
            return;
        }

        submitBtn.disabled = true;
        submitBtn.textContent = 'Sending...';

        try {
            const response = await fetch('/api/contact', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(payload)
            });

            const contentType = response.headers.get('content-type') || '';
            const data = contentType.includes('application/json')
                ? await response.json().catch(() => null)
                : null;

            if (!response.ok) {
                if (data?.errors) {
                    displayFieldErrors(data.errors);
                }
                showFeedback(data?.message || 'Unable to send your message right now. Please try again.', 'error');
                return;
            }

            form.reset();
            showFeedback('Thank you! Your message has been sent. Our clinic team will get back to you soon.', 'success');
        } catch {
            showFeedback('Unable to connect to the server. Please check your connection and try again.', 'error');
        } finally {
            submitBtn.disabled = false;
            submitBtn.textContent = 'Send Message';
        }
    });

    function validatePayload(payload) {
        const errors = {};

        if (!payload.fullName) {
            errors.fullName = 'Full name is required.';
        } else if (payload.fullName.length > 100) {
            errors.fullName = 'Full name cannot exceed 100 characters.';
        }

        if (!payload.email) {
            errors.email = 'Email is required.';
        } else if (payload.email.length > 100) {
            errors.email = 'Email cannot exceed 100 characters.';
        } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(payload.email)) {
            errors.email = 'Invalid email format.';
        }

        if (payload.phone && payload.phone.length > 20) {
            errors.phone = 'Phone cannot exceed 20 characters.';
        }

        if (payload.subject && payload.subject.length > 150) {
            errors.subject = 'Subject cannot exceed 150 characters.';
        }

        if (!payload.message) {
            errors.message = 'Message is required.';
        } else if (payload.message.length < 10) {
            errors.message = 'Message must be at least 10 characters.';
        } else if (payload.message.length > 2000) {
            errors.message = 'Message cannot exceed 2000 characters.';
        }

        return errors;
    }

    function displayFieldErrors(errors) {
        for (const [key, value] of Object.entries(errors)) {
            const text = Array.isArray(value) ? value.join(' ') : String(value);
            const camelKey = key ? key.charAt(0).toLowerCase() + key.slice(1) : key;
            const target = form.querySelector(`[data-contact-error="${CSS.escape(camelKey)}"]`)
                || form.querySelector(`[data-contact-error="${CSS.escape(key)}"]`);
            if (target) {
                target.textContent = text;
            }
        }
    }

    function clearErrors() {
        form.querySelectorAll('[data-contact-error]').forEach(el => {
            el.textContent = '';
        });
        feedbackEl.hidden = true;
        feedbackEl.textContent = '';
        feedbackEl.classList.remove('contact-feedback--success', 'contact-feedback--error');
    }

    function showFeedback(message, type) {
        feedbackEl.textContent = message;
        feedbackEl.classList.remove('contact-feedback--success', 'contact-feedback--error');
        feedbackEl.classList.add(type === 'success' ? 'contact-feedback--success' : 'contact-feedback--error');
        feedbackEl.hidden = false;
    }
});
