# Nile Radiology

A radiology department information system that takes a visit from booking to final report.

Built with **ASP.NET Core MVC (.NET 10)**, **Entity Framework Core** (Code First), **PostgreSQL** and the **Google Calendar API**.

![Home page](docs/screenshots/01-home.png)

## Features

- **Role-based access** for Admin, Staff, Technician, Radiologist and Patient
- **Patient records** with search and protected photo uploads
- **Appointment scheduling** with overlap checks for patients, radiologists and technicians
- **Examination workflow** from booking to a locked final report, with optional PDF attachment
- **Admin dashboard** showing appointment status, monthly examinations and staff workload
- **Account management** to create, edit, disable and archive users
- **Contact inbox** for patient inquiries
- **Google Calendar sync** for radiologist schedules, without sending clinical data or patient identifiers

## Workflow

```mermaid
stateDiagram-v2
    [*] --> Booked
    Booked --> Rescheduled
    Booked --> Performed
    Rescheduled --> Performed
    Booked --> Missed
    Rescheduled --> Missed
    Booked --> Cancelled
    Rescheduled --> Cancelled
    Performed --> Reported
    Reported --> [*]
```

Each examination lasts 30 minutes. The assigned technician confirms it during that slot, otherwise it is marked **Missed**. A radiologist can save a private draft before finalizing the report.

## Screenshots

### Admin dashboard
![Admin dashboard](docs/screenshots/02-dashboard.png)

### Patient records
![Patient list](docs/screenshots/03-patients.png)

### Booking an appointment
![Book appointment](docs/screenshots/04-booking.png)

### Radiologist report
![Report form](docs/screenshots/05-report.png)

### Patient view of a final report
![Final report](docs/screenshots/06-patient-report.png)

### Google Calendar sync
![Google Calendar event](docs/screenshots/07-google-calendar.png)

## Available examinations

| Modality | Body parts | Configuration |
| --- | --- | --- |
| CT | Abdomen, brain, chest | With or without contrast |
| MRI | Abdomen, brain, pelvis | With or without contrast |
| X-ray | Chest, hand | Standard |
| Ultrasound | Abdomen, pelvis | Standard |

## Getting started

### Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [PostgreSQL](https://www.postgresql.org/download/)
- Python 3.10+ (only needed for `StartDemo.cmd` and the scripts)

### Run on Windows

1. Start PostgreSQL. The default connection is `localhost:5432`, user `postgres`, database `radiology_his`.
2. Double-click `StartDemo.cmd` and enter your PostgreSQL password if asked.
3. Open <http://127.0.0.1:5000>.

### Run manually (PowerShell)

```powershell
$env:ConnectionStrings__Default = "Host=localhost;Port=5432;Database=radiology_his;Username=postgres;Password=<your password>"
dotnet restore
dotnet run --urls http://127.0.0.1:5000
```

Migrations are applied automatically at startup.

## Demo accounts

All demo accounts start with the password `Passw0rd!`. These are for local testing only.

| Role | Email |
| --- | --- |
| Admin | `admin@hospital.test` |
| Staff | `nour.staff@hospital.test` |
| Technician | `hana.technician@hospital.test`, `yousef.technician@hospital.test` |
| Radiologist | `mariam.radiologist@hospital.test`, `omar.radiologist@hospital.test` |
| Patient | Register from the home page |

## Google Calendar setup (optional)

The app works without it, and appointments show **Sync pending**.

1. Enable the Google Calendar API in a Google Cloud project and create a service account.
2. Save its JSON key as `App_Data/google-service-account.json`.
3. Create a test calendar for each radiologist and share it with the service account email, allowing it to change events.
4. In the app, go to **Dashboard → Manage accounts → Google Calendar assignments** and enter each calendar ID.

> **Never commit the key file.** `App_Data/` is already listed in `.gitignore`.

## Project structure

```text
Controllers/   Request handling and permissions
Models/        Database entities
ViewModels/    Form fields and validation
Views/         Razor pages
Services/      Calendar, photos, clinic rules and appointment expiry
Data/          DbContext and demo data
Migrations/    EF Core migrations
wwwroot/       CSS, JavaScript and images
scripts/       Demo launcher, schema, packaging and checks
tests/         Google Calendar tests
docs/          Guides and SQL upgrade scripts
```

## Testing

Use a disposable database. Start the app on port 5081 against it:

```powershell
$env:ConnectionStrings__Default = "Host=localhost;Database=radiology_test;Username=postgres;Password=<your password>"
$env:Calendar__CredentialsFile = "App_Data/missing-test-key.json"
$env:DEMO_PORT = "5081"
py -3 scripts/start_demo.py
```

Then run these in a second terminal:

```powershell
py -3 scripts/smoke.py http://127.0.0.1:5081
psql -h localhost -U postgres -d radiology_test -v ON_ERROR_STOP=1 -f scripts/check-integrity.sql
dotnet run --project tests/GoogleCalendar/GoogleCalendar.csproj
```

## Documentation

- [Code walkthrough](docs/Code-walkthrough.md)
- [Design comparison](docs/Design-comparison.md)
- [Team task split and demo](docs/Team-and-demo.md)
- [Database schema](schema.sql)

## Disclaimer

This is an academic project. Use fictional data only. It is not ready for real clinical use.
