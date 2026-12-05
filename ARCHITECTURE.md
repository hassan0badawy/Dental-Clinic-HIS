# Dental Clinic Information System - Architecture (Phase 1 + Phase 2)

Kol file feh comment fo2 bi2ool eh el file da w meen el mas2ool.
`P1`..`P5` = el team member, `(Phase 2)` = byt3emel fel Phase 2 bas.

## Tech
ASP.NET Core 8 (C#) + PostgreSQL + EF Core (code first) + HTML/CSS/JS (served mn wwwroot) + Google Calendar API (Phase 2)

## Meen byestanna meen
- P1 (Models + DbContext + migration) awel wa7ed, el baqi byestanna-h
- P5 (layout.css + common.js) 3ala nafs el wa2t, kol el pages byestakhdemo
- P2 (auth) byt7ami el APIs ely P3 w P4 byktebo-ha
- P3 (PhotoPath + PhotoStorageService) abl P4 (3ard w delete el sora)
- Phase 2: P1 + P3 yetfa2o 3ala ICalendarService abl ma yebdaw

## Files
- `README.md` - [P5] ezay tsh8al el project: el tools, el setup, el default accounts
- `.gitignore` - [P1] bymna3 rf3 el passwords (appsettings.Development.json) w el sowar el marfou3a w bin/obj
- `DentalClinicHIS.sln` - [P1] el solution ely bte-gma3 el web project w el tests
- `docs/team-tasks.md` - [P5] meen 3ando eh + el API contract
- `docs/git-workflow.md` - [P5] el branches w qawa3d el commits w el pull requests
- `docs/workflow.md` - [P5] el workflow bta3 el dental clinic w el roles
- `docs/api-endpoints.md` - [P5] list b kol el APIs
- `docs/test-cases.md` - [P5] el test cases w nataiegha
- `docs/calendar-setup.md` - [P1] (Phase 2) ezay tgeeb Google Calendar credentials
- `docs/screenshots/` - [P5] screenshots lel report w el demo
- `database/schema.sql` - [P1] el SQL script el matlub yetsallem (byt3emel mn el migrations)
- `database/seed.sql` - [P1] (Phase 2) data tagribeya lel demo (optional)
- `tests/DentalClinic.Tests/SampleTests.cs` - [P5] unit tests (kol wa7ed yeddef tests lel service bta3o)
- `src/DentalClinic.Web/Program.cs` - [P1] ta3reef el app: el DB w el auth w el services (satr l kol wa7ed 3ashan mfesh conflicts)
- `src/DentalClinic.Web/appsettings.json` - [P1] el connection string template bdon password
- `src/DentalClinic.Web/appsettings.Development.json` - [kol wa7ed] el password bta3o el local (mbyt3mlosh push, git-ignored)
- `src/DentalClinic.Web/Models/User.cs` - [P1] el accounts (staff, doctor, admin, patient) w el role
- `src/DentalClinic.Web/Models/Patient.cs` - [P1] el patient: PatientCode (unique) w FullName w DateOfBirth w Phone w PhotoPath
- `src/DentalClinic.Web/Models/Doctor.cs` - [P1] (Phase 2) el specialty w el bio w el Google Calendar ID
- `src/DentalClinic.Web/Models/Appointment.cs` - [P1] (Phase 2) el maw3ed: patient + doctor + wa2t + status + Google EventId
- `src/DentalClinic.Web/Models/Visit.cs` - [P1] (Phase 2) el zyara: tashkhees w notes w el follow-up
- `src/DentalClinic.Web/Models/Procedure.cs` - [P1] (Phase 2) el 3elag (hasho, khal3, 3asab...) w raqam el sen
- `src/DentalClinic.Web/Models/PatientFile.cs` - [P1] (Phase 2) el scans w el reports el marfou3a
- `src/DentalClinic.Web/Models/ContactMessage.cs` - [P1] (Phase 2) rasa2el el contact form
- `src/DentalClinic.Web/Models/Enums/Role.cs` - [P1] Admin / Doctor / Staff / Patient
- `src/DentalClinic.Web/Models/Enums/AppointmentStatus.cs` - [P1] (Phase 2) Booked / Completed / Cancelled / NoShow
- `src/DentalClinic.Web/Models/Enums/VisitType.cs` - [P1] (Phase 2) Consultation / Treatment / FollowUp
- `src/DentalClinic.Web/Data/ApplicationDbContext.cs` - [P1] byrbot el models bel database w el indexes w el relations
- `src/DentalClinic.Web/Data/DbSeeder.cs` - [P1] byms accounts gahza (admin w staff) 3ala database fadya
- `src/DentalClinic.Web/Migrations/` - [P1] generated mn EF Core (dotnet ef migrations add), P1 bas yelmesha, mtlmsoosh b eidk
- `src/DentalClinic.Web/DTOs/LoginRequest.cs` - [P2] email w password
- `src/DentalClinic.Web/DTOs/CreatePatientRequest.cs` - [P3] data el patient el gdeed + el sora + validation
- `src/DentalClinic.Web/DTOs/UpdatePatientRequest.cs` - [P4] data el ta3deel + sora gdeeda optional
- `src/DentalClinic.Web/DTOs/PatientResponse.cs` - [P4] el patient ely bterga3 lel frontend (feha PhotoUrl)
- `src/DentalClinic.Web/DTOs/PagedResult.cs` - [P4] wrapper lel pagination (items, page, pageSize, total)
- `src/DentalClinic.Web/DTOs/BookAppointmentRequest.cs` - [P3] (Phase 2) patient + doctor + wa2t
- `src/DentalClinic.Web/DTOs/RescheduleRequest.cs` - [P3] (Phase 2) el wa2t el gdeed
- `src/DentalClinic.Web/DTOs/AppointmentResponse.cs` - [P3] (Phase 2) el maw3ed lel frontend
- `src/DentalClinic.Web/DTOs/CreateVisitRequest.cs` - [P4] (Phase 2) zyara gdeeda + el procedures
- `src/DentalClinic.Web/DTOs/VisitResponse.cs` - [P4] (Phase 2) el zyara lel profile
- `src/DentalClinic.Web/DTOs/ContactRequest.cs` - [P5] (Phase 2) esm w email w risala
- `src/DentalClinic.Web/DTOs/RegisterRequest.cs` - [P2] (Phase 2) sign up lel patient
- `src/DentalClinic.Web/DTOs/DashboardStatsResponse.cs` - [P1] (Phase 2) arqam el admin dashboard
- `src/DentalClinic.Web/Services/AuthService.cs` - [P2] check el email w el password hash
- `src/DentalClinic.Web/Services/PhotoStorageService.cs` - [P3] validate el sora (noo3 w hagm), save-ha, w delete-ha
- `src/DentalClinic.Web/Services/PatientRegistrationService.cs` - [P3] validation + PatientCode + save el patient
- `src/DentalClinic.Web/Services/PatientManagementService.cs` - [P4] list b pagination + get + edit + delete
- `src/DentalClinic.Web/Services/AppointmentService.cs` - [P3] (Phase 2) book / reschedule / cancel + calendar sync
- `src/DentalClinic.Web/Services/VisitService.cs` - [P4] (Phase 2) el zyarat w el procedures w el history
- `src/DentalClinic.Web/Services/DoctorService.cs` - [P2] (Phase 2) doctor profile
- `src/DentalClinic.Web/Services/FileService.cs` - [P4] (Phase 2) raf3 w tanzeel el scans w el reports bel permissions
- `src/DentalClinic.Web/Services/ContactService.cs` - [P5] (Phase 2) hefz rasa2el el contact form
- `src/DentalClinic.Web/Services/StatsService.cs` - [P1] (Phase 2) el ehsa2yat lel admin dashboard
- `src/DentalClinic.Web/Services/Calendar/ICalendarService.cs` - [P1/P3] (Phase 2) el contract: create / update / delete event (yetfa2o 3aleh awel)
- `src/DentalClinic.Web/Services/Calendar/GoogleCalendarService.cs` - [P1] (Phase 2) el implementation el 7a2e2ee 3ala Google Calendar
- `src/DentalClinic.Web/Services/Calendar/FakeCalendarService.cs` - [P1] (Phase 2) fake lel testing abl Google credentials
- `src/DentalClinic.Web/Controllers/AuthController.cs` - [P2] login / logout / me (+ register Phase 2)
- `src/DentalClinic.Web/Controllers/PatientsController.cs` - [P1/P2] el header el moshtarak (attributes + services), partial class
- `src/DentalClinic.Web/Controllers/PatientsController.Create.cs` - [P3] POST /api/patients
- `src/DentalClinic.Web/Controllers/PatientsController.Manage.cs` - [P4] GET list / GET by id / PUT / DELETE
- `src/DentalClinic.Web/Controllers/AppointmentsController.cs` - [P3] (Phase 2) book / reschedule / cancel / list
- `src/DentalClinic.Web/Controllers/DoctorsController.cs` - [P2] (Phase 2) list el doctors w el profile (public)
- `src/DentalClinic.Web/Controllers/VisitsController.cs` - [P4] (Phase 2) el zyarat bta3t el patient
- `src/DentalClinic.Web/Controllers/FilesController.cs` - [P4] (Phase 2) raf3 w tanzeel el files
- `src/DentalClinic.Web/Controllers/ContactController.cs` - [P5] (Phase 2) el contact form (public)
- `src/DentalClinic.Web/Controllers/AdminController.cs` - [P1] (Phase 2) el stats w edaret el users
- `src/DentalClinic.Web/storage/` - [P4] (Phase 2) el scans w el reports (mesh public, btetkhedem mn FilesController bs)
- `src/DentalClinic.Web/wwwroot/index.html` - [P5] (Phase 2) el home page el 3ama + contact form
- `src/DentalClinic.Web/wwwroot/pages/login.html` - [P2] sfhet el login
- `src/DentalClinic.Web/wwwroot/pages/register.html` - [P3] form tasgeel patient gdeed + raf3 sora
- `src/DentalClinic.Web/wwwroot/pages/patients.html` - [P4] gadwal el patients + pagination + edit + delete
- `src/DentalClinic.Web/wwwroot/pages/register-account.html` - [P2] (Phase 2) sign up lel patient
- `src/DentalClinic.Web/wwwroot/pages/patient-profile.html` - [P4] (Phase 2) sora + data + history el zyarat + files
- `src/DentalClinic.Web/wwwroot/pages/appointments.html` - [P3] (Phase 2) book / reschedule / cancel
- `src/DentalClinic.Web/wwwroot/pages/doctor-profile.html` - [P2] (Phase 2) ma3lomat el doctor
- `src/DentalClinic.Web/wwwroot/pages/doctor-calendar.html` - [P3] (Phase 2) el mawa3id bta3t el doctor
- `src/DentalClinic.Web/wwwroot/pages/admin.html` - [P1] (Phase 2) el dashboard w el charts
- `src/DentalClinic.Web/wwwroot/css/layout.css` - [P5] el shell: sidebar + topbar + el alwan
- `src/DentalClinic.Web/wwwroot/css/dashboard.css` - [P5] el components el moshtaraka: buttons / forms / table / modal
- `src/DentalClinic.Web/wwwroot/css/login.css` - [P2] styles lel login bas
- `src/DentalClinic.Web/wwwroot/css/register.css` - [P3] styles lel registration bas
- `src/DentalClinic.Web/wwwroot/css/patients.css` - [P4] styles lel table bas
- `src/DentalClinic.Web/wwwroot/css/home.css` - [P5] (Phase 2) styles lel home page el 3ama
- `src/DentalClinic.Web/wwwroot/js/common.js` - [P5] apiFetch + check el login + sidebar + confirm dialog + toast
- `src/DentalClinic.Web/wwwroot/js/login.js` - [P2] byb3t el login w y-redirect
- `src/DentalClinic.Web/wwwroot/js/register.js` - [P3] validation + preview el sora + byb3t FormData
- `src/DentalClinic.Web/wwwroot/js/patients.js` - [P4] byrsm el table w el pagination w el edit/delete
- `src/DentalClinic.Web/wwwroot/js/patient-profile.js` - [P4] (Phase 2) 
- `src/DentalClinic.Web/wwwroot/js/appointments.js` - [P3] (Phase 2) 
- `src/DentalClinic.Web/wwwroot/js/admin.js` - [P1] (Phase 2) byrsm el charts (Chart.js)
- `src/DentalClinic.Web/wwwroot/js/home.js` - [P5] (Phase 2) el contact form
- `src/DentalClinic.Web/wwwroot/img/` - [P5] logo w sowar el brand
- `src/DentalClinic.Web/wwwroot/uploads/patients/` - [P3] el sowar el marfou3a (git-ignored, el folder bas byefdal)
