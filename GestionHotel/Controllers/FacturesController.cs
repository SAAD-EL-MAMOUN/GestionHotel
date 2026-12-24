using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin,Personnel")]
public sealed class FacturesController(HotelContext db) : Controller
{
    public async Task<IActionResult> Index() =>
        View(
            await db
                .Invoices.Include(x => x.Reservation)
                    .ThenInclude(x => x!.Guest)
                .Include(x => x.Payments)
                .OrderByDescending(x => x.InvoiceDate)
                .ToListAsync()
        );

    public async Task<IActionResult> Details(int id)
    {
        var x = await db
            .Invoices.Include(x => x.Reservation)
                .ThenInclude(x => x!.Guest)
            .Include(x => x.Reservation)
                .ThenInclude(x => x!.Rooms)
                    .ThenInclude(x => x.Room)
                            .ThenInclude(x => x!.RoomType)
            .Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (x is null)
            return NotFound();
        ViewBag.Services = await db
            .ServiceOrders.Include(s => s.Service)
            .Where(s => s.ReservationId == x.ReservationId && s.Status == "Ajouté")
            .ToListAsync();
        return View(x);
    }

    [HttpPost]
    public async Task<IActionResult> Paiement(int id, decimal amount, string method)
    {
        var invoice = await db
            .Invoices.Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (invoice is null)
            return NotFound();
        if (
            invoice.Status is StayStatus.Pending or StayStatus.Cancelled
            || await db.Reservations.AnyAsync(r =>
                r.Id == invoice.ReservationId
                && r.CustomerId != null
                && r.Status != StayStatus.Finished
            )
        )
            return BadRequest();
        var paid = invoice.Payments.Where(x => x.Status == "Confirmé").Sum(x => x.Amount);
        var balance = invoice.TotalAmount - paid;
        var methods = new[] { "Espèces", "Carte", "Virement", "Chèque" };
        if (amount <= 0 || amount > balance || !methods.Contains(method))
        {
            TempData["Error"] = "Montant ou moyen de paiement invalide.";
            return RedirectToAction(nameof(Details), new { id });
        }
        db.Payments.Add(
            new Payment
            {
                InvoiceId = id,
                Amount = amount,
                Method = method,
                Status = "Confirmé",
            }
        );
        invoice.Status = amount == balance ? "Payée" : "Partiellement payée";
        await db.SaveChangesAsync();
        TempData["Success"] = "Paiement enregistré.";
        return RedirectToAction(nameof(Details), new { id });
    }
}

[Authorize(Roles = "Admin,Personnel")]
public sealed class ServicesSejourController(HotelContext db) : Controller
{
    [HttpPost]
    public async Task<IActionResult> Ajouter(int reservationId, int serviceId, int quantity)
    {
        var r = await db.Reservations.SingleOrDefaultAsync(x => x.Id == reservationId);
        var s = await db.Services.SingleOrDefaultAsync(x => x.Id == serviceId && x.IsAvailable);
        if (
            r is null
            || s is null
            || r.Status != StayStatus.Active
            || quantity < 1
            || quantity > 99
        )
        {
            TempData["Error"] = "Impossible d’ajouter ce service au séjour.";
            return RedirectToAction("Details", "Reservations", new { id = reservationId });
        }
        db.ServiceOrders.Add(
            new ServiceOrder
            {
                ReservationId = r.Id,
                ServiceId = s.Id,
                Quantity = quantity,
                TotalPrice = s.Price * quantity,
                Status = "Ajouté",
            }
        );
        await db.SaveChangesAsync();
        TempData["Success"] = "Service ajouté à la facture de séjour.";
        return RedirectToAction("Details", "Reservations", new { id = reservationId });
    }
}
