// OWNER: P3 - validation + preview el sora + byb3t FormData

document.addEventListener('DOMContentLoaded', () => {
    const MAX_PHOTO_BYTES = 5 * 1024 * 1024; // 5 MB
    const ALLOWED_TYPES = ['image/jpeg', 'image/png', 'image/webp'];
    const ALLOWED_EXTENSIONS = ['.jpg', '.jpeg', '.png', '.webp'];

    const form = document.getElementById('register-form');
    const errorBox = document.getElementById('error-box');
    const successBox = document.getElementById('success-box');
    const submitBtn = document.getElementById('submit-btn');
    const resetBtn = document.getElementById('reset-btn');
    const logoutBtn = document.getElementById('logout-btn');
    const userInfo = document.getElementById('user-info');

    const fullNameInput = document.getElementById('fullName');
    const dobInput = document.getElementById('dateOfBirth');
    const phoneInput = document.getElementById('phone');
    const genderSelect = document.getElementById('gender');
    const emailInput = document.getElementById('email');
    const addressInput = document.getElementById('address');

    const photoInput = document.getElementById('photo');
    const photoPreview = document.getElementById('photo-preview');
    const photoPlaceholder = document.getElementById('photo-placeholder');
    const photoFilename = document.getElementById('photo-filename');
    const removePhotoBtn = document.getElementById('remove-photo-btn');

    let currentPreviewUrl = null;

    // Set max selectable Date of Birth to today (YYYY-MM-DD)
    const todayIso = new Date().toISOString().split('T')[0];
    dobInput.max = todayIso;

    function showError(message) {
        errorBox.textContent = message;
        errorBox.hidden = false;
        successBox.hidden = true;
    }

    function hideAlerts() {
        errorBox.hidden = true;
        errorBox.textContent = '';
        successBox.hidden = true;
        successBox.replaceChildren();
    }

    function showSuccess(patient) {
        errorBox.hidden = true;
        successBox.replaceChildren();

        if (patient.photoUrl) {
            const img = document.createElement('img');
            img.src = patient.photoUrl;
            img.alt = patient.fullName;
            img.className = 'success-thumb';
            successBox.appendChild(img);
        }

        const textWrapper = document.createElement('div');
        const title = document.createElement('strong');
        title.textContent = 'Patient registered successfully!';
        const details = document.createElement('div');
        details.textContent = `ID #${patient.patientId} — ${patient.fullName} (${patient.phone})`;

        textWrapper.appendChild(title);
        textWrapper.appendChild(details);
        successBox.appendChild(textWrapper);
        successBox.hidden = false;
    }

    function clearPhotoPreview() {
        if (currentPreviewUrl) {
            URL.revokeObjectURL(currentPreviewUrl);
            currentPreviewUrl = null;
        }
        photoInput.value = '';
        photoPreview.src = '';
        photoPreview.hidden = true;
        photoPlaceholder.hidden = false;
        photoFilename.textContent = '';
        removePhotoBtn.hidden = true;
    }

    function validatePhotoFile(file) {
        if (file.size === 0) {
            return 'The selected photo is empty.';
        }
        if (file.size > MAX_PHOTO_BYTES) {
            return 'Photo size must not exceed 5 MB.';
        }
        const lowerName = file.name.toLowerCase();
        const hasValidExt = ALLOWED_EXTENSIONS.some((ext) => lowerName.endsWith(ext));
        if (!hasValidExt || !ALLOWED_TYPES.includes(file.type)) {
            return 'Only JPG, JPEG, PNG, and WEBP images are allowed.';
        }
        return null;
    }

    async function checkAuth() {
        try {
            const response = await fetch('/api/auth/me', {
                method: 'GET',
                credentials: 'include'
            });

            if (response.status === 401) {
                window.location.href = '/pages/login.html';
                return;
            }

            if (response.ok) {
                const user = await response.json();
                userInfo.textContent = `${user.fullName} (${user.role})`;
            }
        } catch {
            userInfo.textContent = 'Offline';
        }
    }

    photoInput.addEventListener('change', () => {
        hideAlerts();
        const file = photoInput.files?.[0];
        if (!file) {
            clearPhotoPreview();
            return;
        }

        const photoError = validatePhotoFile(file);
        if (photoError) {
            clearPhotoPreview();
            showError(photoError);
            return;
        }

        if (currentPreviewUrl) {
            URL.revokeObjectURL(currentPreviewUrl);
        }

        currentPreviewUrl = URL.createObjectURL(file);
        photoPreview.src = currentPreviewUrl;
        photoPreview.hidden = false;
        photoPlaceholder.hidden = true;
        photoFilename.textContent = `${file.name} (${(file.size / 1024).toFixed(1)} KB)`;
        removePhotoBtn.hidden = false;
    });

    removePhotoBtn.addEventListener('click', () => {
        clearPhotoPreview();
    });

    resetBtn.addEventListener('click', () => {
        form.reset();
        clearPhotoPreview();
        hideAlerts();
    });

    logoutBtn.addEventListener('click', async () => {
        try {
            await fetch('/api/auth/logout', {
                method: 'POST',
                credentials: 'include'
            });
        } finally {
            window.location.href = '/pages/login.html';
        }
    });

    function extractApiError(data) {
        if (!data) return 'Unable to register patient. Please check the form and try again.';
        if (data.message) return data.message;
        if (data.errors && typeof data.errors === 'object') {
            const messages = Object.values(data.errors).flat().filter(Boolean);
            if (messages.length > 0) return messages.join(' ');
        }
        return data.title || 'Unable to register patient.';
    }

    form.addEventListener('submit', async (e) => {
        e.preventDefault();
        hideAlerts();

        const fullName = fullNameInput.value.trim();
        const dateOfBirth = dobInput.value;
        const phone = phoneInput.value.trim();
        const gender = genderSelect.value.trim();
        const email = emailInput.value.trim();
        const address = addressInput.value.trim();
        const photoFile = photoInput.files?.[0] || null;

        if (fullName.length < 2 || fullName.length > 100) {
            showError('Full name must be between 2 and 100 characters.');
            fullNameInput.focus();
            return;
        }

        if (!dateOfBirth) {
            showError('Date of birth is required.');
            dobInput.focus();
            return;
        }

        if (dateOfBirth > todayIso || dateOfBirth < '1900-01-01') {
            showError('Please enter a valid date of birth (not in the future).');
            dobInput.focus();
            return;
        }

        if (!phone || phone.length > 20) {
            showError('Phone number is required (max 20 characters).');
            phoneInput.focus();
            return;
        }

        if (email && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
            showError('Please enter a valid email address.');
            emailInput.focus();
            return;
        }

        if (photoFile) {
            const photoError = validatePhotoFile(photoFile);
            if (photoError) {
                showError(photoError);
                return;
            }
        }

        const formData = new FormData();
        formData.append('fullName', fullName);
        formData.append('dateOfBirth', dateOfBirth);
        formData.append('phone', phone);
        if (gender) formData.append('gender', gender);
        if (email) formData.append('email', email);
        if (address) formData.append('address', address);
        if (photoFile) formData.append('photo', photoFile);

        submitBtn.disabled = true;
        submitBtn.textContent = 'Registering...';

        try {
            const response = await fetch('/api/patients', {
                method: 'POST',
                credentials: 'include',
                body: formData
            });

            if (response.status === 401) {
                window.location.href = '/pages/login.html';
                return;
            }

            const data = await response.json().catch(() => null);

            if (response.ok && data?.patient) {
                form.reset();
                clearPhotoPreview();
                showSuccess(data.patient);
                return;
            }

            showError(extractApiError(data));
        } catch {
            showError('Unable to connect to the server. Please make sure the app is running.');
        } finally {
            submitBtn.disabled = false;
            submitBtn.textContent = 'Register Patient';
        }
    });

    checkAuth();
});
