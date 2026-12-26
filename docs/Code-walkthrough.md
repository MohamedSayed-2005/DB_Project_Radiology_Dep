# How to follow a request

Start with the page you can see in the browser. Follow its form to a controller method, then find the model that describes the database row. A GET opens a page or reads data. A POST submits a change.

## Booking an exam

1. [Book.cshtml](../Views/Appointments/Book.cshtml) defines the form. The receptionist sees a name and ID in the search box. The hidden PatientId field holds the selected number.
2. [patient-search.js](../wwwroot/js/patient-search.js) waits briefly after typing and asks [PatientsController.Search](../Controllers/PatientsController.cs) for up to eight matches. Selecting one fills the ID. Typing again clears it so the old patient cannot be booked by mistake.
3. [exam-picker.js](../wwwroot/js/exam-picker.js) reads the catalog supplied by the booking form. A modality change resets the body part and configuration. The server looks up the resulting combination to get the exam type ID. [Clinic.Matching](../Services/Clinic.cs) is the name, ID and phone filter shared by booking and the patient list.
4. [AppointmentsController.Book](../Controllers/AppointmentsController.cs) checks the information and creates an Appointment object. SaveTime handles both booking and rescheduling. It checks the date and the three participants, then saves the appointment.
5. A visit at 10:17 ends at 10:47. A second visit at 10:46 overlaps. A visit at 10:47 is allowed. The short database lock makes a second booking wait until the first check and save are complete. Calendar sync runs after the database saves the visit.

## Managing an account

1. [Employees.cshtml](../Views/Admin/Employees.cshtml) lists each email and the actions available to the administrator.
2. [AdminController.EditAccount](../Controllers/AdminController.cs) opens the selected account on GET. On POST it uses the role already in the database, checks the fields, then saves the login and profile together.
3. ArchiveAccount checks for unfinished clinical work. It sets the account to Archived, keeping the profile and all foreign keys intact. Select Archived in the status filter to read the old profile.
4. [Program.cs](../Program.cs) checks access on each signed-in request. The login version changes after a suspension, archive or password change. Old cookies can no longer open patient pages.
5. [AccountController.EditProfile](../Controllers/AccountController.cs) takes the user ID from the login cookie. The form cannot choose another person or grant new permissions.

## Finding the database code

- [AppUser.cs](../Models/AppUser.cs) describes a login and links to the relevant profile.
- [Radiology.cs](../Models/Radiology.cs) describes appointments, studies and reports.
- [AppDbContext.cs](../Data/AppDbContext.cs) maps those classes to PostgreSQL. PatientExists checks for duplicates during registration and editing.
- [schema.sql](../schema.sql) shows the tables and constraints. The Migrations folder contains generated changes for earlier versions. Read the application files above first.
