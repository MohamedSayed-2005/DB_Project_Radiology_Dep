# Nile Radiology | Phase 2

ASP.NET Core MVC, .NET 10, EF Core Code First, PostgreSQL and Google Calendar.

- [Where to start reading the code](docs/Code-walkthrough.md)
- [What changed from the original implementation](docs/Design-comparison.md)
- [Two-person task split and campus demo](docs/Team-and-demo.md)
- [Empty database schema](schema.sql) · [Phase 1 upgrade](docs/upgrade-phase1.sql) · [Earlier Phase 2 preview upgrade](docs/upgrade-preview.sql) · [Study and report upgrade](docs/upgrade-study-reports.sql)

## Start the project

Use the .NET 10 SDK, PostgreSQL and Python 3.10 or later with the Windows Python launcher for **StartDemo.cmd**. Python is optional if you start the web app directly with dotnet. Install dependencies before the campus demo.

1. Start PostgreSQL. The default connection uses localhost port 5432, the `postgres` account and database `radiology_his`. Allow the account to create the database or create an empty one first.
2. Double-click **StartDemo.cmd**. On a new copy, enter the PostgreSQL password at the console prompt. The launcher passes it only to the application process. The working copy can use its private `App_Data/local.json` connection setting. To select another database, set `ConnectionStrings__Default` to a complete Npgsql connection string before running.
3. Open [Nile Radiology](http://127.0.0.1:5000). To use another port, set `DEMO_PORT`. Keep the console open and press Ctrl+C to stop the demo.

For manual startup, supply a connection through the environment or private JSON configuration, then run `dotnet restore` followed by `dotnet run --urls http://127.0.0.1:5000`. Missing migrations run at startup. Keep the existing Phase 1 photo folder if upgrading the original application. Never put accounts, keys, uploads, database backups or the private configuration into a submission.

## Roles and demo accounts

The initial demo password is `Passw0rd!`. Existing passwords and IDs are preserved. Use fictional data for the presentation.

| Role | Login | Responsibilities |
| --- | --- | --- |
| Admin | `admin@hospital.test` | Dashboard, user accounts, calendar IDs and reception operations |
| Staff | `nour.staff@hospital.test` | Patient records and photos, scheduling, assignment and inquiries |
| Technician | `hana.technician@hospital.test` or `yousef.technician@hospital.test` | View assigned examinations, confirm performance and review performed studies |
| Radiologist | `mariam.radiologist@hospital.test` or `omar.radiologist@hospital.test` | Review assigned studies, prepare reports, attach PDFs and finalize reports |
| Patient | Self-register or get an initial login from the administrator | Own photo, details, appointments, studies and final reports only |

### Find or create a login

- **Dashboard → Manage accounts** shows the email, role and creation date of staff and patient accounts. PostgreSQL stores emails in `users.email`, role names in `roles.role_name` and one-way hashes in `users.password_hash`. Neither administrators nor the database can show original passwords. The initial demo credentials above are defined in [Data/Seed.cs](Data/Seed.cs). Changing a password overrides the initial value.
- **Create account** on that screen adds an Admin, Staff, Technician or Radiologist. Enter a unique email and initial password of at least eight characters. Staff, radiologists and technicians also need a full name and phone. The directory shows names. Open a doctor’s profile to see their work number. Only a radiologist can have a Google Calendar ID.
- **Edit** updates an account’s email, password and personal details. Leave the password blank to keep it. The account retains its original role. To suspend access, set **Sign-in access** to **Disabled**. Disabled doctors and technicians leave the lists for new bookings. Existing appointments stay assigned.
- **Archive** asks for confirmation and removes the login from ordinary use. The same user ID still identifies who booked a visit, performed a study, wrote a report or uploaded a file. Find former users under **Status → Archived → View profile**. Archived profiles are read-only. Use **Disabled** for a reversible suspension. Administrators cannot disable or archive their own login.
- Patients and staff can be archived even if they have uploads or bookings. A technician must first finish or cancel assigned bookings. A radiologist must resolve assigned bookings and finalize pending studies and drafts. Completed and cancelled work does not prevent archiving. Disabling sign-in is available immediately.
- **My profile → Edit profile** lets staff, radiologists and technicians update their own name, phone and sign-in email. Admins can edit their email. Patients can edit personal details and photos on the patient profile and choose **Edit sign-in email**. Changing an email requires the current password and a fresh sign-in. Role and access cannot be changed through this form.
- **Patients → open an existing record → Create patient login** lets an administrator set up access after verifying the patient’s identity. This action is available only for records without a login. A new patient can use public registration, which always creates a Patient account.
- Give the initial credentials privately. All roles can use **Change password** with the current password. After the change, sign in again.

## Choosing an exam

Choose a modality first. Select a body part, then use the configuration from the exam request. Only rows from `exam_types` are offered. The server checks the combination again before booking.

| Modality | Body parts offered | Configuration |
| --- | --- | --- |
| CT | Abdomen, brain, chest | With contrast or without contrast |
| MRI | Abdomen, brain, pelvis | With contrast or without contrast |
| X-ray | Chest, hand | Standard |
| Ultrasound | Abdomen, pelvis | Standard |

**Without contrast** explicitly specifies no contrast agent. **Standard** names the routine protocol in this department. Both routine X-ray and ultrasound options here use no contrast. Other protocols can use contrast, including certain X-ray and ultrasound procedures. This is a sample catalog, not a clinical decision tool. See [RadiologyInfo on contrast](https://www.radiologyinfo.org/en/info/safety-contrast), [brain MRI](https://www.radiologyinfo.org/en/info/mri-brain), [abdominal and pelvic MRI](https://www.radiologyinfo.org/en/info/mri-abdomen-pelvis) and [head CT](https://www.radiologyinfo.org/en/info/headct).

## Patient journey

1. **Booked** — Reception searches by patient name, ID or phone, selects a matching record, then chooses the radiologist, technician, exam, priority and future Cairo time. Exams can start at any minute. Each lasts 30 minutes. The booking and rescheduling actions reject any overlap involving the same patient, radiologist or technician. Only booked appointments can move or be cancelled.
2. **Performed** — The assigned technician chooses **Mark as Completed** on or after the appointment date. The server identifies the technician, records the actual time and creates exactly one study in the same transaction as the status update.
3. **Draft** — The assigned radiologist writes findings and an impression and can save a private draft with an optional PDF. The visit stays Performed. The patient sees the study but cannot view draft content or download the PDF.
4. **Reported** — Finalization requires findings and impression. The report becomes Final and the appointment becomes Reported together. The patient can see the final report and download its current PDF if one was attached. Final reports are locked.

Each report links to one performed study through `reports.study_id`. The study links to the appointment. Foreign keys enforce the same assigned doctor at each step. To attach a document, open the performed appointment as its radiologist, choose **Attach a PDF (optional)** and save a draft or finalize. A draft accepts one current PDF up to 10 MB. A blank file field keeps the current attachment. Choosing a new PDF replaces it. The three nullable fields `attachment_name`, `attachment_path` and `attachment_type` identify the current document. Upload history stays in `files`, and earlier versions cannot be downloaded through the portal. The SQL type check allows PDF and Word. The upload form and server accept PDF only.

Only authorized patient photographs and report PDFs are accepted. The app protects photo access through its controller, including Phase 1 images under `wwwroot/uploads/patients`. Report documents are stored in `App_Data/documents` and downloaded only by the author or the patient after finalization. No employee photo, scan, referral or DICOM upload exists.

## Connect Google Calendar

Google credentials are intentionally excluded. Without them the application still saves appointments and displays **Sync pending**. No calendar event is claimed as synced until Google acknowledges the request.

1. In a Google Cloud project enable the [Google Calendar API](https://developers.google.com/workspace/calendar/api/guides/overview). Create a [service account](https://developers.google.com/identity/protocols/oauth2/service-account) for the demo and keep its JSON credential private. Store it under `App_Data/google-service-account.json` or set `Calendar__CredentialsFile` to a private absolute path. Never paste the key into chat, commit it or store it under wwwroot.
2. In Google Calendar, create one dedicated test calendar for each radiologist. Share each test calendar with the service account’s `client_email` and grant permission to make changes to events. Copy its ID from the calendar’s **Integrate calendar** section.
3. Enter the ID under **Dashboard → Manage accounts → Google Calendar assignments**. Different doctors require different calendar IDs. A calendar with published events stays linked to that doctor.
4. Book an appointment and check the actual shared Google test calendar in an account that can view it. Verify **Radiology visit #ID** appears. Reschedule and check that the same event moves. Cancel and confirm it disappears. No clinical note, name or report is sent to Google.
5. The app stores the assigned calendar’s last sync result. Unsynced changes retry once a minute when a calendar ID is present. Reception can choose **Retry sync**. Changes made directly in Google do not update clinical records.

The client uses a stable Google-compatible event ID with [insert](https://developers.google.com/workspace/calendar/api/v3/reference/events/insert), [update](https://developers.google.com/workspace/calendar/api/v3/reference/events/update) and [delete](https://developers.google.com/workspace/calendar/api/v3/reference/events/delete). Storage and API times use UTC. The user interface shows Cairo time.

## Database submission — Option B

Submit the source, models, DbContext, all seven migrations and the generated `schema.sql`. The 13 core tables are roles, users, patients, doctors, technicians, staff, modalities, config_types, exam_types, appointments, studies, reports and files. The contact inbox uses inquiries. EF tracks migrations in its own table.

- **Empty database** — Start the application, or apply `schema.sql` once and then start it. The script includes the final model, examination catalog and EF history. The app seeds roles and demo users.
- **Phase 1** — Back up the database and photo folder, then start the app or manually apply only `docs/upgrade-phase1.sql`. The original migration stays intact. No database reset is needed.
- **Previous ArchiveAndExamCatalog build** — Start the app or apply [upgrade-demo-emails.sql](docs/upgrade-demo-emails.sql) once. Demo employees use `firstname.role@hospital.test`. The admin login and personal addresses stay unchanged. If the new address is taken, the existing login is kept.
- **Previous AccountAccess build** — Apply [upgrade-archive.sql](docs/upgrade-archive.sql) once or start the app. Existing disabled logins stay disabled. Generic demo logins are updated to include names and roles when available. Custom logins, IDs, passwords and foreign keys are preserved.
- **Previous StudyReports build** — Start the app or apply [upgrade-accounts.sql](docs/upgrade-accounts.sql) once.
- **Previous FinalRadiologyWorkflow build** — Start the app or apply [upgrade-study-reports.sql](docs/upgrade-study-reports.sql) once. It maps each old appointment reference to the corresponding study and selects the most recent PDF for each report.
- **Superseded Phase 2 preview** — Read [the archival behavior](docs/Design-comparison.md#existing-data) before startup. Old visits lack the required assignments. They are moved to a separate archive with old reports and non-photo attachment metadata. The original file contents are retained. Use `docs/upgrade-preview.sql` for a manual upgrade from that specific version only.

The scripts are generated using `py -3 scripts/schema.py` after restoring the project and installing the EF Core CLI. It uses EF’s current model SQL for the clean schema and the original migration history for upgrades. Verify the model with `dotnet ef migrations has-pending-model-changes --no-build`. Run `py -3 scripts/package.py` to create the source-only ZIP.

## Verification

Use a disposable database, a free half-hour later today in Cairo and no live Google credentials for automated checks. The tests create fictional records, accounts and attachments. The Google test uses an in-memory HTTP handler and a temporary signing key. It never contacts Google.

```powershell
$env:ConnectionStrings__Default = "Host=localhost;Database=radiology_test;Username=postgres;Password=<local password>"
$env:Calendar__CredentialsFile = "App_Data/missing-test-key.json"
$env:DEMO_PORT = "5081"
py -3 scripts/start_demo.py
```

In another terminal, from the project folder, run the following. The SQL check requires the PostgreSQL command-line tools and the data created by the smoke test.

```powershell
py -3 scripts/smoke.py http://127.0.0.1:5081
psql -h localhost -U postgres -d radiology_test -v ON_ERROR_STOP=1 -f scripts/check-integrity.sql
dotnet run --project tests/GoogleCalendar/GoogleCalendar.csproj
```

This is a local academic demo. Use fictional information. A real deployment requires secure hosting, private credentials, removal of shared demo passwords, clinical audit controls and a separate production security review. The public illustration and [its generation prompt](docs/Artwork.md) are included.
