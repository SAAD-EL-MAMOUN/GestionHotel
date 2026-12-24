using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

public class Search
{
    public DateTime Arrivee { get; set; } = DateTime.Today;
    public DateTime Depart { get; set; } = DateTime.Today.AddDays(1);
    public int Personnes { get; set; } = 2;
    public int? Prix { get; set; }
    public string? Destination { get; set; }
    public string? Service { get; set; }
    public int Nights => (Depart.Date - Arrivee.Date).Days;
    public bool Valid =>
        Arrivee.Date >= DateTime.Today && Nights > 0 && Personnes > 0 && Prix is not < 0;

    public IQueryable<Room> Available(HotelContext db)
    {
        var start = Arrivee.Date;
        var end = Depart.Date;
        return db
            .Rooms.IgnoreQueryFilters()
            .Include(r => r.RoomType)
            .Where(r =>
                db.Tenants.Any(h => h.Id == r.TenantId && h.IsPublic)
                && r.Status == "Disponible"
                && r.RoomType!.TenantId == r.TenantId
                && r.RoomType.Capacity >= Personnes
                && (!Prix.HasValue || r.RoomType.BasePrice <= Prix)
                && !db.ReservationRooms.Any(rr =>
                    rr.RoomId == r.Id
                    && (
                        rr.Reservation!.Status == StayStatus.Pending
                        || rr.Reservation.Status == StayStatus.Active
                        || (
                            rr.Reservation.Status == StayStatus.Confirmed
                            && rr.Reservation.CheckInDate >= DateTime.Today
                        )
                    )
                    && rr.Reservation.CheckInDate < end
                    && rr.Reservation.CheckOutDate > start
                )
            )
            .OrderBy(r => r.RoomType!.BasePrice);
    }
}

[AllowAnonymous]
public sealed class HotelsController(HotelContext db) : Controller
{
    public Task<IActionResult> Index(Search search) => Catalogue(search, null);

    public Task<IActionResult> Details(int id, Search search) => Catalogue(search, id);

    private async Task<IActionResult> Catalogue(Search search, int? id)
    {
        var query = db.Tenants.Where(h => h.IsPublic);
        if (id.HasValue)
            query = query.Where(h => h.Id == id);
        else if (!string.IsNullOrWhiteSpace(search.Destination))
            query = query.Where(h =>
                h.Name.Contains(search.Destination) || h.Address!.Contains(search.Destination)
            );
        var hotels = await query.OrderBy(h => h.Name).ToListAsync();
        if (id.HasValue && hotels.Count == 0)
            return NotFound();
        var ids = hotels.Select(h => h.Id).ToArray();
        ViewBag.Services = await db
            .Services.IgnoreQueryFilters()
            .Where(s => ids.Contains(s.TenantId) && s.IsAvailable)
            .ToListAsync();
        if (!search.Valid || !ModelState.IsValid)
            ModelState.AddModelError(
                "",
                "Vérifiez les dates, le nombre de voyageurs et le budget."
            );
        ViewBag.Rooms = ModelState.IsValid
            ? await search.Available(db).Where(r => ids.Contains(r.TenantId)).ToListAsync()
            : new List<Room>();
        ViewBag.Hotels = hotels;
        ViewBag.Detail = id.HasValue;
        return View("Index", search);
    }
}
