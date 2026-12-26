using HospitalIS.Data;
using HospitalIS.Models;
using HospitalIS.Services;
using HospitalIS.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Controllers;

public class DoctorsController(AppDbContext db, DoctorCalendar calendar) : Controller
{
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Index() => View(await db.Doctors.AsNoTracking().Where(d => d.User.Status == AccountStatus.Active).OrderBy(d => d.FullName).ToListAsync());

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var doctor = await db.Doctors.AsNoTracking().SingleOrDefaultAsync(d => d.DoctorId == id && d.User.Status == AccountStatus.Active);
        return doctor == null ? NotFound() : View(doctor);
    }

    [Authorize(Roles = Roles.Team), HttpGet]
    public async Task<IActionResult> Calendar(int id)
    {
        var doctor = await db.Doctors.AsNoTracking().SingleOrDefaultAsync(d => d.DoctorId == id);
        if (doctor == null || (!User.Reception() && doctor.UserId != User.Id())) return NotFound();
        var visits = await db.Appointments.AsNoTracking().Where(a => a.DoctorId == id)
            .OrderByDescending(a => a.StartsAt).ToListAsync();
        return View(new CalendarViewModel(doctor, visits, calendar.IsConfigured(doctor)));
    }
}
