using HospitalIS.Data;
using HospitalIS.Services;
using Microsoft.AspNetCore.Identity;
using HospitalIS.Models;
using HospitalIS.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Controllers;

[Authorize(Roles = Roles.Reception)]
public class AdminController(AppDbContext db, IPasswordHasher<AppUser> hasher) : Controller
{
    [Authorize(Roles = Roles.Admin), HttpGet]
    public async Task<IActionResult> Index()
    {
        var counts = await db.Appointments.GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Total = g.Count() }).ToDictionaryAsync(x => x.Status, x => x.Total);
        var performed = await db.Studies.Select(s => s.PerformedAt).ToListAsync();
        var monthly = performed.GroupBy(t => Clinic.Local(t).ToString("yyyy-MM"))
            .OrderByDescending(g => g.Key).Select(g => new MonthCount(g.Key, g.Count())).ToList();
        var doctors = await db.Doctors.Where(d => d.User.Status == AccountStatus.Active).OrderBy(d => d.FullName).Select(d => new Workload(d.FullName,
            db.Appointments.Count(a => a.DoctorId == d.DoctorId && a.Status != VisitStatus.Cancelled),
            db.Appointments.Count(a => a.DoctorId == d.DoctorId && a.Status == VisitStatus.Performed),
            db.Reports.Count(r => r.DoctorId == d.DoctorId && r.Status == ReportStatus.Final))).ToListAsync();
        var techs = await db.Technicians.Where(t => t.User.Status == AccountStatus.Active).OrderBy(t => t.FullName).Select(t => new Workload(t.FullName,
            db.Appointments.Count(a => a.TechnicianId == t.TechnicianId && a.Status != VisitStatus.Cancelled),
            db.Appointments.Count(a => a.TechnicianId == t.TechnicianId && a.Status == VisitStatus.Booked),
            db.Studies.Count(s => s.PerformedBy == t.TechnicianId))).ToListAsync();
        return View(new DashboardViewModel(await db.Patients.CountAsync(), doctors.Count, techs.Count,
            await db.Staff.CountAsync(s => s.User.Status == AccountStatus.Active), await db.Appointments.CountAsync(a => a.CalendarPending),
            await db.Inquiries.CountAsync(i => i.ResolvedAt == null), counts,
            await db.Reports.CountAsync(r => r.Status == ReportStatus.Draft),
            await db.Reports.CountAsync(r => r.Status == ReportStatus.Final), monthly, doctors, techs));
    }

    [Authorize(Roles = Roles.Admin), HttpGet]
    public async Task<IActionResult> Employees(string? role, string status = "Current")
    {
        var accounts = db.Users.AsNoTracking().WithProfiles();
        if (!string.IsNullOrEmpty(role))
            accounts = accounts.Where(u => u.Role.RoleName == role);

        if (status == "Current")
            accounts = accounts.Where(u => u.Status != AccountStatus.Archived);
        else if (Enum.TryParse<AccountStatus>(status, out var state) && Enum.IsDefined(state))
            accounts = accounts.Where(u => u.Status == state);
        else if (status != "All") return BadRequest();

        var users = await accounts.OrderBy(u => u.Role.RoleName).ThenBy(u => u.Email).ToListAsync();
        var doctors = users.Where(u => u.Doctor != null && u.Status == AccountStatus.Active).Select(u => u.Doctor!)
            .OrderBy(d => d.FullName).ToList();
        return View(new EmployeeDirectory(users, doctors, role, status));
    }

    [Authorize(Roles = Roles.Admin), HttpGet]
    public IActionResult CreateEmployee() => View(new EmployeeForm());

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> CreateEmployee(EmployeeForm form)
    {
        if (!Roles.Employees.Contains(form.Role)) ModelState.AddModelError("", "Choose an employee role.");
        ValidateProfile(form, form.Role);
        if (form.Role != Roles.Doctor && !string.IsNullOrWhiteSpace(form.CalendarId))
            ModelState.AddModelError("", "Only radiologists can have a calendar.");
        if (!ModelState.IsValid) return View(form);
        var email = form.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
        {
            ModelState.AddModelError("", "This is a duplicate email. Use a unique employee email.");
            return View(form);
        }
        var user = new AppUser { Email = email,
            Role = await db.Roles.SingleAsync(r => r.RoleName == form.Role) };
        user.PasswordHash = hasher.HashPassword(user, form.Password);
        db.Users.Add(user);
        var name = form.FullName?.Trim() ?? "";
        var phone = form.Phone?.Trim() ?? "";
        switch (form.Role)
        {
            case Roles.Doctor:
                db.Doctors.Add(new Doctor { User = user, FullName = name, Phone = phone, CalendarId = form.CalendarId?.Trim() });
                break;
            case Roles.Technician:
                db.Technicians.Add(new Technician { User = user, FullName = name, Phone = phone });
                break;
            case Roles.Staff:
                db.Staff.Add(new Staff { User = user, FullName = name, Phone = phone });
                break;
        }
        // EF commits the account and its dependent profile as one transaction.
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Could not create the account. Check for a duplicate email or calendar ID.");
            return View(form);
        }
        TempData["Success"] = "Account created. Give the employee their credentials privately.";
        return RedirectToAction(nameof(Employees));
    }

    private void ValidateProfile(AccountDetails form, string role)
    {
        if (role != Roles.Admin && (string.IsNullOrWhiteSpace(form.FullName) ||
            form.FullName.Trim().Length < 3 || string.IsNullOrWhiteSpace(form.Phone)))
            ModelState.AddModelError("", "Full name and phone are required for this role.");
    }

    [Authorize(Roles = Roles.Admin), HttpGet]
    public async Task<IActionResult> EditAccount(int id)
    {
        var user = await db.Users.WithProfiles().SingleOrDefaultAsync(u => u.UserId == id);
        if (user == null || user.Status == AccountStatus.Archived) return NotFound();
        return View(new EditAccountForm {
            UserId = id, Role = user.Role.RoleName, Email = user.Email, Status = user.Status,
            FullName = user.ProfileName, Phone = user.ProfilePhone
        });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> EditAccount(int id, EditAccountForm form)
    {
        var user = await db.Users.WithProfiles().SingleOrDefaultAsync(u => u.UserId == id);
        if (user == null || user.Status == AccountStatus.Archived) return NotFound();
        // The existing profile determines the role, even if the submitted form was modified.
        form.UserId = id;
        form.Role = user.Role.RoleName;
        ValidateProfile(form, form.Role);
        if (form.Status != AccountStatus.Active && form.Status != AccountStatus.Disabled)
            return BadRequest();
        if (id == User.Id() && form.Status != AccountStatus.Active)
            ModelState.AddModelError("", "You cannot disable your own account.");
        if (!ModelState.IsValid) return View(form);

        user.Email = form.Email.Trim().ToLowerInvariant();
        if (user.Status != form.Status || !string.IsNullOrEmpty(form.Password)) user.LoginVersion++;
        user.Status = form.Status;
        if (!string.IsNullOrEmpty(form.Password))
            user.PasswordHash = hasher.HashPassword(user, form.Password);

        var name = form.FullName?.Trim() ?? "";
        var phone = form.Phone?.Trim() ?? "";
        if (user.Patient != null && await db.PatientExists(name, user.Patient.DateOfBirth, phone, user.Patient.PatientId))
        {
            ModelState.AddModelError("", "Another patient already has those details.");
            return View(form);
        }
        user.UpdateContact(name, phone);

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Could not save the account. Check for a duplicate email.");
            return View(form);
        }
        TempData["Success"] = "Account updated.";
        return RedirectToAction(nameof(Employees));
    }

    [Authorize(Roles = Roles.Admin), HttpGet]
    public async Task<IActionResult> ArchivedProfile(int id)
    {
        var user = await db.Users.AsNoTracking().WithProfiles()
            .SingleOrDefaultAsync(u => u.UserId == id && u.Status == AccountStatus.Archived);
        return user == null ? NotFound() : View(user);
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> ArchiveAccount(int id)
    {
        if (id == User.Id()) return BadRequest("You cannot archive your own account.");

        // Use the same lock as booking. An exam cannot be assigned during this check.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE appointments IN SHARE ROW EXCLUSIVE MODE");
        var user = await db.Users.WithProfiles().SingleOrDefaultAsync(u => u.UserId == id);
        if (user == null || user.Status == AccountStatus.Archived) return NotFound();

        var pending = await db.Appointments.Where(a =>
            (a.Technician.UserId == id && a.Status == VisitStatus.Booked) ||
            (a.Doctor.UserId == id && (a.Status == VisitStatus.Booked || a.Status == VisitStatus.Performed)))
            .OrderBy(a => a.StartsAt).FirstOrDefaultAsync();
        if (pending != null)
        {
            TempData["Error"] = pending.Status == VisitStatus.Booked
                ? $"Appointment #{pending.AppointmentId} is still booked. Complete or cancel it before archiving. You can disable sign-in immediately."
                : $"Appointment #{pending.AppointmentId} needs a final report before archiving. You can disable sign-in immediately.";
            return RedirectToAction(nameof(Employees));
        }

        // Keep the original IDs on every appointment, study, report and file.
        user.Status = AccountStatus.Archived;
        user.LoginVersion++;
        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["Success"] = "Account archived. Its profile and history are preserved.";
        }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "This account changed. Refresh and try again."; }
        return RedirectToAction(nameof(Employees));
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Calendar(int id, string? calendarId)
    {
        var doctor = await db.Doctors.SingleOrDefaultAsync(d => d.DoctorId == id && d.User.Status == AccountStatus.Active);
        if (doctor == null) return NotFound();
        calendarId = calendarId?.Trim();
        if (string.IsNullOrWhiteSpace(calendarId) || calendarId.Length > 255)
            TempData["Error"] = "Provide a Google Calendar ID.";
        else if (doctor.CalendarId != null && await db.Appointments.AnyAsync(a => a.DoctorId == id && a.CalendarPublished))
            TempData["Error"] = "This calendar is linked to published visits. Keep the original ID to preserve event links.";
        else
        {
            doctor.CalendarId = calendarId;
            try
            {
                await db.SaveChangesAsync();
                TempData["Success"] = "Calendar ID saved. Pending events will retry automatically.";
            }
            catch (DbUpdateException) { TempData["Error"] = "This calendar is already assigned."; }
        }
        return RedirectToAction(nameof(Employees));
    }

    [HttpGet]
    public async Task<IActionResult> Inquiries() => View(await db.Inquiries.AsNoTracking()
        .OrderBy(i => i.ResolvedAt != null).ThenByDescending(i => i.SubmittedAt).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Resolve(int id)
    {
        var message = await db.Inquiries.FindAsync(id);
        if (message == null) return NotFound();
        message.ResolvedAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Inquiries));
    }
}
