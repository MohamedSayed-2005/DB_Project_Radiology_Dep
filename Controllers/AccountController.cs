using System.Security.Claims;
using HospitalIS.Data;
using HospitalIS.Models;
using HospitalIS.Services;
using HospitalIS.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Controllers;

public class AccountController(AppDbContext db, IPasswordHasher<AppUser> hasher, IPhotoService photos) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction(nameof(Portal));

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Portal));
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
            return View(model);

        var email = model.Email.Trim().ToLowerInvariant();
        var user = await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email);

        // Same message for "no such user" and "wrong password" (do not reveal which one)
        var ok = user != null && user.Status == AccountStatus.Active &&
                 hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password) != PasswordVerificationResult.Failed;
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user!.UserId.ToString()),
            new(ClaimTypes.Name, user.Email),
            new("login_version", user.LoginVersion.ToString()),
            new(ClaimTypes.Role, user.Role.RoleName)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Portal));
    }

    [HttpGet]
    public IActionResult Portal()
    {
        if (User.IsInRole(Roles.Admin)) return RedirectToAction("Index", "Admin");
        if (User.IsInRole(Roles.Patient)) return RedirectToAction("Mine", "Patients");
        if (User.IsInRole(Roles.Doctor) || User.IsInRole(Roles.Technician)) return RedirectToAction("Index", "Appointments");
        return RedirectToAction("Index", "Patients");
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true
        ? RedirectToAction(nameof(Portal)) : View(new RegisterViewModel());

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel form)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Portal));
        if (form.Photo != null && photos.Validate(form.Photo) is string error)
            ModelState.AddModelError(nameof(form.Photo), error);
        if (!ModelState.IsValid) return View(form);
        var email = form.Email.Trim().ToLowerInvariant();
        var name = form.FullName.Trim();
        var phone = form.Phone.Trim();
        var dob = DateOnly.FromDateTime(form.DateOfBirth!.Value);
        if (await db.Users.AnyAsync(u => u.Email == email) ||
            await db.PatientExists(name, dob, phone))
        {
            ModelState.AddModelError("", "An account or record already exists. Sign in or contact reception.");
            return View(form);
        }
        // Never attach a public signup to someone else's clinical record.
        var user = new AppUser { Email = email, Role = await db.Roles.SingleAsync(r => r.RoleName == Roles.Patient) };
        user.PasswordHash = hasher.HashPassword(user, form.Password);
        var patient = new Patient { FullName = name, DateOfBirth = dob, Phone = phone, User = user };
        if (form.Photo != null)
            patient.Files.Add(new FileRecord { FilePath = await photos.SaveAsync(form.Photo), Uploader = user,
                FileName = Path.GetFileName(form.Photo.FileName).TakeName(), FileType = FileTypes.PatientImage });
        db.Patients.Add(patient);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            photos.Delete(patient.PhotoFileName);
            ModelState.AddModelError("", "We couldn't create the account. Check your details and try again.");
            return View(form);
        }
        TempData["Success"] = "Your patient account is ready. Sign in to view your record.";
        return RedirectToAction(nameof(Login));
    }

    [Authorize(Roles = Roles.Admin), HttpGet]
    public async Task<IActionResult> CreatePatientLogin(int id)
    {
        var patient = await db.Patients.AsNoTracking().SingleOrDefaultAsync(p => p.PatientId == id && p.UserId == null);
        if (patient == null) return NotFound();
        ViewBag.Patient = patient;
        return View(new PatientLoginForm());
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> CreatePatientLogin(int id, PatientLoginForm form)
    {
        var patient = await db.Patients.AsNoTracking().SingleOrDefaultAsync(p => p.PatientId == id && p.UserId == null);
        if (patient == null) return NotFound();
        ViewBag.Patient = patient;
        if (!ModelState.IsValid) return View(form);
        var user = new AppUser { Email = form.Email.Trim().ToLowerInvariant(),
            Role = await db.Roles.SingleAsync(r => r.RoleName == Roles.Patient) };
        user.PasswordHash = hasher.HashPassword(user, form.Password);
        await using var tx = await db.Database.BeginTransactionAsync();
        db.Users.Add(user);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Could not create this login. Check for a duplicate email.");
            return View(form);
        }
        // A concurrent request cannot replace an existing account.
        var linked = await db.Patients.Where(p => p.PatientId == id && p.UserId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.UserId, user.UserId));
        if (linked != 1)
        {
            ModelState.AddModelError("", "This patient already has a login or the record has been removed.");
            return View(form);
        }
        await tx.CommitAsync();
        TempData["Success"] = "Patient login created. Share the credentials privately and ask the patient to change their password.";
        return RedirectToAction("Details", "Patients", new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        if (User.IsInRole(Roles.Patient)) return RedirectToAction("Mine", "Patients");
        var id = User.Id();
        var user = await db.Users.AsNoTracking().WithProfiles().SingleAsync(u => u.UserId == id);
        var work = db.Appointments.AsNoTracking().VisibleTo(User).WithDetails().AsQueryable();
        if (user.Staff != null) work = work.Where(a => a.CreatedBy == id);
        if (user.Doctor != null) work = work.Include(a => a.Study).ThenInclude(s => s!.Report);
        var visits = User.IsInRole(Roles.Admin) ? new List<Appointment>()
            : await work.OrderByDescending(a => a.StartsAt).ToListAsync();
        return View(new AccountProfile(user, user.ProfileName, user.ProfilePhone, user.Doctor?.CalendarId, visits));
    }

    // Always use the signed-in account. Role, access, calendar and ID are not form fields.
    [HttpGet]
    public async Task<IActionResult> EditProfile()
    {
        var user = await db.Users.WithProfiles().SingleAsync(u => u.UserId == User.Id());
        return View(new MyProfileForm { Email = user.Email, FullName = user.ProfileName, Phone = user.ProfilePhone });
    }

    [HttpPost]
    public async Task<IActionResult> EditProfile(MyProfileForm form)
    {
        var user = await db.Users.WithProfiles().SingleAsync(u => u.UserId == User.Id());
        var editContact = user.Doctor != null || user.Staff != null || user.Technician != null;
        if (editContact && (string.IsNullOrWhiteSpace(form.Phone) || (form.FullName?.Trim().Length ?? 0) < 3))
            ModelState.AddModelError("", "Enter your full name and phone number.");
        if (!ModelState.IsValid) return View(form);

        var email = form.Email.Trim().ToLowerInvariant();
        bool changedEmail = email != user.Email;
        if (changedEmail)
        {
            if (string.IsNullOrEmpty(form.CurrentPassword) ||
                hasher.VerifyHashedPassword(user, user.PasswordHash, form.CurrentPassword) == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError("", "Enter your current password to change your sign-in email.");
                return View(form);
            }
            user.Email = email;
            user.LoginVersion++;
        }
        if (editContact) user.UpdateContact(form.FullName!.Trim(), form.Phone!.Trim());

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Could not save this profile. Check for a duplicate email or refresh the page.");
            return View(form);
        }
        if (changedEmail)
        {
            await HttpContext.SignOutAsync();
            TempData["Success"] = "Profile updated. Sign in with your new email.";
            return RedirectToAction(nameof(Login));
        }
        TempData["Success"] = "Profile updated.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public IActionResult Password() => View(new PasswordForm());

    [HttpPost]
    public async Task<IActionResult> Password(PasswordForm form)
    {
        if (!ModelState.IsValid) return View(form);
        var user = await db.Users.SingleAsync(u => u.UserId == User.Id());
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, form.CurrentPassword) == PasswordVerificationResult.Failed)
            ModelState.AddModelError("", "The current password is incorrect.");
        if (form.NewPassword == form.CurrentPassword)
            ModelState.AddModelError("", "Choose a different new password.");
        if (!ModelState.IsValid) return View(form);
        user.PasswordHash = hasher.HashPassword(user, form.NewPassword);
        user.LoginVersion++;
        await db.SaveChangesAsync();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Success"] = "Password changed. Please sign in again.";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }
}
