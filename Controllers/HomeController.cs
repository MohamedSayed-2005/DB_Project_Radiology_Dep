using HospitalIS.Data;
using HospitalIS.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalIS.Controllers;

[AllowAnonymous]
public class HomeController(AppDbContext db) : Controller
{
    [HttpGet] public IActionResult Index() => View();
    [HttpGet] public IActionResult Contact() => View(new Inquiry());

    [HttpPost]
    public async Task<IActionResult> Contact([Bind("Name,Email,Message")] Inquiry input)
    {
        if (!ModelState.IsValid) return View(input);
        db.Inquiries.Add(input);
        await db.SaveChangesAsync();
        TempData["Success"] = "Thanks for getting in touch. Your message has been sent to reception.";
        return RedirectToAction(nameof(Contact));
    }

    [IgnoreAntiforgeryToken]
    public IActionResult StatusPage(int code)
    {
        Response.StatusCode = code is >= 400 and <= 599 ? code : 404;
        return View("Error", Response.StatusCode);
    }

    [IgnoreAntiforgeryToken]
    public IActionResult Error() => StatusPage(500);
}
