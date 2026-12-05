using HospitalIS.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Controllers;

// TEMPORARY placeholder: Member C replaces this file with the real list/edit/delete
public class PatientsController : Controller
{
    private readonly AppDbContext _db;
    public PatientsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var list = await _db.Patients.OrderByDescending(p => p.PatientId).Take(20).ToListAsync();
        return View(list);
    }
}