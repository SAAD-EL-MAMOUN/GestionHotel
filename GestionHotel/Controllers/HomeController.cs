using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin,Personnel")]
public sealed class HomeController(HotelContext db, ITenantContext tenant) : Controller
{
    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var firstDay = today.AddDays(-29);
        var start = firstDay.ToUniversalTime();
        var rooms = await db.Rooms.CountAsync();
        var visits = await db
            .ReservationRooms.Where(rr =>
                rr.Reservation!.ActualCheckIn != null
                && (rr.Reservation.ActualCheckOut == null || rr.Reservation.ActualCheckOut >= start)
            )
            .Select(rr => new
            {
                rr.RoomId,
                Arrival = rr.Reservation!.ActualCheckIn!.Value,
                Departure = rr.Reservation.ActualCheckOut,
            })
            .ToListAsync();
        var occupancy = new List<ChartPoint>();
        for (var day = firstDay; day <= today; day = day.AddDays(1))
        {
            var next = day.AddDays(1).ToUniversalTime();
            var occupied = visits
                .Where(v => v.Arrival < next && (v.Departure == null || v.Departure >= next))
                .Select(v => v.RoomId)
                .Distinct()
                .Count();
            occupancy.Add(
                new(day.ToString("dd/MM"), rooms == 0 ? 0 : Math.Round(100m * occupied / rooms, 1))
            );
        }
        var dashboard = new Dashboard
        {
            HotelName = await db.Tenants.Where(h => h.Id == tenant.TenantId)
                .Select(h => h.Name).SingleAsync(),
            Rooms = rooms,
            Occupancy = occupancy,
            Occupied = visits
                .Where(v => v.Departure == null)
                .Select(v => v.RoomId)
                .Distinct()
                .Count(),
            Available = await db.Rooms.CountAsync(room =>
                room.Status == "Disponible"
                && !db.ReservationRooms.Any(rr =>
                    rr.RoomId == room.Id
                    && (
                        rr.Reservation!.Status == StayStatus.Pending
                        || rr.Reservation.Status == StayStatus.Active
                        || (
                            rr.Reservation.Status == StayStatus.Confirmed
                            && rr.Reservation.CheckInDate >= DateTime.Today
                        )
                    )
                    && rr.Reservation.CheckInDate <= today
                    && rr.Reservation.CheckOutDate > today
                )
            ),
            Arrivals = await db.Reservations.CountAsync(r =>
                r.CheckInDate == today && r.Status == StayStatus.Confirmed
            ),
            Departures = await db.Reservations.CountAsync(r =>
                r.CheckOutDate == today && r.Status == StayStatus.Active
            ),
            Active = await db.Reservations.CountAsync(r =>
                (r.Status == StayStatus.Confirmed && r.CheckInDate >= today)
                || r.Status == StayStatus.Active
            ),
            Upcoming = await db
                .Reservations.Include(r => r.Guest)
                .Include(r => r.Rooms)
                    .ThenInclude(rr => rr.Room)
                .Where(r => r.Status == StayStatus.Confirmed && r.CheckInDate >= today)
                .OrderBy(r => r.CheckInDate)
                .Take(8)
                .ToListAsync(),
        };
        if (User.IsInRole("Admin"))
            await LoadFinance(dashboard, today);
        return View(dashboard);
    }

    private async Task LoadFinance(Dashboard dashboard, DateTime today)
    {
        var first = today.AddDays(1 - today.Day).AddMonths(-11);
        var start = first.ToUniversalTime();
        var payments = await db
            .Payments.Where(p => p.Status == "Confirmé" && p.PaymentDate >= start)
            .Select(p => new { p.PaymentDate, p.Amount })
            .ToListAsync();
        for (int i = 0; i < 12; i++)
        {
            var month = first.AddMonths(i);
            var amount = payments
                .Where(p =>
                    p.PaymentDate >= month.ToUniversalTime()
                    && p.PaymentDate < month.AddMonths(1).ToUniversalTime()
                )
                .Sum(p => p.Amount);
            dashboard.Revenue.Add(new(month.ToString("MM/yy"), amount));
        }
        var balances = await db
            .Invoices.Where(i => i.Status != StayStatus.Cancelled && i.Status != StayStatus.Pending)
            .Select(i =>
                i.TotalAmount - i.Payments.Where(p => p.Status == "Confirmé").Sum(p => p.Amount)
            )
            .ToListAsync();
        dashboard.Outstanding = balances.Sum(x => Math.Max(0, x));
    }
}
