// Patient profile files. The API enforces access and deletion permissions.
document.addEventListener('DOMContentLoaded', async () => {
    const form = document.getElementById('patient-file-form');
    if (!form) return;

    const patientId = Number(new URLSearchParams(location.search).get('id'));
    const status = document.getElementById('patient-file-status');
    const list = document.getElementById('patient-file-list');
    const count = document.getElementById('file-count');
    const visitSelect = document.getElementById('file-visit');
    const submit = form.querySelector('button[type="submit"]');
    let user;

    function message(text, error = false) {
        status.textContent = text;
        status.className = error ? 'status-message status-message--error' : 'status-message';
    }

    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }

    function render(files) {
        list.replaceChildren();
        count.textContent = String(files.length);
        count.hidden = false;
        if (!files.length) {
            list.append(element('p', 'empty-state', 'No files have been uploaded yet.'));
            return;
        }
        for (const file of files) {
            const row = element('article', 'patient-files__item');
            const details = element('div');
            details.append(element('strong', null, file.fileName));
            const size = `${Math.max(1, Math.ceil(file.sizeBytes / 1024))} KB`;
            const date = new Date(file.uploadedAt).toLocaleDateString();
            details.append(element('p', 'muted', `${file.category} · ${size} · ${date}${file.uploadedByName ? ` · ${file.uploadedByName}` : ''}`));
            if (file.description) details.append(element('p', null, file.description));
            const actions = element('div', 'patient-files__actions');
            const view = element('a', 'button button--secondary button--small', 'View');
            view.href = `/api/files/${file.fileId}/download?inline=true`;
            view.target = '_blank';
            view.rel = 'noopener';
            const download = element('a', 'button button--secondary button--small', 'Download');
            download.href = `/api/files/${file.fileId}/download`;
            actions.append(view, download);
            if (user.role === 'Admin' || (file.uploadedByUserId != null && file.uploadedByUserId === user.userId)) {
                const remove = element('button', 'button button--danger button--small', 'Delete');
                remove.type = 'button';
                remove.addEventListener('click', async () => {
                    if (!await window.confirmDialog(`Delete ${file.fileName}?`)) return;
                    remove.disabled = true;
                    try {
                        await window.apiFetch(`/api/files/${file.fileId}`, { method: 'DELETE' });
                        await refresh();
                        message('File deleted.');
                    } catch (error) {
                        message(error.message || 'Unable to delete file.', true);
                        remove.disabled = false;
                    }
                });
                actions.append(remove);
            }
            row.append(details, actions);
            list.append(row);
        }
    }

    async function refresh() {
        render(await window.apiFetch(`/api/patients/${patientId}/files`));
    }

    if (!Number.isSafeInteger(patientId) || patientId <= 0) {
        message('A valid patient ID is required.', true);
        submit.disabled = true;
        return;
    }
    try {
        const [currentUser, profile] = await Promise.all([window.patientProfileUser, window.patientProfilePromise]);
        user = currentUser;
        if (!profile || !user) throw new Error('Unable to load patient profile.');
        if (user.role === 'Staff') {
            const visitWrap = visitSelect.closest('label');
            if (visitWrap) visitWrap.hidden = true;
        } else {
            for (const visit of profile.visits) {
                const option = element('option', null, `Visit #${visit.visitId} · ${new Date(visit.visitDate).toLocaleDateString()}`);
                option.value = String(visit.visitId);
                visitSelect.append(option);
            }
        }
        render(profile.files);
    } catch (error) {
        message(error.message || 'Unable to load files.', true);
        submit.disabled = true;
        return;
    }

    form.addEventListener('submit', async event => {
        event.preventDefault();
        const data = new FormData(form);
        const file = data.get('File');
        if (!file || !file.size || file.size > 10 * 1024 * 1024) {
            message('Choose a file no larger than 10 MB.', true);
            return;
        }
        if (!data.get('VisitId')) data.delete('VisitId');
        submit.disabled = true;
        message('Uploading file...');
        try {
            await window.apiFetch(`/api/patients/${patientId}/files`, { method: 'POST', body: data });
            form.reset();
            await refresh();
            message('File uploaded.');
        } catch (error) {
            const details = error.data?.errors;
            message(details ? Object.values(details).flat().join(' ') : error.message || 'Unable to upload file.', true);
        } finally {
            submit.disabled = false;
        }
    });
});
