<!-- OWNER: P5 - Test cases and verified execution results -->

# Test Cases & Verification Results

Run all automated tests from the repository root with:

```powershell
dotnet test
```

Latest verified run (`.NET 11.0`, `DentalClinic.Tests`): **64 passed, 0 failed, 0 skipped**.

## Integration Tests (`tests/DentalClinic.Tests/Integration/`)

Integration tests boot the full ASP.NET Core HTTP pipeline via `WebApplicationFactory<Program>` backed by an isolated in-memory SQLite relational database (`CustomWebApplicationFactory`).

### Admin Dashboard Analytics (`AdminStatsIntegrationTests.cs`)

| Test Case | Expected Result | Status |
| --- | --- | --- |
| Anonymous requests to `/api/admin/stats`, `/appointments`, `/visits/monthly`, `/doctors/workload` | `401 Unauthorized` | Passed |
| `Staff` and `Doctor` requests to all `/api/admin/stats*` endpoints | `403 Forbidden` | Passed |
| Aggregations across Patients, Doctors (total & active), Staff, Appointments, Visits, Unread Messages | Exact counts match seeded records | Passed |
| Amended visit chain (`v1` Completed -> `v2` Completed via `PreviousVisitId`) | `v1` excluded so visits are never double-counted | Passed |
| Appointments grouped by status | Always includes `Booked`, `Completed`, `Cancelled`, `NoShow` with exact counts | Passed |
| Completed visits per month (`?months=6`) | Contiguous 6-month series with accurate monthly totals | Passed |
| Doctor workload breakdown | Accurate `totalAppointments`, `upcomingAppointments`, `inProgressVisits`, `completedVisits` per doctor | Passed |

### Public Contact Form & Admin Inbox (`ContactMessagesIntegrationTests.cs`)

| Test Case | Expected Result | Status |
| --- | --- | --- |
| Anonymous `POST /api/contact` with valid payload | `201 Created`, persisted with `isRead: false` | Passed |
| Anonymous `POST /api/contact` with invalid fields | `400 Bad Request` with `{ message, errors }` | Passed |
| Anonymous access to `/api/admin/messages*` | `401 Unauthorized` | Passed |
| `Staff` access to `/api/admin/messages*` | `403 Forbidden` | Passed |
| Admin pagination (`?page=1&pageSize=2`), search (`?search=`), read filter (`?isRead=false`) | Returns matching `PagedResult<ContactMessageResponse>` | Passed |
| Admin `GET /api/admin/messages/{id}` & `PATCH /api/admin/messages/{id}/read` | Returns full details; toggles `isRead` `true` / `false` | Passed |
| Admin `DELETE /api/admin/messages/{id}` | `204 No Content`; subsequent `GET`/`DELETE` return `404` | Passed |

### Cross-Module Core Workflows (`CoreWorkflowIntegrationTests.cs`)

| Test Case | Expected Result | Status |
| --- | --- | --- |
| Auth flow (`GET /api/auth/me` -> `POST /api/auth/login` -> `GET /api/auth/me` -> `POST /api/auth/logout` -> `GET /api/auth/me`) | `401` -> `200` -> `200` (Admin profile) -> `200` -> `401` | Passed |
| Admin creates Doctor via `POST /api/users` | Appears in `GET /api/doctors` and `GET /api/admin/stats` (`doctorWorkload`) | Passed |
| Staff creates Patient (`multipart/form-data`) -> Doctor creates & completes Visit -> Admin checks `/api/admin/stats` | `totalPatients: 1`, `totalCompletedVisits: 1`, doctor `completedVisits: 1` | Passed |

## Unit & Contract Tests (`tests/DentalClinic.Tests/`)

| Test File | Coverage | Status |
| --- | --- | --- |
| `ContactMessageModelTests.cs` | EF Core snapshot has no pending model changes; `ContactMessage` metadata/constraints | Passed |
| `ContactServiceValidationTests.cs` | `ContactRequest` DataAnnotations & `ContactService.CreateAsync` validation errors | Passed |
| `AdminAndContactControllerTests.cs` | `AdminController` & `ContactController` routes, `[Authorize(Roles = "Admin")]`, `[AllowAnonymous]` | Passed |
| `UserManagementTests.cs` | `UsersController` Admin role, password hash exclusion, staff creation validation | Passed |
| `PatientRegistrationTests.cs` | Patient registration validation and service logic | Passed |
| `PhotoStorageServiceTests.cs` | Photo type/size validation and storage behavior | Passed |
| `SampleTests.cs` | Baseline test sanity checks | Passed |

## Manual Live UI Checklist

- [ ] Open `https://localhost:7254/`, scroll to Contact, and submit a valid message (verify confirmation banner) and an invalid message (verify inline field errors).
- [ ] Log in as Admin at `/pages/login.html` and verify `/pages/admin.html` loads KPI cards, both Chart.js charts, Doctor Workload table, and Contact Messages Inbox.
- [ ] Test switching the monthly visits range (`6`, `12`, `24` months).
- [ ] Test Inbox search, `Unread Only` / `Read Only` filter, opening a message modal (auto-marks as read), toggling `Mark as Unread`, and deleting a message.
- [ ] Verify `/pages/staff.html` continues to list, create, edit, and activate/deactivate accounts normally.
