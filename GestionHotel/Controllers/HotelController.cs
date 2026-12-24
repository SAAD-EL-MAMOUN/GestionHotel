using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin")]
public class HotelController(HotelContext db, ITenantContext tenant, HotelPictures pictures)
    : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Tenants.SingleAsync(h => h.Id == tenant.TenantId));

    [HttpPost]
    public async Task<IActionResult> Index([Bind("Name,Address,Phone,Email,IsPublic")] Tenant input)
    {
        var hotel = await db.Tenants.SingleAsync(h => h.Id == tenant.TenantId);
        input.ImageUrl = hotel.ImageUrl;
        input.ExtraPhotos = hotel.ExtraPhotos;
        if (!ModelState.IsValid)
            return View(input);
        hotel.Name = input.Name;
        hotel.Address = input.Address;
        hotel.Phone = input.Phone;
        hotel.Email = input.Email;
        hotel.IsPublic = input.IsPublic;
        try
        {
            await pictures.Update(hotel, await Request.ReadFormAsync(), db);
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
        TempData["Success"] = "Hôtel mis à jour.";
        return RedirectToAction(nameof(Index));
    }
}
