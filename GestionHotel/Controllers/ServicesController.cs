using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin")]
public sealed class ServicesController(HotelContext db) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Services.OrderBy(x => x.Name).ToListAsync());

    public IActionResult Create() => View(new HotelService());

    [HttpPost]
    public async Task<IActionResult> Create(HotelService x)
    {
        if (!ModelState.IsValid || x.Price < 0)
            return View(x);
        db.Services.Add(x);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var x = await db.Services.FindAsync(id);
        return x is null ? NotFound() : View(x);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, HotelService input)
    {
        var x = await db.Services.FindAsync(id);
        if (x is null)
            return NotFound();
        if (!ModelState.IsValid)
            return View(input);
        x.Name = input.Name;
        x.Description = input.Description;
        x.Price = input.Price;
        x.IsAvailable = input.IsAvailable;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
