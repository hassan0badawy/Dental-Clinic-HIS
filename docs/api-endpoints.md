<!-- OWNER: P5 - Complete Phase 1 + Phase 2 API endpoints contract -->

# API Endpoints

Staff endpoints require the `CookieAuth` session created by `/api/auth/login`. Patient portal endpoints use the same cookie scheme after `/api/patient-auth/login` or `/api/patient-auth/register`.
- Unauthenticated `/api/*` requests return `401 Unauthorized`.
- Authenticated requests lacking the required role return `403 Forbidden`.
- Patient authentication requests are limited to five per minute per IP; a hidden honeypot is also checked.

## Standard Error Format

Validation (`400`) and conflict (`409`) responses use a consistent JSON envelope:

```json
{
  "message": "Please correct the submitted fields.",
  "errors": {
    "email": ["Invalid email format."]
  }
}
```

## Role Access Matrix

| Endpoint Group | Anonymous | Patient | Staff | Doctor | Admin |
| --- | --- | --- | --- | --- | --- |
| `POST /api/auth/login`, `POST /api/auth/logout` | Allow | Allow | Allow | Allow | Allow |
| `POST /api/patient-auth/login`, `POST /api/patient-auth/register` | Allow | Allow | Allow | Allow | Allow |
| `GET /api/auth/me` | 401 | Allow | Allow | Allow | Allow |
| `PUT /api/auth/me` | 401 | 403 | 403 | 403 | Allow |
| `POST /api/contact` | Allow | Allow | Allow | Allow | Allow |
| `/api/users/*` | 401 | 403 | 403 | 403 | Allow |
| `GET /api/doctors`, `GET /api/doctors/{id}` | 401 | 403 | Allow | Allow | Allow |
| `/api/doctors/admin/*`, `POST /api/doctors`, `PUT /api/doctors/{id}` | 401 | 403 | 403 | 403 | Allow |
| `GET /api/doctors/me`, `PUT /api/doctors/me` | 401 | 403 | 403 | Allow | 403 |
| `GET /api/visits/my-doctor`, `GET /api/visits/mine` | 401 | 403 | 403 | Allow | 403 |
| `/api/patients/*`, `/api/files/*` | 401 | 403 | Allow | Allow | Allow |
| `/api/visits/*` | 401 | 403 | Allow | Allow | Allow |
| `/api/admin/*` | 401 | 403 | 403 | 403 | Allow |

## Appointments (`/api/appointments`)

All staff appointment endpoints require authentication. Admin and Staff may book and manage any appointment. Doctors may view and manage only their own appointments. Patients use the separate patient portal endpoints below.

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/appointments?doctorId=&patientId=&from=&to=&status=&page=&pageSize=` | Authenticated | Paged appointment list; doctors are automatically restricted to their own appointments |
| `GET` | `/api/appointments/{id}` | Admin, Staff, own Doctor | Get one appointment |
| `POST` | `/api/appointments` | Admin, Staff | Book `{ patientId, doctorId, startTime, durationMinutes, notes }` |
| `PUT` | `/api/appointments/{id}/reschedule` | Admin, Staff, own Doctor | Reschedule `{ startTime, durationMinutes }` |
| `POST` | `/api/appointments/{id}/cancel` | Admin, Staff, own Doctor | Soft-cancel a booked appointment |
| `PATCH` | `/api/appointments/{id}/status` | Admin, Staff, own Doctor | Set a booked appointment to `Completed` or `NoShow` |
| `POST` | `/api/appointments/{id}/resync` | Admin, Staff | Retry Google Calendar synchronization |
| `GET` | `/api/doctors/{doctorId}/availability?date=YYYY-MM-DD` | Admin, Staff, Doctor | Return free UTC slots for the requested clinic date |

## Patient Portal (`/api/patient-auth`, `/api/patient-portal`)

Patient sign-in uses an email and phone match against the patient record. Phone comparison removes punctuation and normalizes Egyptian `+20` and `0020` prefixes to a leading `0`. This is a simplified mechanism, not production-grade authentication; production deployments should use an email OTP or equivalent verified sign-in.

The patient ID is read only from the signed-in cookie's `PatientId` claim. Patient request bodies do not accept a patient ID. Patients can only access their own profile, appointments, visit history, and files. Patient visit responses omit internal clinical/follow-up/procedure notes and staff identifiers; file responses omit uploader and patient identifiers. Appointment responses omit notes, doctor email, calendar IDs, and calendar synchronization details. File downloads verify ownership and return `404` for another patient's file. Staff endpoints return `403` for a Patient session.

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/patient-auth/login` | Public, 5/minute/IP | Sign in with `{ email, phone, website }`; `website` is a hidden honeypot |
| `POST` | `/api/patient-auth/register` | Public, 5/minute/IP | Create a patient profile using multipart form fields and sign in; duplicate email returns a generic `409` |
| `GET` | `/api/patient-portal/me` | Patient | Own details and photo |
| `PUT` | `/api/patient-portal/me` | Patient | Update own profile using multipart form fields; duplicate email returns a generic `409` |
| `GET` | `/api/patient-portal/visits` | Patient | Own visit history, excluding internal clinical notes and superseded versions |
| `GET` | `/api/patient-portal/files` | Patient | Metadata for the patient's own files |
| `GET` | `/api/patient-portal/files/{fileId}/download?inline=true` | Patient | View or download a file after verifying it belongs to the signed-in patient |
| `GET` | `/api/patient-portal/doctors` | Patient | Active doctors' names and specialties only |
| `GET` | `/api/patient-portal/doctors/{doctorId}/availability?date=YYYY-MM-DD&durationMinutes=` | Patient | Free UTC slots |
| `GET` | `/api/patient-portal/appointments` | Patient | Own appointments only, using a patient-safe response |
| `GET` | `/api/patient-portal/appointments/{appointmentId}` | Patient | One of the patient's own appointments |
| `POST` | `/api/patient-portal/appointments` | Patient | Book `{ doctorId, startTime, durationMinutes }` |
| `PUT` | `/api/patient-portal/appointments/{appointmentId}/reschedule` | Patient | Reschedule an owned appointment with its current doctor |
| `POST` | `/api/patient-portal/appointments/{appointmentId}/cancel` | Patient | Cancel an owned booked appointment |

Bookings and reschedules allow at most two `Booked` appointments per patient per Africa/Cairo calendar day, and those appointments must be with different doctors. Cancelled appointments do not count. Overlapping patient appointments and double-booking a doctor are rejected.

Registration fields match the staff patient form: `FullName`, `DateOfBirth`, `Phone`, required `Email`, `Gender`, optional `Address`, and optional `Photo` (JPG/JPEG, PNG, or WebP up to 2 MB). Profile updates accept those same profile fields plus `RemovePhoto`; the patient ID is always taken from the cookie. `Website` is the hidden registration honeypot field.
| `POST` | `/api/appointments/{id}/resync` | Admin, Staff, Doctor (own) | Retry calendar sync (cancelled appointments: delete the event) |
| `GET` | `/api/doctors/{doctorId}/availability?date=YYYY-MM-DD` | Authenticated | Return free UTC slots for the requested clinic date |

## Authentication (`/api/auth`)

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/auth/login` | Public | Sign in with `{ "email", "password" }`; sets `DentalClinic.Auth` HttpOnly cookie |
| `POST` | `/api/auth/logout` | Public | Sign out and clear the session cookie |
| `GET` | `/api/auth/me` | Authenticated | Return the signed-in profile; patient sessions receive their patient ID, name, email, phone, and role |
| `PUT` | `/api/auth/me` | AdminOnly | Update the signed-in Admin's own `fullName`, `phone`, and `address` |

## Staff & Doctor Account Management (`/api/users`)

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/users` | Admin | Create a `Doctor` or `Staff` account (auto-creates `Doctor` profile for doctors) |
| `GET` | `/api/users` | Admin | List all `Doctor` and `Staff` accounts |
| `GET` | `/api/users/{id}` | Admin | Get one account by ID |
| `PUT` | `/api/users/{id}` | Admin | Update account details |
| `PATCH` | `/api/users/{id}/status` | Admin | Activate or deactivate an account (`{ "isActive": true/false }`) |

## Doctors (`/api/doctors`)

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/doctors` | ClinicStaff | List doctor profiles (`DoctorResponse[]`); Admins also see inactive doctors |
| `GET` | `/api/doctors/{id}` | ClinicStaff | Get one doctor profile by `doctorId` (`DoctorResponse`) or `404` |
| `GET` | `/api/doctors/admin` | AdminOnly | List all doctors including `calendarId` and inactive accounts (`AdminDoctorResponse[]`) |
| `GET` | `/api/doctors/admin/{id}` | AdminOnly | Get one doctor with admin fields (`AdminDoctorResponse`) or `404` |
| `POST` | `/api/doctors` | AdminOnly | Create a Doctor user account and linked `Doctor` profile transactionally (`201`, `400`, or `409`) |
| `PUT` | `/api/doctors/{id}` | AdminOnly | Update a Doctor account and profile including `specialty`, `bio`, `calendarId`, and `isActive` |
| `GET` | `/api/doctors/me` | DoctorOnly | Return the signed-in doctor's full `DoctorResponse` profile (`404` if missing) |
| `PUT` | `/api/doctors/me` | DoctorOnly | Update the signed-in doctor's own `specialty` and `bio` |

## Patients (`/api/patients`)

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/patients` | Admin, Doctor, Staff | Create a patient (`multipart/form-data`); returns `201` + `PatientResponse` |
| `GET` | `/api/patients?page=1&pageSize=10&search=` | Admin, Doctor, Staff | Paged list of patients (`pageSize` clamped 1–50; matches name, phone, email) |
| `GET` | `/api/patients/{id}` | Admin, Doctor, Staff | Return one patient or `404` |
| `PUT` | `/api/patients/{id}` | Admin, Doctor, Staff | Update a patient (`multipart/form-data`); omit `Photo` to keep existing |
| `DELETE` | `/api/patients/{id}` | Admin, Doctor, Staff | Delete patient and stored photo (`204` or `404`) |

Patient form fields: `FullName`, `DateOfBirth` (`yyyy-MM-dd`), `Phone`, `Email`, `Gender`, `Address`, optional `Photo` (JPG/JPEG, PNG, or WebP, max 2 MB).

## Visits & Procedures (`/api/visits`)

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/patients/{patientId}/visits` | Admin, Doctor, Staff | Patient's visit history, newest first |
| `GET` | `/api/visits/my-doctor` | Doctor | Return `{ "doctorId" }` linked to the signed-in doctor account (used by visit forms) |
| `GET` | `/api/visits/mine` | Doctor | Signed-in doctor's profile info and visits |
| `GET` | `/api/visits/{id}` | Admin, Doctor, Staff | Single visit with procedures |
| `POST` | `/api/visits` | Admin, Doctor | Create a visit (doctors are locked to their own `doctorId`) |
| `PUT` | `/api/visits/{id}` | Admin, Doctor (own) | Update an `InProgress` visit |
| `POST` | `/api/visits/{id}/amend` | Admin, Doctor (own) | Create a new version of a `Completed`/`Cancelled` visit (preserves history) |
| `PATCH` | `/api/visits/{id}/status` | Admin, Doctor (own) | Transition visit status (`{ "status": "Completed" \| "Cancelled" }`) |

## Patient files and profile

All endpoints require an Admin, Doctor, or Staff account. Files are stored outside `wwwroot` and served through the API.

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/patients/{id}/profile` | Clinic staff | Patient details, appointment history, visit history, and file metadata in one response |
| `GET` | `/api/patients/{id}/files` | Clinic staff | List the patient's files, newest first |
| `POST` | `/api/patients/{id}/files` | Clinic staff | Upload multipart form data with `File`, optional `Category`, `VisitId`, and `Description` |
| `GET` | `/api/files/{id}/download` | Clinic staff | Download a file; add `?inline=true` to view it in the browser |
| `DELETE` | `/api/files/{id}` | Admin or uploader | Delete the file record and its stored content |

Uploads accept PDF, JPG/JPEG, PNG, and WebP up to 10 MB. Categories are `Scan`, `Report`, `Referral`, and `Other`. A supplied visit must belong to the same patient. An upload returns `201`, invalid input returns `400`, and an unauthorized deletion returns `403`.

## Public Contact Form (`/api/contact`)

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/contact` | Public | Submit an inquiry; returns `201` + `ContactMessageResponse` or `400` `{ message, errors }` |

Request body:
```json
{
  "fullName": "Nadia Samir",
  "email": "nadia@example.test",
  "phone": "01012345678",
  "subject": "Braces consultation",
  "message": "Hello, I would like to ask about orthodontic consultation hours."
}
```

## Admin Dashboard Analytics & Contact Inbox (`/api/admin`)

All `/api/admin/*` endpoints require `Role = Admin`.

### Analytics

| Method | Route | Description |
| --- | --- | --- |
| `GET` | `/api/admin/stats?months=12` | Full `DashboardStatsResponse` (totals, appointments by status, monthly completed visits, doctor workload) |
| `GET` | `/api/admin/stats/appointments` | Array of `{ status, count }` covering all statuses (`Booked`, `Completed`, `Cancelled`, `NoShow`) |
| `GET` | `/api/admin/stats/visits/monthly?months=12` | Contiguous array of `{ year, month, label, count }` (`months` clamped 1–24); excludes superseded visit amendments |
| `GET` | `/api/admin/stats/doctors/workload` | Array of `{ doctorId, doctorName, specialty, isActive, totalAppointments, upcomingAppointments, completedVisits, inProgressVisits }` |

### Contact Messages Inbox

| Method | Route | Description |
| --- | --- | --- |
| `GET` | `/api/admin/messages?page=1&pageSize=10&isRead=&search=` | Paged contact messages (`PagedResult<ContactMessageResponse>`), newest first |
| `GET` | `/api/admin/messages/{id}` | Single contact message or `404` |
| `PATCH` | `/api/admin/messages/{id}/read` | Mark message read/unread (`{ "isRead": true/false }`) |
| `DELETE` | `/api/admin/messages/{id}` | Delete message (`204` or `404`) |

## Paged Response Envelope

```json
{
  "items": [],
  "page": 1,
  "pageSize": 10,
  "totalCount": 0,
  "totalPages": 0
}
```

## Visit source rules

- `POST /api/visits` accepts `visitSource` (`Scheduled` | `WalkIn`); when omitted it is derived from `appointmentId`.
- `Scheduled` needs an appointment with the same patient and doctor, not cancelled or no-show, with no other visit.
- `WalkIn` must not send `appointmentId`.
- An appointment that has a visit cannot be rescheduled, cancelled or marked no-show.
- `POST /api/appointments` is also allowed for doctors, on their own calendar only.
- Appointment responses include `visitId` when a visit exists.
