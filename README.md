<!-- OWNER: P5 - ezay tsh8al el project: el tools, el setup, el default accounts -->

# Dental Clinic HIS

A small ASP.NET Core and PostgreSQL clinic system. The first phase provides staff sign-in and patient record management.

## Prerequisites

- .NET SDK 11
- PostgreSQL (local server or hosted instance)

## Configure the database

Run these commands from the repository root. Each developer uses their own local PostgreSQL connection and stores it in .NET User Secrets (not in Git):

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=dental_clinic;Username=YOUR_DB_USER;Password=YOUR_LOCAL_DB_PASSWORD" --project src/DentalClinic.Web
```

Create a local PostgreSQL database named `dental_clinic` first. Alternatively, configure the connection with the `ConnectionStrings__DefaultConnection` environment variable. On startup, EF Core applies migrations and creates the initial staff accounts if the user table is empty.

For a new, empty database, each developer must also choose local passwords for the initial accounts:

```powershell
dotnet user-secrets set "SeedAccounts:StaffPassword" "CHOOSE_A_UNIQUE_STAFF_PASSWORD" --project src/DentalClinic.Web
dotnet user-secrets set "SeedAccounts:AdminPassword" "CHOOSE_A_DIFFERENT_ADMIN_PASSWORD" --project src/DentalClinic.Web
```

These settings are only needed when the database has no users yet. Existing users and password hashes are not changed by the seeder. The values above are examples/placeholders—replace them with your own local values; never commit them.

## Run the application

From the repository root:

```powershell
dotnet run --project src/DentalClinic.Web
```

Open `http://localhost:5288/pages/login.html`. The default launch profile also serves HTTPS on `https://localhost:7254`.

## Initial development account emails

| Role | Email |
| --- | --- |
| Staff | `staff@example.test` |
| Admin | `admin@example.test` |

The account email addresses are fixed for the initial development seed. Their passwords are the values each developer configured in User Secrets. Never reuse these development accounts in a deployed environment.

## Phase 1 features

- Cookie-based staff login, current-user lookup, and logout
- Register patient records with server-side validation and unique email checks
- Optional patient photo uploads (JPG, PNG, WebP; maximum 2 MB)
- Paginated patient search, detail lookup, edits, and confirmed deletion
- Protected patient pages and API endpoints

Patient photos are stored in `src/DentalClinic.Web/wwwroot/uploads/patients/` and served from the application as static files.

## Build and tests

```powershell
dotnet build DentalClinicHIS.slnx
dotnet test DentalClinicHIS.slnx
```
