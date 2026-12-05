using HospitalIS.Data;
using HospitalIS.Models;
using HospitalIS.Services;
using HospitalIS.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Controllers;

// Whole controller requires login (global [Authorize] filter in Program.cs)
public class PatientRegistrationController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPhotoService _photos;

    public PatientRegistrationController(AppDbContext db, IPhotoService photos)
    {
        _db = db;
        _photos = photos;
    }

    [HttpGet]
    public IActionResult Create() => View(new PatientFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PatientFormViewModel vm)
    {
        var email = vm.Email?.Trim().ToLowerInvariant() ?? string.Empty;

        // Photo is required at registration
        if (vm.Photo == null || vm.Photo.Length == 0)
            ModelState.AddModelError(nameof(vm.Photo), "Please choose a patient photo.");
        else
        {
            var photoError = _photos.Validate(vm.Photo);
            if (photoError != null)
                ModelState.AddModelError(nameof(vm.Photo), photoError);
        }

        // Unique email
        if (!string.IsNullOrEmpty(email) && await _db.Patients.AnyAsync(p => p.Email == email))
            ModelState.AddModelError(nameof(vm.Email), "A patient with this email already exists.");

        if (!ModelState.IsValid)
            return View(vm);

        // Everything valid -> save the file, then the row
        var fileName = await _photos.SaveAsync(vm.Photo!);

        var patient = new Patient
        {
            FullName = vm.FullName.Trim(),
            DateOfBirth = DateOnly.FromDateTime(vm.DateOfBirth!.Value),
            Email = email,
            Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim(),
            PhotoPath = fileName
        };

        try
        {
            _db.Patients.Add(patient);
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // e.g. two people registered the same email at the same moment: do not keep an orphan file
            _photos.Delete(fileName);
            ModelState.AddModelError(string.Empty, "The patient could not be saved. Please check the details and try again.");
            return View(vm);
        }

        TempData["Success"] = $"Patient {patient.FullName} registered with ID {patient.PatientId}.";
        return Redirect("/Patients");   // Member C's list page
    }
}
