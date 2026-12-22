// OWNER: P3 - validation + preview el sora + byb3t FormData

document.addEventListener('DOMContentLoaded', async () => {
    const form = document.getElementById('patient-form');
    const submitButton = document.getElementById('submit-patient');
    const message = document.getElementById('form-message');
    const title = document.getElementById('form-title');
    const description = document.getElementById('form-description');
    const eyebrow = document.getElementById('form-eyebrow');
    const photoInput = document.getElementById('photo');
    const photoPreview = document.getElementById('photo-preview');
    const photoPlaceholder = document.getElementById('photo-placeholder');
    const removePhotoBtn = document.getElementById('remove-photo-btn');
    const dateInput = document.getElementById('date-of-birth');
    const params = new URLSearchParams(window.location.search);
    const patientId = Number.parseInt(params.get('id'), 10);
    const editing = Number.isInteger(patientId) && patientId > 0;
    let previewUrl = null;
    let removePhoto = false;

    const today = new Date();
    dateInput.max = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;

    try {
        const user = await window.requireRole(['Staff', 'Admin']);
        if (user.role === 'Admin') {
            document.querySelectorAll('[data-admin-nav]').forEach(el => {
                el.hidden = false;
            });
            document.querySelectorAll('[data-staff-only-nav]').forEach(el => {
                el.hidden = true;
                el.classList.remove('is-active');
            });
            const patientsLink = document.getElementById('nav-register-patients-link');
            if (patientsLink) {
                patientsLink.classList.add('is-active');
            }
            const brandLink = document.getElementById('register-brand-link');
            const brandSub = document.getElementById('register-brand-subtitle');
            if (brandLink) {
                brandLink.href = '/pages/admin.html';
            }
            if (brandSub) {
                brandSub.textContent = 'Admin Portal';
            }
        }
        if (editing) {
            await loadPatient();
        }
    } catch (error) {
        showMessage(error.message || 'Unable to load the patient form.', 'error');
    }

    photoInput.addEventListener('change', () => {
        clearFieldError('Photo');
        const file = photoInput.files[0];
        if (!file) {
            if (!editing) {
                clearPreview();
            }
            return;
        }

        const photoError = validatePhoto(file);
        if (photoError) {
            setFieldError('Photo', photoError);
            photoInput.value = '';
            return;
        }

        if (previewUrl) {
            URL.revokeObjectURL(previewUrl);
        }
        previewUrl = URL.createObjectURL(file);
        removePhoto = false;
        showPreview(previewUrl);
    });

    if (removePhotoBtn) {
        removePhotoBtn.addEventListener('click', () => {
            photoInput.value = '';
            clearFieldError('Photo');
            if (previewUrl) {
                URL.revokeObjectURL(previewUrl);
                previewUrl = null;
            }
            if (editing) {
                removePhoto = true;
            }
            clearPreview();
        });
    }

    form.addEventListener('input', event => {
        if (event.target.name) {
            clearFieldError(event.target.name);
        }
        message.hidden = true;
    });

    form.addEventListener('submit', async event => {
        event.preventDefault();
        clearErrors();
        const errors = validateForm();
        if (Object.keys(errors).length > 0) {
            displayErrors(errors);
            return;
        }

        const formData = new FormData(form);
        if (!photoInput.files.length) {
            formData.delete('Photo');
        }
        if (editing && removePhoto && !photoInput.files.length) {
            formData.set('RemovePhoto', 'true');
        } else {
            formData.delete('RemovePhoto');
        }
        submitButton.disabled = true;
        setSubmitLabel(editing ? 'Saving changes...' : 'Saving patient...');

        try {
            const savedPatient = await window.apiFetch(
                editing ? `/api/patients/${patientId}` : '/api/patients',
                {
                    method: editing ? 'PUT' : 'POST',
                    body: formData
                }
            );
            window.sessionStorage.setItem(
                'clinicToast',
                editing ? 'Patient details updated.' : 'Patient registered successfully.'
            );

            let returnPage = Number.parseInt(params.get('returnPage'), 10) || 1;
            if (!editing) {
                const pageResult = await window.apiFetch('/api/patients?page=1&pageSize=50');
                returnPage = Math.max(pageResult.totalPages, 1);
            }
            const destination = `/pages/patients.html?page=${returnPage}`;
            if (editing && savedPatient.photoUrl) {
                window.sessionStorage.setItem('updatedPatientPhoto', `${savedPatient.patientId}`);
            }
            window.location.assign(destination);
        } catch (error) {
            if (error.data?.errors) {
                displayErrors(error.data.errors);
            }
            showMessage(error.message || 'Unable to save the patient.', 'error');
        } finally {
            submitButton.disabled = false;
            setSubmitLabel(editing ? 'Save changes' : 'Save patient');
        }
    });

    async function loadPatient() {
        title.textContent = 'Edit patient';
        description.textContent = 'Review the patient details and save any updates.';
        eyebrow.textContent = 'PATIENT RECORDS · EDIT PROFILE';
        setSubmitLabel('Save changes');
        document.title = 'Edit patient — Dental Clinic HIS';
        try {
            const patient = await window.apiFetch(`/api/patients/${patientId}`);
            document.getElementById('full-name').value = patient.fullName || '';
            dateInput.value = patient.dateOfBirth || '';
            document.getElementById('phone').value = patient.phone || '';
            document.getElementById('email').value = patient.email || '';
            document.getElementById('gender').value = patient.gender || '';
            document.getElementById('address').value = patient.address || '';
            if (patient.photoUrl?.startsWith('/uploads/patients/')) {
                showPreview(`${patient.photoUrl}?v=${Date.now()}`);
            }
        } catch (error) {
            showMessage(error.message || 'Patient not found.', 'error');
            form.querySelectorAll('input, select, textarea, button[type="submit"]').forEach(control => {
                control.disabled = true;
            });
        }
    }

    function validateForm() {
        const errors = {};
        const fullName = document.getElementById('full-name').value.trim();
        const date = dateInput.value;
        const phone = document.getElementById('phone').value.trim();
        const email = document.getElementById('email').value.trim();
        const gender = document.getElementById('gender').value.trim();
        const address = document.getElementById('address').value.trim();

        if (fullName.length < 2 || fullName.length > 100) {
            errors.FullName = 'Full name must be between 2 and 100 characters.';
        }
        if (!date || date < '1900-01-01' || date > dateInput.max) {
            errors.DateOfBirth = 'Enter a date of birth between 1900-01-01 and today.';
        }
        if (!phone || phone.length > 20 || !/^[0-9+() -]+$/.test(phone)) {
            errors.Phone = 'Enter a valid phone number (up to 20 characters).';
        }
        if (!email || email.length > 100 || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
            errors.Email = 'Enter a valid email address (maximum 100 characters).';
        }
        if (!gender) {
            errors.Gender = 'Please select a gender.';
        } else if (gender.length > 10) {
            errors.Gender = 'Gender must be 10 characters or fewer.';
        }
        if (address.length > 255) {
            errors.Address = 'Address must be 255 characters or fewer.';
        }
        if (photoInput.files.length) {
            const photoError = validatePhoto(photoInput.files[0]);
            if (photoError) {
                errors.Photo = photoError;
            }
        }
        return errors;
    }

    function validatePhoto(file) {
        const extension = file.name.split('.').pop().toLowerCase();
        const typeByExtension = {
            jpg: 'image/jpeg',
            jpeg: 'image/jpeg',
            png: 'image/png',
            webp: 'image/webp'
        };
        if (!typeByExtension[extension] || file.type !== typeByExtension[extension]) {
            return 'Choose a JPG, PNG, or WebP image.';
        }
        if (file.size === 0 || file.size > 2 * 1024 * 1024) {
            return 'The photo must be between 1 byte and 2 MB.';
        }
        return '';
    }

    function findErrorElement(field) {
        const direct = document.querySelector(`[data-error-for="${CSS.escape(field)}"]`);
        if (direct) return direct;
        const lower = field.toLowerCase();
        return [...document.querySelectorAll('[data-error-for]')].find(el => el.dataset.errorFor.toLowerCase() === lower) || null;
    }

    function displayErrors(errors) {
        for (const [field, messages] of Object.entries(errors)) {
            const text = Array.isArray(messages) ? messages.join(' ') : String(messages);
            const knownField = findErrorElement(field);
            if (knownField) {
                knownField.textContent = text;
            } else {
                showMessage(text, 'error');
            }
        }
    }

    function setFieldError(field, text) {
        const element = document.querySelector(`[data-error-for="${CSS.escape(field)}"]`);
        if (element) {
            element.textContent = text;
        }
    }

    function clearFieldError(field) {
        const element = document.querySelector(`[data-error-for="${CSS.escape(field)}"]`);
        if (element) {
            element.textContent = '';
        }
    }

    function clearErrors() {
        document.querySelectorAll('.field-error').forEach(element => {
            element.textContent = '';
        });
        message.hidden = true;
        message.textContent = '';
    }

    function showMessage(text, type) {
        message.textContent = text;
        message.className = `form-message form-message--${type}`;
        message.hidden = false;
    }

    function showPreview(source) {
        photoPreview.src = source;
        photoPreview.hidden = false;
        photoPlaceholder.hidden = true;
        if (removePhotoBtn) {
            removePhotoBtn.hidden = false;
        }
    }

    function clearPreview() {
        photoPreview.removeAttribute('src');
        photoPreview.hidden = true;
        photoPlaceholder.hidden = false;
        if (removePhotoBtn) {
            removePhotoBtn.hidden = true;
        }
    }

    function setSubmitLabel(text) {
        const label = submitButton.querySelector('span');
        if (label) {
            label.textContent = text;
        } else {
            submitButton.textContent = text;
        }
    }
});
