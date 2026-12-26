using HospitalIS.Data;
using HospitalIS.Models;
using HospitalIS.Services;
using HospitalIS.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalIS.Controllers;

public class AppointmentsController(AppDbContext db, CalendarSync calendar, IWebHostEnvironment env) : Controller
{
    private IQueryable<Appointment> Visits => db.Appointments.VisibleTo(User)
        .WithDetails();

    [HttpGet]
    public async Task<IActionResult> Index(string? status, string? search)
    {
        var query = Visits.AsNoTracking();
        if (User.IsInRole(Roles.Doctor)) query = query.Include(a => a.Study).ThenInclude(s => s!.Report);
        if (Enum.TryParse<VisitStatus>(status, out var state) && Enum.IsDefined(state))
            query = query.Where(a => a.Status == state);
        else if (status == "Draft" && (User.IsInRole(Roles.Doctor) || User.IsInRole(Roles.Admin)))
            query = query.Where(a => a.Study != null && a.Study.Report != null && a.Study.Report.Status == ReportStatus.Draft);
        else if (status == "Pending" && User.Reception()) query = query.Where(a => a.CalendarPending);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a => a.Patient.FullName.ToLower().Contains(term) ||
                a.Doctor.FullName.ToLower().Contains(term) || a.AppointmentId.ToString() == term);
        }
        var visits = await query.OrderBy(a => a.Status != VisitStatus.Booked)
            .ThenBy(a => a.Status == VisitStatus.Booked ? a.StartsAt : DateTime.UnixEpoch)
            .ThenByDescending(a => a.StartsAt).ToListAsync();
        return View(new ScheduleViewModel(visits, status, search));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var query = Visits.AsNoTracking();
        if (User.IsInRole(Roles.Doctor) || User.IsInRole(Roles.Patient))
            query = query.Include(a => a.Study).ThenInclude(s => s!.Report).ThenInclude(r => r!.Files);
        if (User.Reception()) query = query.Include(a => a.Creator);
        var visit = await query.SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (visit?.Study is { } study && User.IsInRole(Roles.Patient) && study.Report?.Status != ReportStatus.Final)
            study.Report = null;
        return visit == null ? NotFound() : View(visit);
    }

    private async Task<IActionResult> BookingView(BookingForm form)
    {
        if (form.PatientId > 0)
            form.PatientName = await db.Patients.Where(p => p.PatientId == form.PatientId)
                .Select(p => p.FullName).SingleOrDefaultAsync();
        form.Doctors = await db.Doctors.AsNoTracking().Where(d => d.User.Status == AccountStatus.Active).OrderBy(d => d.FullName).ToListAsync();
        form.Technicians = await db.Technicians.AsNoTracking().Where(t => t.User.Status == AccountStatus.Active).OrderBy(t => t.FullName).ToListAsync();
        form.Exams = await db.ExamTypes.AsNoTracking().Include(x => x.Modality).Include(x => x.ConfigType)
            .OrderBy(x => x.Modality.Name).ThenBy(x => x.Name).ToListAsync();
        return View("Book", form);
    }

    [Authorize(Roles = Roles.Reception), HttpGet]
    public Task<IActionResult> Book(int patientId = 0, int doctorId = 0)
    {
        var next = Clinic.Now.AddMinutes(15);
        return BookingView(new BookingForm { PatientId = patientId, DoctorId = doctorId, LocalStart = next, Priority = Priority.Routine });
    }

    // Booking and rescheduling use the same duration and overlap check.
    private async Task<string?> SaveTime(Appointment visit, DateTime? localStart)
    {
        if (localStart == null || localStart.Value.Year > 9998 || localStart.Value.Second != 0 ||
            !Clinic.TryUtc(localStart.Value, out var start) || start <= DateTime.UtcNow)
            return "Choose a valid future time in Cairo.";

        bool isNew = visit.AppointmentId == 0;
        if (!isNew && visit.StartsAt == start) return "Choose a different time to reschedule.";

        // Serialize the short check-and-save step so two receptionists cannot reserve overlapping exams.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE appointments IN SHARE ROW EXCLUSIVE MODE");
        var earliest = start.AddMinutes(-Clinic.ExamMinutes);
        var end = start.AddMinutes(Clinic.ExamMinutes);
        // Check access inside the booking lock in case a clinician has just been archived.
        if (!await db.Doctors.AnyAsync(d => d.DoctorId == visit.DoctorId && d.User.Status == AccountStatus.Active))
            return "Choose an active radiologist.";
        if (!await db.Technicians.AnyAsync(t => t.TechnicianId == visit.TechnicianId && t.User.Status == AccountStatus.Active))
            return "Choose an active technician.";

        var conflict = await db.Appointments.Where(a =>
            a.AppointmentId != visit.AppointmentId && a.Status != VisitStatus.Cancelled &&
            a.StartsAt > earliest && a.StartsAt < end &&
            (a.PatientId == visit.PatientId || a.DoctorId == visit.DoctorId || a.TechnicianId == visit.TechnicianId))
            .OrderBy(a => a.StartsAt).FirstOrDefaultAsync();
        if (conflict != null)
        {
            var people = new List<string>();
            if (conflict.PatientId == visit.PatientId) people.Add("Patient");
            if (conflict.DoctorId == visit.DoctorId) people.Add("Radiologist");
            if (conflict.TechnicianId == visit.TechnicianId) people.Add("Technician");
            var from = Clinic.Local(conflict.StartsAt);
            var until = Clinic.Local(conflict.StartsAt.AddMinutes(Clinic.ExamMinutes));
            return $"{string.Join(", ", people)} already booked for appointment #{conflict.AppointmentId} " +
                $"({from:dd MMM yyyy, HH:mm}–{until:HH:mm} Cairo time). Choose another time.";
        }

        visit.StartsAt = start;
        visit.CalendarPending = true;
        if (isNew) db.Appointments.Add(visit);
        else
        {
            visit.RescheduledAt = DateTime.UtcNow;
            visit.Revision++;
        }

        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return null;
        }
        catch (DbUpdateConcurrencyException) { return "This appointment has changed. Refresh and try again."; }
        catch (DbUpdateException) { return "Could not save the booking. Check the participants and time."; }
    }

    [Authorize(Roles = Roles.Reception), HttpPost]
    public async Task<IActionResult> Book(BookingForm form)
    {
        if (!ModelState.IsValid) return await BookingView(form);
        // Resolve the three choices against the actual catalog, including on direct form submissions.
        var exam = await db.ExamTypes.SingleOrDefaultAsync(x => x.ModalityId == form.ModalityId
            && x.Name == form.BodyPart && x.ConfigTypeId == form.ConfigTypeId);
        if (exam == null) ModelState.AddModelError("ConfigTypeId", "Choose a valid modality, body part and configuration.");
        if (!await db.Patients.AnyAsync(p => p.PatientId == form.PatientId)) ModelState.AddModelError("PatientId", "Choose a patient.");
        if (!ModelState.IsValid) return await BookingView(form);
        var visit = new Appointment { DoctorId = form.DoctorId, PatientId = form.PatientId, TechnicianId = form.TechnicianId,
            CreatedBy = User.Id(), Priority = form.Priority!.Value, ExamTypeId = exam!.ExamTypeId,
            Request = form.Request.Trim() };
        var error = await SaveTime(visit, form.LocalStart);
        if (error != null)
        {
            ModelState.AddModelError("LocalStart", error);
            return await BookingView(form);
        }
        return await SyncAndReturn(visit.AppointmentId, "Appointment booked.");
    }

    [Authorize(Roles = Roles.Reception), HttpPost]
    public async Task<IActionResult> Reschedule(int id, DateTime? localStart, int revision)
    {
        var visit = await Visits.SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (visit == null) return NotFound();
        if (visit.Status != VisitStatus.Booked || visit.Revision != revision) return Changed(id);
        var error = await SaveTime(visit, localStart);
        if (error != null) return Back(id, error);
        return await SyncAndReturn(id, "Appointment rescheduled.");
    }

    [Authorize(Roles = Roles.Reception), HttpPost]
    public async Task<IActionResult> Cancel(int id, int revision)
    {
        var visit = await Visits.SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (visit == null) return NotFound();
        if (visit.Status != VisitStatus.Booked || visit.Revision != revision) return Changed(id);
        visit.Status = VisitStatus.Cancelled;
        visit.CancelledAt = DateTime.UtcNow;
        visit.CalendarPending = true;
        visit.Revision++;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Changed(id); }
        return await SyncAndReturn(id, "Appointment cancelled.");
    }

    [Authorize(Roles = Roles.Reception), HttpPost]
    public async Task<IActionResult> Retry(int id)
    {
        if (!await db.Appointments.AnyAsync(a => a.AppointmentId == id)) return NotFound();
        return await SyncAndReturn(id, "Calendar checked.");
    }

    private async Task<IActionResult> SyncAndReturn(int id, string message)
    {
        if (await calendar.SendAsync(id)) TempData["Success"] = message + " Calendar synced.";
        else TempData["Error"] = message + " Calendar sync is pending. We’ll retry automatically.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Technician), HttpPost]
    public async Task<IActionResult> Perform(int id, int revision)
    {
        var techId = await db.Technicians.Where(t => t.UserId == User.Id())
            .Select(t => (int?)t.TechnicianId).SingleOrDefaultAsync();
        if (techId == null) return Forbid();
        var visit = await db.Appointments.Include(a => a.Study)
            .SingleOrDefaultAsync(a => a.AppointmentId == id && a.TechnicianId == techId);
        if (visit == null) return NotFound();
        if (visit.Revision != revision || visit.Status != VisitStatus.Booked || visit.Study != null) return Changed(id);
        if (Clinic.Local(visit.StartsAt).Date > Clinic.Now.Date)
            return Back(id, "Completion opens on the examination date.");
        visit.Study = new Study { DoctorId = visit.DoctorId, PerformedBy = techId.Value, PerformedAt = DateTime.UtcNow };
        visit.Status = VisitStatus.Performed;
        visit.Revision++;
        // The unique study and the status update commit or roll back together.
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Changed(id); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        { return Changed(id); }
        TempData["Success"] = "Examination performed. The study is ready for the assigned radiologist.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Doctor), HttpPost, RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Report(int id, int revision, string? findings, string? impression,
        string? decision, IFormFile? document)
    {
        var visit = await db.Appointments.VisibleTo(User).Include(a => a.Study).ThenInclude(s => s!.Report)
            .SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (visit == null) return NotFound();
        if (visit.Status != VisitStatus.Performed || visit.Study == null || visit.Revision != revision ||
            visit.Report?.Status == ReportStatus.Final) return Changed(id);
        if (decision is not ("Draft" or "Final")) return BadRequest();
        findings = findings?.Trim() ?? "";
        impression = impression?.Trim() ?? "";
        var finalize = decision == "Final";
        if (findings.Length > 4000 || impression.Length > 2000)
            return Back(id, "Findings are limited to 4,000 characters and impression to 2,000.");
        if (finalize && (findings.Length == 0 || impression.Length == 0))
            return Back(id, "Both findings and impression are required to finalize a report.");
        if (!finalize && findings.Length == 0 && impression.Length == 0 && document == null)
            return Back(id, "Add findings, an impression or a PDF before saving a draft.");
        if (document != null && !ValidPdf(document))
            return Back(id, "Choose a valid PDF report up to 10 MB.");

        var report = visit.Study.Report ??= new Report { StudyId = visit.Study.StudyId, DoctorId = visit.DoctorId };
        report.Findings = findings;
        report.Impression = impression;
        if (finalize)
        {
            report.Status = ReportStatus.Final;
            report.ReportedAt = DateTime.UtcNow;
            visit.Status = VisitStatus.Reported;
        }
        visit.Revision++;
        string? path = null;
        try
        {
            if (document != null)
            {
                var folder = Path.Combine(env.ContentRootPath, "App_Data", "documents");
                Directory.CreateDirectory(folder);
                var stored = Guid.NewGuid().ToString("N");
                path = Path.Combine(folder, stored);
                await using (var target = new FileStream(path, FileMode.CreateNew))
                    await document.CopyToAsync(target);
                report.AttachmentName = Path.GetFileName(document.FileName).TakeName();
                report.AttachmentPath = stored;
                report.AttachmentType = "PDF";
                report.Files.Add(new FileRecord { PatientId = visit.PatientId, UploadedBy = User.Id(),
                    FileName = report.AttachmentName, FilePath = stored, FileType = FileTypes.ReportPdf });
            }
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException or IOException or UnauthorizedAccessException)
        {
            if (path != null && System.IO.File.Exists(path)) System.IO.File.Delete(path);
            return Back(id, "Could not save this report. Review the current version and try again.");
        }
        TempData["Success"] = finalize ? "Report finalized and released to the patient." : "Draft saved privately.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private static bool ValidPdf(IFormFile file)
    {
        if (file.Length is < 12 or > 10 * 1024 * 1024 ||
            !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase)) return false;
        using var input = file.OpenReadStream();
        Span<byte> header = stackalloc byte[5];
        input.ReadExactly(header);
        return header.SequenceEqual("%PDF-"u8);
    }

    private IActionResult Changed(int id) => Back(id, "This visit has changed. Review the current stage before continuing.");
    private IActionResult Back(int id, string message)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }
}
