using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin,Personnel")]
public sealed class ChambresController(HotelContext db, HotelPictures pictures) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Rooms.Include(r => r.RoomType).OrderBy(r => r.RoomNumber).ToListAsync());

    public async Task<IActionResult> Types() =>
        View(await db.RoomTypes.OrderBy(t => t.Name).ToListAsync());

    [Authorize(Roles = "Admin"), HttpGet]
    public async Task<IActionResult> TypeCreate(int id = 0)
    {
        var type = id == 0 ? new RoomType() : await db.RoomTypes.FindAsync(id);
        return type == null ? NotFound() : View(type);
    }

    [Authorize(Roles = "Admin"), HttpPost]
    public async Task<IActionResult> TypeCreate(
        [Bind("Id,Name,Description,BasePrice,Capacity,Amenities")] RoomType input
    )
    {
        var type = input.Id == 0 ? new RoomType() : await db.RoomTypes.FindAsync(input.Id);
        if (type == null)
            return NotFound();
        input.ImageUrl = type.ImageUrl;
        input.ExtraPhotos = type.ExtraPhotos;
        if (input.BasePrice < 0 || input.Capacity < 1)
            ModelState.AddModelError("", "Vérifiez le tarif et la capacité.");
        if (!ModelState.IsValid)
            return View(input);
        type.Name = input.Name;
        type.Description = input.Description;
        type.Amenities = input.Amenities;
        type.Capacity = input.Capacity;
        type.BasePrice = input.BasePrice;
        if (type.Id == 0)
            db.RoomTypes.Add(type);
        try
        {
            await pictures.Update(type, await Request.ReadFormAsync(), db);
        }
        catch (InvalidDataException)
        {
            ModelState.AddModelError(
                "",
                "Photo invalide. Utilisez un fichier JPG, PNG ou WebP de 5 Mo et 24 mégapixels maximum."
            );
            return View(input);
        }
        TempData["Success"] = "Modifications enregistrées.";
        return RedirectToAction(nameof(Types));
    }

    private async Task<IActionResult> RoomForm(Room room)
    {
        ViewBag.Types = await db.RoomTypes.OrderBy(t => t.Name).ToListAsync();
        return View(room);
    }

    [Authorize(Roles = "Admin"), HttpGet]
    public Task<IActionResult> Create() => RoomForm(new Room());

    [Authorize(Roles = "Admin"), HttpPost]
    public async Task<IActionResult> Create([Bind("RoomNumber,Floor,RoomTypeId,Status")] Room room)
    {
        if (!await ValidRoom(room))
            return await RoomForm(room);
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> ValidRoom(Room room)
    {
        if (
            !await db.RoomTypes.AnyAsync(t => t.Id == room.RoomTypeId)
            || room.Status is not ("Disponible" or "Hors service" or "Occupée")
            || await db.Rooms.AnyAsync(r => r.Id != room.Id && r.RoomNumber == room.RoomNumber)
        )
            ModelState.AddModelError("", "Vérifiez le type, le statut et le numéro de chambre.");
        return ModelState.IsValid;
    }

    [Authorize(Roles = "Admin"), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var room = await db.Rooms.FindAsync(id);
        return room == null ? NotFound() : await RoomForm(room);
    }

    [Authorize(Roles = "Admin"), HttpPost]
    public async Task<IActionResult> Edit(int id, Room input)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room == null)
            return NotFound();
        input.Id = id;
        if (!await ValidRoom(input))
            return await RoomForm(input);
        room.RoomNumber = input.RoomNumber;
        room.Floor = input.Floor;
        room.RoomTypeId = input.RoomTypeId;
        room.Status = input.Status;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Disponibilite(int id, string status)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room == null)
            return NotFound();
        if (room.Status == "Occupée" || status is not ("Disponible" or "Hors service"))
            return BadRequest();
        room.Status = status;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
