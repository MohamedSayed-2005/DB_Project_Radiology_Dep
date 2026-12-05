# DB_Project_Radiology_Dep

## Radiology Hospital Information System: Phase 1

ASP.NET Core MVC + EF Core (code first) + PostgreSQL.

## Included here (Members A and B).
- A: login/logout, cookie auth, global `[Authorize]`, models, DbContext, seed data, `IPhotoService`, layout
- B: register patient + photo upload (`PatientRegistrationController`, `PatientFormViewModel`, `Create.cshtml`, `PhotoService`)
- NOT included: Member C (`PatientsController`, list/edit/delete views, `_Pagination`). Until C's files are added, `/Patients` returns 404, so use `/PatientRegistration/Create` to test.

## Run it
1. Install the .NET SDK and PostgreSQL. Set the database connection string in your environment; in PowerShell:
   ```
   $env:ConnectionStrings__Default = "Host=localhost;Port=5432;Database=radiology_his;Username=postgres;Password=your-password"
   ```
   Replace `your-password` with your local PostgreSQL password. Keep real credentials out of tracked files.
2. Make sure `TargetFramework` and the two package versions in `HospitalIS.csproj` match your SDK.
3. First time only (Member A does this, nobody else):
   ```
   dotnet tool install --global dotnet-ef
   dotnet restore
   dotnet ef migrations add InitialCreate
   dotnet ef migrations script -o schema.sql
   ```
4. `dotnet run`, then open the URL shown. The app applies the migration and seeds data on startup.

## Test accounts (password for all: `Passw0rd!`)
| Email | Role |
|---|---|
| admin@hospital.test | Admin |
| reception@hospital.test | Receptionist |
| tech@hospital.test | Technician |
| radiologist@hospital.test | Radiologist |

## Notes for Member C
- Use `IPhotoService.GetUrl(patient.PhotoPath)` for thumbnails and `IPhotoService.Delete(...)` when deleting or replacing a photo.
- Reuse `PatientFormViewModel` for Edit. `Patient.DateOfBirth` is a `DateOnly`; the view model uses `DateTime?` (convert with `DateOnly.FromDateTime(...)` and `.ToDateTime(TimeOnly.MinValue)`).
- On Edit, exclude the patient's own row from the duplicate-email check. Emails are stored lowercase.
- Delete must be a POST with `[ValidateAntiForgeryToken]`.
- Registration redirects to `/Patients` and shows `TempData["Success"]`.

## Phase 1 submission
- Model code: `Models/`, `Data/AppDbContext.cs`
- `Migrations/` (generated in step 3)
- `schema.sql` (generated in step 3, builds the schema from an empty database)
- The whole project for the live demo (do not include `bin/`, `obj/`)
