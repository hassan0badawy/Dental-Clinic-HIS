<!-- OWNER: P5 - el workflow bta3 el dental clinic w el roles -->

## Visit flow (Phase 2)

1. **Find the patient** – Doctor dashboard / Patients list -> *Profile*.
2. **Patient profile has two tabs**: *Overview* (photo + details) and *Visit history* (deep link: `patient-profile.html?id=5#visits`).
3. **New visit** – the *+ New visit* button in the profile header opens the visit form.
   - A **Doctor** records the visit under **their own name only** (the doctor field is locked; the API enforces it).
   - An **Admin** can choose any doctor. **Staff** can only read.
4. **Save visit** keeps it *In progress* (editable). **Save & complete** (with a confirm dialog) locks it.
5. After saving, the user lands on the patient's **Visit history** tab with the new visit highlighted.
6. **Editing rules** – other doctors can read every visit in the history, but only the treating doctor (or an Admin) can edit, complete or cancel it.

## Amending a completed / cancelled visit

A completed or cancelled visit is **never edited or deleted** (the medical record must stay trustworthy).
To correct it, the treating doctor (or an Admin) presses **Amend**:

1. A form opens, pre-filled with the old visit. The doctor changes what is wrong and must write a **reason for the amendment**.
2. Saving creates a **new visit (version 2, 3, ...)** linked to the old one (`PreviousVisitId`). The old visit is not changed.
3. The patient's Visit history shows the latest version, with the older versions folded under **Previous versions**.
4. A visit can be amended only once; to correct it again, amend its latest version.
5. The doctor dashboard, *My visits* and the statistics count only the latest version, so nothing is counted twice.
