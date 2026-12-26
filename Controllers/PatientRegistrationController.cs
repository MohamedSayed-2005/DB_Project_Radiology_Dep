using Microsoft.AspNetCore.Authorization;
using HospitalIS.Data;
using HospitalIS.Models;
using HospitalIS.Services;
using HospitalIS.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Controllers;

[Authorize(Roles = Roles.Reception)]
public class PatientRegistrationController(AppDbContext db, IPhotoService photos) : Controller
{
    [HttpGet]
    public IActionResult Create() => View(new PatientFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PatientFormViewModel vm)
    {
        // Photo is required at registration
        if (vm.Photo == null || vm.Photo.Length == 0)
            ModelState.AddModelError(nameof(vm.Photo), "Please choose a patient photo.");
        else
        {
            var photoError = photos.Validate(vm.Photo);
            if (photoError != null)
                ModelState.AddModelError(nameof(vm.Photo), photoError);
        }

        var name = (vm.FullName ?? string.Empty).Trim();
        var phone = (vm.Phone ?? string.Empty).Trim();

        if (ModelState.IsValid && await db.PatientExists(name, DateOnly.FromDateTime(vm.DateOfBirth!.Value), phone))
            ModelState.AddModelError("", "A patient with the same name, date of birth and phone number is already registered.");

        if (!ModelState.IsValid)
            return View(vm);

        // 1) Save the photo file on disk
        var storedName = await photos.SaveAsync(vm.Photo!);

        // 2) Insert the patient row and the files row together (one SaveChanges = one transaction)

        var patient = new Patient
        {
            FullName = name,
            DateOfBirth = DateOnly.FromDateTime(vm.DateOfBirth!.Value),
            Phone = phone
        };
        patient.Files.Add(new FileRecord
        {
            UploadedBy = User.Id(),
            FileName = Path.GetFileName(vm.Photo!.FileName).TakeName(),
            FilePath = storedName,
            FileType = FileTypes.PatientImage
        });

        try
        {
            db.Patients.Add(patient);
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Do not leave an orphan file on disk if the database save failed
            photos.Delete(storedName);
            ModelState.AddModelError(string.Empty, "The patient could not be saved. Please try again.");
            return View(vm);
        }

        TempData["Success"] = $"Patient {patient.FullName} registered with ID {patient.PatientId}.";
        return RedirectToAction("Details", "Patients", new { id = patient.PatientId });
    }

}
