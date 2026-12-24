using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin,Personnel")]
public sealed class ClientsController(HotelContext db) : Controller
{
    public async Task<IActionResult> Index(string? q)
    {
        var guests = db.Guests.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            guests = guests.Where(g =>
                (g.FirstName + " " + g.LastName).Contains(q)
                || (g.LastName + " " + g.FirstName).Contains(q)
                || g.Email!.Contains(q)
                || g.Phone!.Contains(q)
                || g.IdentityNumber!.Contains(q)
            );
        }
        ViewBag.Query = q;
        return View(await guests.OrderBy(g => g.LastName).ThenBy(g => g.FirstName).ToListAsync());
    }

    public IActionResult Create() => View(new Guest());

    [HttpPost]
    public async Task<IActionResult> Create(Guest x)
    {
        if (!ModelState.IsValid)
            return View(x);
        db.Guests.Add(x);
        await db.SaveChangesAsync();
        TempData["Success"] = "Fiche client enregistrée.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var x = await db.Guests.FindAsync(id);
        return x is null ? NotFound() : View(x);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, Guest input)
    {
        var x = await db.Guests.FindAsync(id);
        if (x is null)
            return NotFound();
        if (!ModelState.IsValid)
            return View(input);
        x.FirstName = input.FirstName;
        x.LastName = input.LastName;
        x.Email = input.Email;
        x.Phone = input.Phone;
        x.IdentityNumber = input.IdentityNumber;
        await db.SaveChangesAsync();
        TempData["Success"] = "Fiche client enregistrée.";
        return RedirectToAction(nameof(Index));
    }
}
