using System.Security.Claims;
using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin,Personnel")]
public sealed class ReservationsController(HotelContext db) : Controller
{
    public async Task<IActionResult> Index(StayFilter filter)
    {
        var query = db.Reservations.AsQueryable();
        if (filter.Arrivee > filter.Depart)
            ModelState.AddModelError("", "Vérifiez la période.");
        if (filter.Statut != null)
            query = filter.Statut switch
            {
                StayStatus.Arrival => query.Where(r =>
                    r.Status == StayStatus.Confirmed && r.CheckInDate == DateTime.Today
                ),
                StayStatus.Departure => query.Where(r =>
                    r.Status == StayStatus.Active && r.CheckOutDate == DateTime.Today
                ),
                StayStatus.Confirmed => query.Where(r =>
                    r.Status == StayStatus.Confirmed && r.CheckInDate > DateTime.Today
                ),
                StayStatus.Active => query.Where(r =>
                    r.Status == StayStatus.Active && r.CheckOutDate != DateTime.Today
                ),
                StayStatus.NoShow => query.Where(r =>
                    r.Status == StayStatus.NoShow
                    || (r.Status == StayStatus.Confirmed && r.CheckInDate < DateTime.Today)
                ),
                _ => query.Where(r => r.Status == filter.Statut),
            };
        if (filter.Arrivee.HasValue)
            query = query.Where(r => r.CheckInDate >= filter.Arrivee.Value.Date);
        if (filter.Depart.HasValue)
            query = query.Where(r => r.CheckOutDate <= filter.Depart.Value.Date);
        if (ModelState.IsValid)
            filter.Results = await query
                .Include(r => r.Guest)
                .Include(r => r.Rooms)
                    .ThenInclude(rr => rr.Room)
                .OrderByDescending(r => r.ReservationDate)
                .ToListAsync();
        return View(filter);
    }

    public async Task<IActionResult> Disponibilites(DateTime? arrivee, DateTime? depart)
    {
        var start = (arrivee ?? DateTime.Today).Date;
        var end = (depart ?? DateTime.Today.AddDays(1)).Date;
        ViewBag.Arrivee = start;
        ViewBag.Depart = end;
        var reserved = db
            .ReservationRooms.Where(rr =>
                (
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
            .Select(rr => rr.RoomId);
        return View(
            await db
                .Rooms.Include(r => r.RoomType)
                .Where(r => r.Status == "Disponible" && !reserved.Contains(r.Id))
                .OrderBy(r => r.RoomNumber)
                .ToListAsync()
        );
    }

    public async Task<IActionResult> Create(DateTime? arrivee, DateTime? depart)
    {
        await LoadCreateOptions(arrivee, depart);
        return View(
            new ReservationInput
            {
                CheckInDate = (arrivee ?? DateTime.Today).Date,
                CheckOutDate = (depart ?? DateTime.Today.AddDays(1)).Date,
            }
        );
    }

    [HttpPost]
    public async Task<IActionResult> Create(ReservationInput input)
    {
        if (
            input.CheckInDate.Date < DateTime.Today
            || input.CheckOutDate.Date <= input.CheckInDate.Date
        )
            ModelState.AddModelError("", "Les dates du séjour sont invalides.");
        if (input.RoomIds.Count == 0)
            ModelState.AddModelError(nameof(input.RoomIds), "Choisissez au moins une chambre.");
        if (!ModelState.IsValid)
        {
            await LoadCreateOptions(input.CheckInDate, input.CheckOutDate);
            return View(input);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable
        );
        var roomIds = input.RoomIds.Distinct().ToList();
        var rooms = await db
            .Rooms.Include(r => r.RoomType)
            .Where(r => roomIds.Contains(r.Id) && r.Status == "Disponible")
            .ToListAsync();
        var conflict = await db.ReservationRooms.AnyAsync(rr =>
            roomIds.Contains(rr.RoomId)
            && (
                rr.Reservation!.Status == StayStatus.Pending
                || rr.Reservation.Status == StayStatus.Active
                || (
                    rr.Reservation.Status == StayStatus.Confirmed
                    && rr.Reservation.CheckInDate >= DateTime.Today
                )
            )
            && rr.Reservation.CheckInDate < input.CheckOutDate.Date
            && rr.Reservation.CheckOutDate > input.CheckInDate.Date
        );
        var guestExists = await db.Guests.AnyAsync(g => g.Id == input.GuestId);
        if (rooms.Count != roomIds.Count || conflict || !guestExists)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(
                "",
                "Une chambre n’est plus disponible ou les informations du client sont invalides."
            );
            await LoadCreateOptions(input.CheckInDate, input.CheckOutDate);
            return View(input);
        }
        var r = new Reservation
        {
            GuestId = input.GuestId,
            UserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
            CheckInDate = input.CheckInDate.Date,
            CheckOutDate = input.CheckOutDate.Date,
            Status = StayStatus.Confirmed,
        };
        foreach (var room in rooms)
            r.Rooms.Add(
                new ReservationRoom { RoomId = room.Id, PricePerNight = room.RoomType!.BasePrice }
            );
        r.TotalAmount = r.Rooms.Sum(x => x.PricePerNight) * (r.CheckOutDate - r.CheckInDate).Days;
        db.Reservations.Add(r);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Success"] = "Réservation créée.";
        return RedirectToAction(nameof(Details), new { id = r.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await db
            .Reservations.Include(x => x.Guest)
            .Include(x => x.User)
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x!.RoomType)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        ViewBag.Services = await db
            .ServiceOrders.Include(x => x.Service)
            .Where(x => x.ReservationId == id)
            .OrderByDescending(x => x.OrderDate)
            .ToListAsync();
        ViewBag.AvailableServices = await db
            .Services.Where(x => x.IsAvailable)
            .OrderBy(x => x.Name)
            .ToListAsync();
        ViewBag.Invoice = await db
            .Invoices.Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.ReservationId == id);
        return View(r);
    }

    [HttpPost]
    public async Task<IActionResult> CheckIn(int id)
    {
        var r = await db
            .Reservations.Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        if (
            r.Status != StayStatus.Confirmed
            || r.CheckInDate != DateTime.Today
            || r.Rooms.Any(rr => rr.Room!.Status != "Disponible")
        )
            return BadRequest();
        r.Status = StayStatus.Active;
        r.ActualCheckIn = DateTime.UtcNow;
        foreach (var rr in r.Rooms)
            rr.Room!.Status = "Occupée";
        await db.SaveChangesAsync();
        TempData["Success"] = "Arrivée enregistrée.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> CheckOut(int id)
    {
        var r = await db
            .Reservations.Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        if (r.Status != StayStatus.Active)
            return BadRequest();
        var lodging = r.Rooms.Sum(x => x.PricePerNight) * (r.CheckOutDate - r.CheckInDate).Days;
        var serviceTotal = await db
            .ServiceOrders.Where(x => x.ReservationId == id && x.Status == "Ajouté")
            .SumAsync(x => (decimal?)x.TotalPrice)
            ?? 0;
        var invoice = await db
            .Invoices.Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.ReservationId == id);
        if (invoice is null)
        {
            invoice = new Invoice
            {
                ReservationId = id,
                TotalAmount = lodging + serviceTotal,
                Status = "À payer",
            };
            db.Invoices.Add(invoice);
        }
        else
        {
            invoice.TotalAmount = lodging + serviceTotal;
            var paid = invoice.Payments.Where(p => p.Status == "Confirmé").Sum(p => p.Amount);
            invoice.Status =
                paid >= invoice.TotalAmount ? "Payée"
                : paid > 0 ? "Partiellement payée"
                : "À payer";
        }
        r.TotalAmount = invoice.TotalAmount;
        r.Status = StayStatus.Finished;
        r.ActualCheckOut = DateTime.UtcNow;
        foreach (var rr in r.Rooms)
            if (rr.Room!.Status == "Occupée")
                rr.Room.Status = "Disponible";
        await db.SaveChangesAsync();
        TempData["Success"] = "Départ enregistré et facture générée.";
        return RedirectToAction("Details", "Factures", new { id = invoice.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Annuler(int id)
    {
        var r = await db.Reservations.SingleOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        if (r.Status != StayStatus.Confirmed || r.CheckInDate < DateTime.Today)
            return BadRequest();
        if (r.CustomerId != null)
        {
            var payments = HttpContext.RequestServices.GetRequiredService<BookingPayments>();
            if (!await payments.Cancel(id, null, r.TenantId))
                return BadRequest();
            return RedirectToAction(nameof(Details), new { id });
        }
        r.Status = StayStatus.Cancelled;
        await db.SaveChangesAsync();
        TempData["Success"] = "Réservation annulée; les chambres sont de nouveau disponibles.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task LoadCreateOptions(DateTime? start, DateTime? end)
    {
        ViewBag.Guests = await db
            .Guests.OrderBy(x => x.LastName)
            .ThenBy(x => x.FirstName)
            .ToListAsync();
        var a = (start ?? DateTime.Today).Date;
        var d = (end ?? DateTime.Today.AddDays(1)).Date;
        var reserved = db
            .ReservationRooms.Where(rr =>
                (
                    rr.Reservation!.Status == StayStatus.Pending
                    || rr.Reservation.Status == StayStatus.Active
                    || (
                        rr.Reservation.Status == StayStatus.Confirmed
                        && rr.Reservation.CheckInDate >= DateTime.Today
                    )
                )
                && rr.Reservation.CheckInDate < d
                && rr.Reservation.CheckOutDate > a
            )
            .Select(rr => rr.RoomId);
        ViewBag.Rooms = await db
            .Rooms.Include(x => x.RoomType)
            .Where(x => x.Status == "Disponible" && !reserved.Contains(x.Id))
            .OrderBy(x => x.RoomNumber)
            .ToListAsync();
    }
}
