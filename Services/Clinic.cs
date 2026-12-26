using System.Security.Claims;
using HospitalIS.Models;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Services;

public static class Clinic
{
    public const int ExamMinutes = 30;

    public static IQueryable<AppUser> WithProfiles(this IQueryable<AppUser> accounts) =>
        accounts.Include(u => u.Role).Include(u => u.Doctor).Include(u => u.Technician)
            .Include(u => u.Staff).Include(u => u.Patient);

    public static IQueryable<Appointment> WithDetails(this IQueryable<Appointment> visits) =>
        visits.Include(a => a.Patient).Include(a => a.Doctor).Include(a => a.Technician)
            .Include(a => a.ExamType).ThenInclude(x => x.Modality)
            .Include(a => a.ExamType).ThenInclude(x => x.ConfigType)
            .Include(a => a.Study).ThenInclude(s => s!.Performer);
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
    public static DateTime Now => Local(DateTime.UtcNow);
    public static string TakeName(this string file) => file.Length <= 255 ? file : file[..255];
    public static DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
    public static string Stamp(DateTime utc) => Local(utc).ToString("dd MMM yyyy · HH:mm");
    public static bool TryUtc(DateTime time, out DateTime utc)
    {
        var local = DateTime.SpecifyKind(time, DateTimeKind.Unspecified);
        utc = default;
        if (Zone.IsInvalidTime(local) || Zone.IsAmbiguousTime(local)) return false;
        utc = TimeZoneInfo.ConvertTimeToUtc(local, Zone);
        return true;
    }
    public static int Id(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public static bool Reception(this ClaimsPrincipal user) =>
        user.IsInRole(Roles.Admin) || user.IsInRole(Roles.Staff);
    public static IQueryable<Appointment> VisibleTo(this IQueryable<Appointment> query, ClaimsPrincipal user)
    {
        if (user.Reception()) return query;
        var id = user.Id();
        if (user.IsInRole(Roles.Doctor)) return query.Where(a => a.Doctor.UserId == id);
        if (user.IsInRole(Roles.Technician)) return query.Where(a => a.Technician.UserId == id);
        if (user.IsInRole(Roles.Patient)) return query.Where(a => a.Patient.UserId == id);
        return query.Where(a => false);
    }
    // Use the same search rules on the patient list and the booking form.
    public static IQueryable<Patient> Matching(this IQueryable<Patient> patients, string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return patients;
        var term = search.Trim().TrimStart('#').ToLower();
        return patients.Where(p => p.FullName.ToLower().Contains(term)
            || p.Phone.Contains(term) || p.PatientId.ToString().Contains(term));
    }

    public static IQueryable<Patient> VisibleTo(this IQueryable<Patient> query, ClaimsPrincipal user, IQueryable<Appointment> visits)
    {
        if (user.Reception()) return query;
        var id = user.Id();
        if (user.IsInRole(Roles.Doctor))
            return query.Where(p => visits.Any(a => a.PatientId == p.PatientId && a.Doctor.UserId == id));
        if (user.IsInRole(Roles.Patient)) return query.Where(p => p.UserId == id);
        return query.Where(p => false);
    }
}
