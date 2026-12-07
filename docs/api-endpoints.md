<!-- OWNER: P5 - list b kol el APIs -->

# API endpoints

All patient endpoints require the `CookieAuth` session created by login. Unauthenticated `/api` requests return `401`.

## Authentication

| Method | Route | Description |
| --- | --- | --- |
| POST | `/api/auth/login` | Sign in with JSON `{ "email": "...", "password": "..." }`; sets the auth cookie |
| POST | `/api/auth/logout` | End the current session |
| GET | `/api/auth/me` | Return the signed-in user's ID, name, email, and role |

## Patients

| Method | Route | Description |
| --- | --- | --- |
| POST | `/api/patients` | Create a patient using `multipart/form-data`; returns `201` and a `PatientResponse` |
| GET | `/api/patients?page=1&pageSize=10&search=` | Return a page of patients; `pageSize` is clamped to 1–50, and search matches name, phone, or email |
| GET | `/api/patients/{id}` | Return one patient or `404` |
| PUT | `/api/patients/{id}` | Update a patient using `multipart/form-data`; omit `Photo` to keep the current photo |
| DELETE | `/api/patients/{id}` | Delete the patient and stored photo; returns `204` or `404` |

Patient form fields are `FullName`, `DateOfBirth` (`yyyy-MM-dd`), `Phone`, `Email`, `Gender`, `Address`, and optional `Photo`. Validation failures return `400` JSON with `message` and `errors`; duplicate email returns `409` with the same shape. Photos must be JPG/JPEG, PNG, or WebP and no larger than 2 MB.

## Patient response

```json
{
  "patientId": 1,
  "fullName": "Example Patient",
  "dateOfBirth": "1999-05-17",
  "gender": null,
  "phone": "+1 555 0100",
  "email": null,
  "address": null,
  "photoUrl": "/uploads/patients/0123456789abcdef0123456789abcdef.jpg"
}
```

Paged responses contain `items`, `page`, `pageSize`, `totalCount`, and `totalPages`.
