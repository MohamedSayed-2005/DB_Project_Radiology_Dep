# Phase 2 design review

The final design follows the supplied “Final Updated Design Decisions” and the subsequent corrections to patient records, accounts, radiologist profiles and reports. The project still uses the completed Phase 1 ASP.NET Core MVC application, its original migration, EF Core and PostgreSQL.

| Area | Earlier implementation | Revised implementation and consequence |
| --- | --- | --- |
| Patient timestamps | Both patients and users had a creation timestamp. | Only users has `created_at`. Account creation can happen after registration. A patient without a login has no account creation time. |
| Profiles | The doctor table held a name, specialty, room and biography. There was no employee photo field or upload endpoint. | Doctors have name, phone, unique user and optional Google Calendar ID. Staff and technicians have name, phone and unique user. Admin stays in users. Only patients have a birth date and photo. |
| Accounts | Four roles with seeded employee logins, public patient signup and staff-assisted activation. | Five roles, including Technician. Admin creates a login for an existing patient without a reception code, or creates any employee account and its matching profile in one transaction. Self-registration cannot assign an employee role. All roles can edit their own account details. The administrator can suspend or archive a login. The users table stores Active, Disabled or Archived status. An archived account retains its ID and all clinical links. |
| Booking | A patient, doctor, free-text request, date and four fixed modalities. | Each booking also records a technician, creator from the current login, priority, exam type and stable Google event ID. The booking form filters body parts by modality, then configurations by body part. The saved exam type identifies that combination. An exam can start at any future minute. The app checks all three participants for overlapping 30-minute visits before saving. |
| Examination | The doctor recorded a scan note and time directly on the appointment. There was no studies table in the supplied project. | Only the assigned technician confirms performance. One transaction inserts a study and sets the booking to Performed. The performer is taken from the signed-in technician’s profile. No file is required or accepted for completion. |
| Reporting | A single published findings field followed by a separate follow-up step. | The assigned radiologist saves a private draft, writes findings and impression, optionally attaches one PDF and finalizes once. Drafts leave the appointment Performed. Finalization changes it to Reported and releases the report and current PDF to the patient. |
| Permissions | Reception and doctors could attach scans or referrals. | Only patient photos and radiologist report PDFs are accepted. Reception and technicians can see workflow status. They cannot download reports or view draft content. |
| Calendar | A local Radicale service used CalDAV. | Google Calendar API requests target the assigned radiologist’s dedicated calendar. Credentials and calendar sharing are required. The web page shows the last locally recorded result. It does not import Google edits. |
| Statistics | Patient and doctor counts, appointment statuses, inquiries and pending syncs. | Added technicians, staff, monthly performed studies, draft and final totals and individual workloads. |

## Decisions where the inputs differ

- The short patient SQL example allows a null phone. The final profile tables require a phone, including on doctors, so the revised model uses required phones. The date-of-birth check from the SQL example is enforced in PostgreSQL. The nullable, unique patient user ID and ID sequence beginning at 1000 are preserved.
- The example doctor SQL includes `photo_path`. The accompanying correction explicitly removes it. There is no employee photo or employee photo upload.
- “Mark as Completed” is the technician’s action. Its database result is **Performed**. The report’s own states are **Draft** and **Final**. The appointment ends at **Reported** or **Cancelled**. Follow-up is no longer a mandatory separate stage.
- The assigned and performing technician are separate references. The current workflow permits only the assigned technician to perform the exam, so they match. Reassignment or substitute coverage would require an explicit authorization rule.
- The SQL attachment type permits PDF or Word. The requested web upload is PDF only. The implementation accepts PDF up to 10 MB. Patient photos accept PNG, JPEG and WebP up to 2 MB. There is no general file upload endpoint.
- The account creation time is different from an examination time. Booked, rescheduled, cancelled, performed, reported, submitted and uploaded timestamps remain available for the corresponding activity.
- The directory shows aligned cards with each doctor’s name. Opening the profile reveals their work phone and role. Login addresses and calendar identifiers remain private. My profile shows the signed-in employee’s details and role-specific work.

## Study-linked reports

The previous Phase 2 build used `reports.appointment_id` and recorded PDF metadata only in `files`. The current build uses a unique `reports.study_id` and requires a matching `studies` row. The original appointment is reached through `studies.appointment_id`. The additional `studies.doctor_id` carries the booking assignment forward. Composite foreign keys enforce it across both relationships, including direct SQL writes.

The upgrade joins existing reports to studies by appointment ID. It sets the three attachment fields from the latest PDF, retaining the original uploads. Only the current attachment is available for download. A final report requires a date, findings and impression. The attachment path and type must be present together or both null.

## Existing data

The normal Phase 1 upgrade preserves patients, patient images, login hashes and role links. The old patient creation timestamp is deliberately removed. Keep a database backup if that date is needed later. From the old three-login demo, the app adds a second radiologist and two technician logins. The seeded names and phone numbers are fictional. For any older, non-demo employee account missing personal information, a provisional employee label and “Unrecorded” phone identify the missing data.

The first Phase 2 preview omitted the technician, booking user, examination configuration and distinct impression. Those facts cannot be inferred reliably. **When upgrading a database populated by that superseded preview**, the migration copies its previous doctors, appointments, reports and non-photo file metadata into the separate `phase2_archive` schema. Those appointments, reports and attachments leave the active workflow. Their original documents stay on disk. No technician is credited with historical work and no event is sent to Google for those archived visits. Review and reconcile any active preview bookings before upgrading that version. Old CalDAV events are independent and are not deleted or copied by this migration. A Phase 1 database has no such visits and needs no archive.

The normal public schema has 13 core tables, plus inquiries and EF migration history. The optional legacy archive is outside the public schema.
