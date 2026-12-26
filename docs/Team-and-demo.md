# Phase 2 team assignment and live demonstration

Both team members present a single application and database. The following split divides implementation and presentation responsibilities.

## Person 1 — Accounts, profiles, public site and administration

| Responsibility | Main files | Demonstration |
| --- | --- | --- |
| Registration, patient logins, role permissions, profile and password changes | `AccountController.cs`, `Views/Account/`, `Data/Seed.cs`, `Program.cs` | Show patient-only signup, admin setup for existing patients and password verification |
| Employee accounts and dashboard | `AdminController.cs`, `Views/Admin/` | Create an employee, edit a phone number, archive an unused account and show it in the Archived filter, show work counts, monthly studies and current status totals |
| Phase 1 records and photos | `PatientsController.cs`, `PatientRegistrationController.cs`, `PhotoService.cs`, `Views/Patients/` | Edit a record, refresh its photo, verify the patient sees only final reports |
| Public information and communication | `HomeController.cs`, `DoctorsController.cs`, public views and `wwwroot/` | Show responsive navigation, radiologists and phone numbers on their individual profiles, services, contact form and inquiry handling |
| Authentication and profile data | `Models/AppUser.cs`, `Models/Patient.cs`, role and employee models in `Models/Radiology.cs` | Explain optional patient accounts, required employee accounts and why only users has created_at |

## Person 2 — Scheduling, studies, reports and Google Calendar

| Responsibility | Main files | Demonstration |
| --- | --- | --- |
| Exam catalog, appointment booking and role scoping | `AppointmentsController.cs`, `Services/Clinic.cs`, `Views/Appointments/` | Assign both employees, select an exam and priority, show conflict prevention, move and cancel appointments |
| Technician worklist and studies | `Appointment` and `Study` in `Models/Radiology.cs`, `Perform` action | Show the assigned technician’s confirmation, transaction, unique study and actual execution time |
| Radiologist worklist and report documents | `Report` action, `FilesController.cs`, `Views/Shared/_History.cshtml` and `_Documents.cshtml` | Save a draft with PDF, revise it, finalize it and verify it is locked |
| Google Calendar integration | `Services/DoctorCalendar.cs`, `Views/Doctors/Calendar.cshtml`, `tests/GoogleCalendar/` | Explain one-way sync, retry behavior and the stable Google event ID |
| Database integration | `Data/AppDbContext.cs`, `Migrations/`, `schema.sql` | Explain exam relationships, staff creator, technician performer and report ownership constraints |

## Shared integration

Person 1 supplies the authenticated account and patient IDs. Person 2 uses them in the appointment and study flow. Review the shared view models, appointment visibility filters, profile timeline and transactions together. Run the checks in the README on a disposable database before the presentation.

## Live demo script

Prepare a fictional photo and a PDF report. Use separate browser profiles for the patient and the employee if you want to keep both signed in. Configure Google using the README before demonstrating real calendar changes.

1. **Person 1** shows the public page and submits an inquiry. As admin, open **Manage accounts**, create a technician and show the user account list. Show that an administrator has no separate personal record.
2. **Person 1** signs in as staff, resolves the inquiry and registers a patient with a photo. As administrator, verify the fictional identity, open the patient profile and choose **Create patient login**. In a separate patient window, sign in and show the same ID and photo.
3. **Person 2** searches for the patient by ID or phone, books an exam as staff, selects CT → Chest → Without contrast, assigns a radiologist and technician and selects a priority. With a configured Google test calendar, verify one event appears. Reschedule it, confirm the same event moves, then cancel and confirm removal. If Google is unavailable, show the pending state and identify it as pending.
4. **Person 2** books the demonstration exam for an available time **today in Cairo**. Log in as the assigned technician and choose **Mark as Completed**. Show the study number and time under My profile. The doctor’s worklist now includes this study.
5. **Person 2** signs in as the assigned radiologist, shows My profile → Edit profile, writes findings, attaches a PDF and saves a draft. **Person 1** refreshes the patient view to show the study without any draft or document. Person 2 enters the impression and finalizes the report.
6. **Person 1** refreshes the patient profile and opens the final PDF. Return to the dashboard and explain the change from Performed to Reported, the new monthly study count and both employees’ workloads. Sign out.

## Discussion questions

- Why can’t a second click create another study? The action checks the logged-in technician, appointment state and revision. PostgreSQL also enforces one study per appointment.
- Why can’t a different doctor issue the report? The controller restricts the visit to the current doctor. The report references the study through `study_id`. Composite foreign keys match the doctor across appointment, study and report. Each study can have only one report.
- What happens when Google is offline? The booking and pending flag commit together. A worker retries the latest state every minute. Reception can also request a manual retry.
- What changed from the first version? See [the comparison and migration notes](Design-comparison.md).
