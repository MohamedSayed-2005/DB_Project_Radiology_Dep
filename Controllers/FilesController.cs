using HospitalIS.Data;
using HospitalIS.Models;
using HospitalIS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Controllers;

public class FilesController(AppDbContext db, IWebHostEnvironment env) : Controller
{
    private string Folder => Path.Combine(env.ContentRootPath, "App_Data", "documents");

    [HttpGet]
    public async Task<IActionResult> Photo(string? name)
    {
        if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name)) return NotFound();
        var allowed = db.Patients.VisibleTo(User, db.Appointments);
        if (!await allowed.AnyAsync(p => p.Files.Any(f => f.FileType == FileTypes.PatientImage && f.FilePath == name)))
            return NotFound();
        var type = Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => null
        };
        var path = Path.Combine(env.WebRootPath, "uploads", "patients", name);
        if (type == null || !System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, type);
    }

    [Authorize(Roles = Roles.Patient + "," + Roles.Doctor), HttpGet]
    public async Task<IActionResult> Download(int id)
    {
        var userId = User.Id();
        var documents = db.Files.AsNoTracking().Where(f => f.FileId == id && f.FileType == FileTypes.ReportPdf &&
            f.Report != null && f.Report.Study.Appointment.PatientId == f.PatientId &&
            f.Report.AttachmentType == "PDF" && f.Report.AttachmentPath == f.FilePath);
        var file = User.IsInRole(Roles.Doctor)
            ? await documents.SingleOrDefaultAsync(f => f.Report!.Doctor.UserId == userId)
            : await documents.SingleOrDefaultAsync(f => f.Patient.UserId == userId && f.Report!.Status == ReportStatus.Final);
        if (file == null) return NotFound();
        var path = Path.Combine(Folder, Path.GetFileName(file.FilePath));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/pdf", file.FileName);
    }
}
