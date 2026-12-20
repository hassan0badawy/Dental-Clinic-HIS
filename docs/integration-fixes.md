<!-- OWNER: P5 - Post-merge integration fixes summary -->

# Post-Merge Integration Fixes

This document records the post-merge cleanup and integration fixes applied after reconciling P1 (`08fb763`) and P3/P5 (`7fa860a`) in merge commit `7cc9e19`.

## Preceding Cleanup (`a824e7c`)

Merge commit `7cc9e19` left stray Markdown code fences (`` ``` ``) at the top and bottom of 4 frontend files. Those fence lines were removed without deleting any application code:

- `src/DentalClinic.Web/wwwroot/css/register.css`
- `src/DentalClinic.Web/wwwroot/js/patients.js`
- `src/DentalClinic.Web/wwwroot/pages/admin.html`
- `src/DentalClinic.Web/wwwroot/pages/profile.html`

---

## Integration Fixes Applied

### 1. Consistent Sidebar Navigation Across Workspace Pages

**Problem:** P3's visit pages (`doctor-home.html`, `my-visits.html`, `visit.html`) and P4's `patient-profile.html` were built in parallel with P1's doctor pages (`doctors.html`, `doctor-profile.html`), so `Doctors Directory` and `Doctor Profile` disappeared from the sidebar depending on which page the user opened.

**Fix:**
- Updated `applyRoleNavigation(user)` in `src/DentalClinic.Web/wwwroot/js/common.js` (`OWNER: P5`) so every workspace page dynamically ensures role-appropriate links exist without duplicating existing static links:
  - **Staff & Doctor:** adds `Doctors Directory` (`/pages/doctors.html`) before `My Profile` if missing.
  - **Doctor:** keeps `My visits` (`/pages/my-visits.html`) and adds `Doctor Profile` (`/pages/doctor-profile.html`) before `My Profile` if missing.
  - **Admin:** adds `Staff & Doctors` (`/pages/staff.html`) and `Doctors Management` (`/pages/doctors.html`) after the first link if missing.
- Updated P3's HTML pages (`OWNER: P3`):
  - `src/DentalClinic.Web/wwwroot/pages/doctor-home.html`: added static `Doctors Directory` and `Doctor Profile` sidebar links above `My Profile` and bumped `common.js` cache key to `?v=phase2-6`.
  - `src/DentalClinic.Web/wwwroot/pages/my-visits.html`: added static `Doctors Directory` and `Doctor Profile` sidebar links above `My Profile` and bumped `common.js` cache key to `?v=phase2-6`.
  - `src/DentalClinic.Web/wwwroot/pages/visit.html`: bumped `common.js` cache key to `?v=phase2-6` so `common.js` injects the matching links for `Admin` or `Doctor`.

### 2. Synced API Endpoints Contract (`docs/api-endpoints.md`)

**Problem:** `docs/api-endpoints.md` still described the temporary stand-in `GET /api/doctors/me` route instead of the merged P1/P3 endpoints.

**Fix:** Updated `docs/api-endpoints.md` (`OWNER: P5`):
- **Role Access Matrix:** added `PUT /api/auth/me`, updated `GET /api/doctors` and `GET /api/doctors/{id}` (`ClinicStaff`), added Admin doctor management routes (`AdminOnly`), updated `GET/PUT /api/doctors/me` (`DoctorOnly`), and added `GET /api/visits/my-doctor` (`Doctor`).
- **Authentication (`/api/auth`):** updated `GET /api/auth/me` fields and added `PUT /api/auth/me` (`AdminOnly`).
- **Doctors (`/api/doctors`):** documented all 8 routes in `DoctorsController.cs` (`GET /api/doctors`, `GET /api/doctors/{id}`, `GET /api/doctors/admin`, `GET /api/doctors/admin/{id}`, `POST /api/doctors`, `PUT /api/doctors/{id}`, `GET /api/doctors/me`, `PUT /api/doctors/me`).
- **Visits & Procedures (`/api/visits`):** added `GET /api/visits/my-doctor` (`Doctor`).

### 3. Unified Accent Color Palette to Clinic Blue (`#087bc1`)

**Problem:** P1's edits introduced teal accents (`#0f766e` / `#115e59`) in `login.css`, `register.css`, and newly added `dashboard.css` classes, splitting the palette from the clinic blue theme (`#087bc1`) in `layout.css` and `dashboard.css`.

**Fix:** Updated teal colors to match the clinic blue palette (`#087bc1` / `#055f99` / `#0ea5e9`) in:
- `src/DentalClinic.Web/wwwroot/css/login.css` (`OWNER: P2`): `:root`, `body` gradient, `.login-orb`, `.form-group input:focus`, `.btn-primary`, and `.btn-primary:hover:not(:disabled)`.
- `src/DentalClinic.Web/wwwroot/css/register.css` (`OWNER: P3`): `.form-panel::before` top accent bar.
- `src/DentalClinic.Web/wwwroot/css/dashboard.css` (`OWNER: P1/P5`): `.quick-action-card:hover`, `.user-initials`, and `.info-banner`.

---

## P4 Files Untouched

Per team ownership rules, **zero P4-owned files were modified**:
- `src/DentalClinic.Web/wwwroot/pages/patient-profile.html` (untouched)
- `src/DentalClinic.Web/wwwroot/pages/patients.html` (untouched)
- `src/DentalClinic.Web/wwwroot/js/patients.js` (untouched)
- `src/DentalClinic.Web/wwwroot/js/patient-profile.js` (untouched)
- `src/DentalClinic.Web/wwwroot/css/patients.css` (untouched)
- `src/DentalClinic.Web/wwwroot/css/patient-profile.css` (untouched)
- `src/DentalClinic.Web/Controllers/PatientsController.Manage.cs` (untouched)
- `src/DentalClinic.Web/Services/PatientManagementService.cs` (untouched)
- `src/DentalClinic.Web/Services/FileService$.cs` (untouched)
- `src/DentalClinic.Web/Controllers/FilesController$.cs` (untouched)

Because `common.js` runs on `patient-profile.html`, users still receive consistent role-appropriate navigation links (`Doctors Directory`, `Doctor Profile`, or `Staff & Doctors` + `Doctors Management`) at runtime without modifying P4's file.

---

## Verification

- **JS syntax (`node --check`):** `OK: common.js`
- **`dotnet build`:** Succeeded — 0 Warning(s), 0 Error(s)
- **`dotnet test --no-build`:** Passed — **80 / 80** (0 failed, 0 skipped, Duration: 10 s)
- **Local run URL:** `http://localhost:5288` (`dotnet run --project src/DentalClinic.Web --no-build --launch-profile http`)
