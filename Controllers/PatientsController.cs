using HospitalIS.Data;
using HospitalIS.Models;
using HospitalIS.Services;
using HospitalIS.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Controllers;

public class PatientsController(AppDbContext db, IPhotoService photos) : Controller
{
    private const int PageSize = 10;

    [Authorize(Roles = Roles.Team)]
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        search = search?.Trim();

        var query = db.Patients.AsNoTracking().VisibleTo(User, db.Appointments).Matching(search);

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query
            .Include(p => p.Files.Where(f => f.FileType == FileTypes.PatientImage))
            .OrderBy(p => p.PatientId)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new PatientListViewModel
        {
            Items = items,
            Search = search,
            Page = page,
            PageSize = PageSize,
            TotalCount = total,
            TotalPages = totalPages
        });
    }

    [Authorize(Roles = Roles.Reception), HttpGet]
    public async Task<IActionResult> Search(string? term)
    {
        term = term?.Trim().TrimStart('#');
        if (string.IsNullOrWhiteSpace(term)) return Json(Array.Empty<object>());

        var matches = await db.Patients.Matching(term)
            .OrderByDescending(p => p.PatientId.ToString() == term)
            .ThenBy(p => p.FullName).ThenBy(p => p.PatientId)
            .Take(8)
            .Select(p => new { id = p.PatientId, name = p.FullName })
            .ToListAsync();
        return Json(matches);
    }

    [Authorize(Roles = Roles.Patient), HttpGet]
    public async Task<IActionResult> Mine()
    {
        var id = await db.Patients.Where(p => p.UserId == User.Id()).Select(p => p.PatientId).SingleOrDefaultAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Team + "," + Roles.Patient), HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var patient = await db.Patients.AsNoTracking().VisibleTo(User, db.Appointments)
            .Include(p => p.Files.Where(f => f.FileType == FileTypes.PatientImage))
            .SingleOrDefaultAsync(p => p.PatientId == id);
        if (patient == null) return NotFound();
        var visits = await db.Appointments.AsNoTracking().VisibleTo(User).Where(a => a.PatientId == id)
            .WithDetails().Include(a => a.Study).ThenInclude(s => s!.Report).ThenInclude(r => r!.Files)
            .OrderByDescending(a => a.StartsAt).ToListAsync();
        foreach (var visit in visits)
            if (visit.Study is { } study && (study.Report?.Status != ReportStatus.Final || User.Reception())) study.Report = null;
        return View(new ProfileViewModel(patient, visits));
    }

    [Authorize(Roles = Roles.Reception + "," + Roles.Patient)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var patient = await db.Patients.AsNoTracking().VisibleTo(User, db.Appointments)
            .Include(p => p.Files.Where(f => f.FileType == FileTypes.PatientImage))
            .FirstOrDefaultAsync(p => p.PatientId == id);
        if (patient == null) return NotFound();

        return View(new PatientFormViewModel
        {
            PatientId = patient.PatientId,
            FullName = patient.FullName,
            DateOfBirth = patient.DateOfBirth.ToDateTime(TimeOnly.MinValue),
            Phone = patient.Phone ?? string.Empty,
            ExistingPhotoPath = patient.PhotoFileName
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roles.Reception + "," + Roles.Patient)]
    public async Task<IActionResult> Edit(int id, PatientFormViewModel vm)
    {
        if (id != vm.PatientId) return BadRequest();

        var patient = await db.Patients.VisibleTo(User, db.Appointments).FirstOrDefaultAsync(p => p.PatientId == id);
        if (patient == null) return NotFound();

        var oldImages = await db.Files
            .Where(f => f.PatientId == id && f.FileType == FileTypes.PatientImage)
            .ToListAsync();
        var currentPhoto = oldImages.OrderByDescending(f => f.UploadedAt).Select(f => f.FilePath).FirstOrDefault();

        // The photo is optional on edit: only validate it when a new one was chosen
        var hasNewPhoto = vm.Photo != null && vm.Photo.Length > 0;
        if (hasNewPhoto)
        {
            var photoError = photos.Validate(vm.Photo!);
            if (photoError != null)
                ModelState.AddModelError(nameof(vm.Photo), photoError);
        }

        var name = (vm.FullName ?? string.Empty).Trim();
        var phone = (vm.Phone ?? string.Empty).Trim();

        if (ModelState.IsValid && await db.PatientExists(name, DateOnly.FromDateTime(vm.DateOfBirth!.Value), phone, id))
            ModelState.AddModelError("", "Another patient with the same name, date of birth and phone number already exists.");

        if (!ModelState.IsValid)
        {
            vm.ExistingPhotoPath = currentPhoto;
            return View(vm);
        }

        // New photo: save the file, add the new files row, remove the old row(s)
        string? newStoredName = null;
        if (hasNewPhoto)
        {
            newStoredName = await photos.SaveAsync(vm.Photo!);


            db.Files.RemoveRange(oldImages);
            db.Files.Add(new FileRecord
            {
                PatientId = id,
                UploadedBy = User.Id(),
                FileName = Path.GetFileName(vm.Photo!.FileName).TakeName(),
                FilePath = newStoredName,
                FileType = FileTypes.PatientImage
            });
        }

        patient.FullName = name;
        patient.DateOfBirth = DateOnly.FromDateTime(vm.DateOfBirth!.Value);
        patient.Phone = phone;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            if (newStoredName != null) photos.Delete(newStoredName);   // no orphan file
            ModelState.AddModelError(string.Empty, "The changes could not be saved. Please try again.");
            vm.ExistingPhotoPath = currentPhoto;
            return View(vm);
        }

        // Database is updated: now remove the replaced photo(s) from disk
        if (hasNewPhoto)
            foreach (var old in oldImages)
                photos.Delete(old.FilePath);

        TempData["Success"] = $"Patient {patient.FullName} (ID {patient.PatientId}) was updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Reception)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? search, int page = 1)
    {
        var patient = await db.Patients.FirstOrDefaultAsync(p => p.PatientId == id);
        if (patient == null)
        {
            TempData["Error"] = "That patient was not found (it may already be deleted).";
            return RedirectToAction(nameof(Index), new { search, page });
        }

        if (patient.UserId != null || await db.Appointments.AnyAsync(a => a.PatientId == id))
        {
            TempData["Error"] = "A record with a portal account or appointment history cannot be deleted.";
            return RedirectToAction(nameof(Index), new { search, page });
        }

        // Remember the photo file names BEFORE the rows disappear (files rows cascade with the patient)
        var photoNames = await db.Files
            .Where(f => f.PatientId == id && f.FileType == FileTypes.PatientImage)
            .Select(f => f.FilePath)
            .ToListAsync();

        try
        {
            db.Patients.Remove(patient);
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // In Phase 2 this happens when the patient still has appointments (history is protected)
            TempData["Error"] = $"Patient {patient.FullName} could not be deleted because other records depend on it.";
            return RedirectToAction(nameof(Index), new { search, page });
        }

        foreach (var file in photoNames)
            photos.Delete(file);

        TempData["Success"] = $"Patient {patient.FullName} (ID {id}) was deleted.";
        return RedirectToAction(nameof(Index), new { search, page });
    }

}
