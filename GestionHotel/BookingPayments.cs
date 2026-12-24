using GestionHotel.Controllers;
using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stripe.Checkout;

namespace GestionHotel;

public class BookingPayments(
    HotelContext db,
    IConfiguration config,
    Stripe.IStripeClient? gateway = null,
    IWebHostEnvironment? environment = null
)
{
    public bool Simulate =>
        environment?.IsDevelopment() == true && config.GetValue<bool>("Payments:Simulate");
    public const string DemoMethod = "Carte simulée";
    public bool Ready =>
        config["Stripe:SecretKey"]?.StartsWith("sk_test_") == true
        && config["Stripe:WebhookSecret"]?.StartsWith("whsec_") == true;
    private Stripe.IStripeClient Client =>
        gateway
        ?? (
            Ready
                ? new Stripe.StripeClient(config["Stripe:SecretKey"])
                : throw new InvalidOperationException()
        );
    private IQueryable<Invoice> Bills =>
        db.Invoices.IgnoreQueryFilters().Include(i => i.Reservation).Include(i => i.Payments);
    public const string Pending = StayStatus.Pending;

    public async Task<string?> Start(int customer, int roomId, Search s, long cents)
    {
        var c = await db.Customers.SingleAsync(x => x.Id == customer);
        await using var tx = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable
        );

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT Id FROM Rooms WITH (UPDLOCK,HOLDLOCK) WHERE Id={roomId}"
        );
        var room = await s.Available(db).SingleOrDefaultAsync(r => r.Id == roomId);
        if (room == null)
            return null;
        var price = room.RoomType!.BasePrice;
        var total = price * s.Nights;
        if (total <= 0 || total * 100 != cents)
            return null;
        var hotel = room.TenantId;
        var guest = await db
            .Reservations.IgnoreQueryFilters()
            .Where(previous =>
                previous.CustomerId == customer
                && previous.TenantId == hotel
                && previous.Guest!.TenantId == hotel
            )
            .OrderByDescending(previous => previous.Id)
            .Select(previous => previous.Guest)
            .FirstOrDefaultAsync();
        var r = new Reservation
        {
            TenantId = hotel,
            CustomerId = customer,
            PartySize = s.Personnes,
            Guest = guest
                ?? new Guest
                {
                    TenantId = hotel,
                    FirstName = c.FirstName,
                    LastName = c.LastName,
                    Email = c.Email,
                    Phone = c.Phone,
                },
            CheckInDate = s.Arrivee.Date,
            CheckOutDate = s.Depart.Date,
            Status = Pending,
            TotalAmount = total,
            Deposit = Math.Round(total * .3m, 2, MidpointRounding.AwayFromZero),
            HoldUntil = DateTime.UtcNow.AddMinutes(35),
            Rooms =
            [
                new ReservationRoom
                {
                    TenantId = hotel,
                    RoomId = roomId,
                    PricePerNight = price,
                },
            ],
        };
        var bill = new Invoice
        {
            TenantId = hotel,
            Reservation = r,
            TotalAmount = total,
            Status = Pending,
        };
        if (Simulate)
        {
            r.HoldUntil = null;
            r.Status = StayStatus.Confirmed;
            bill.Status = "Partiellement payée";
            bill.Payments.Add(
                new Payment
                {
                    TenantId = hotel,
                    Amount = r.Deposit,
                    Method = DemoMethod,
                }
            );
        }
        db.Invoices.Add(bill);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        if (Simulate)
            return "/Voyage";
        var origin = config["Stripe:Origin"] ?? "https://localhost:7290";
        try
        {
            var session = await new SessionService(Client).CreateAsync(
                new SessionCreateOptions
                {
                    Mode = "payment",
                    PaymentMethodTypes = ["card"],
                    ExpiresAt = r.HoldUntil,
                    ClientReferenceId = r.Id.ToString(),
                    SuccessUrl = origin + "/Voyage",
                    CancelUrl = origin + "/Voyage",
                    LineItems =
                    [
                        new SessionLineItemOptions
                        {
                            Quantity = 1,
                            PriceData = new SessionLineItemPriceDataOptions
                            {
                                Currency = "mad",
                                UnitAmount = (long)(r.Deposit * 100),
                                ProductData = new SessionLineItemPriceDataProductDataOptions
                                {
                                    Name = "Acompte de 30 % · Séjour démo",
                                },
                            },
                        },
                    ],
                }
            );
            r.SessionId = session.Id;
            await db.SaveChangesAsync();
            return session.Url;
        }
        catch (Stripe.StripeException)
        {
            Release(bill);
            await db.SaveChangesAsync();
            return null;
        }
    }

    private static void Release(Invoice bill)
    {
        bill.Reservation!.Status = bill.Status = StayStatus.Cancelled;
        bill.TotalAmount = 0;
    }

    public async Task Sync(string sessionId)
    {
        var bill = await Bills.SingleOrDefaultAsync(i => i.Reservation!.SessionId == sessionId);
        if (bill?.Reservation is not { Status: Pending } r)
            return;
        var session = await new SessionService(Client).GetAsync(sessionId);
        if (session.Livemode || session.ClientReferenceId != r.Id.ToString())
            return;
        if (session.Status == "expired")
            Release(bill);
        else if (
            session.PaymentStatus == "paid"
            && session.AmountTotal == r.Deposit * 100
            && session.Currency == "mad"
            && session.PaymentIntentId != null
        )
        {
            r.IntentId = session.PaymentIntentId;
            r.Status = StayStatus.Confirmed;
            bill.Status = "Partiellement payée";
            bill.Payments.Add(
                new Payment
                {
                    TenantId = r.TenantId,
                    Amount = r.Deposit,
                    Method = "Carte Stripe (test)",
                }
            );
        }
        await db.SaveChangesAsync();
    }

    public async Task<bool> Cancel(int id, int? customer, int? hotel)
    {
        var bill = await Bills.SingleOrDefaultAsync(i =>
            i.ReservationId == id
            && i.Reservation!.CustomerId != null
            && (customer != null ? i.Reservation.CustomerId == customer : i.TenantId == hotel)
        );
        if (
            bill?.Reservation is not { Status: StayStatus.Confirmed } r
            || r.CheckInDate <= DateTime.Today
        )
            return false;
        var simulated = bill.Payments.SingleOrDefault(p =>
            p.Method == DemoMethod && p.Status == "Confirmé"
        );
        if (simulated == null && r.IntentId == null)
            return false;
        Release(bill);
        if (simulated != null)
        {
            simulated.Status = "Remboursé";
            r.RefundStatus = "Remboursé";
        }
        else
            r.RefundStatus = Pending;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task Reconcile()
    {
        var expired = await Bills
            .Where(i =>
                i.Reservation!.Status == Pending && i.Reservation.HoldUntil <= DateTime.UtcNow
            )
            .ToListAsync();
        foreach (var b in expired)
        {
            if (b.Reservation!.SessionId is string session)
                await Sync(session);
            else
            {
                Release(b);
                await db.SaveChangesAsync();
            }
        }
        foreach (
            var b in await Bills.Where(i => i.Reservation!.RefundStatus == Pending).ToListAsync()
        )
        {
            var r = b.Reservation!;
            var service = new Stripe.RefundService(Client);
            try
            {
                var refund =
                    r.RefundId == null
                        ? await service.CreateAsync(
                            new Stripe.RefundCreateOptions
                            {
                                PaymentIntent = r.IntentId,
                                Amount = (long)(r.Deposit * 100),
                            },
                            new Stripe.RequestOptions
                            {
                                IdempotencyKey = "hotel-refund-" + r.IntentId,
                            }
                        )
                        : await service.GetAsync(r.RefundId);
                r.RefundId = refund.Id;
                if (refund.Status == "succeeded")
                {
                    r.RefundStatus = "Remboursé";
                    b.Payments.Single(p => p.Method == "Carte Stripe (test)").Status = "Remboursé";
                }
                else if (refund.Status is "failed" or "canceled")
                    r.RefundStatus = "Échec";
                await db.SaveChangesAsync();
            }
            catch (Stripe.StripeException ex) when ((int)ex.HttpStatusCode is 400 or 404)
            {
                r.RefundStatus = "Échec";
                await db.SaveChangesAsync();
            }
        }
    }
}

public class BookingWorker(IServiceScopeFactory scopes, ILogger<BookingWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            using var scope = scopes.CreateScope();
            var payments = scope.ServiceProvider.GetRequiredService<BookingPayments>();
            try
            {
                var db = scope.ServiceProvider.GetRequiredService<HotelContext>();
                var today = DateTime.Today;
                await db
                    .Reservations.IgnoreQueryFilters()
                    .Where(r =>
                        r.Status == StayStatus.Confirmed
                        && r.ActualCheckIn == null
                        && r.CheckInDate < today
                    )
                    .ExecuteUpdateAsync(
                        update => update.SetProperty(r => r.Status, StayStatus.NoShow),
                        token
                    );
                if (payments.Ready)
                    await payments.Reconcile();
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Erreur de mise à jour des séjours");
            }
        } while (await timer.WaitForNextTickAsync(token));
    }
}

public class StripeController(BookingPayments payments, IConfiguration config) : Controller
{
    [HttpPost("/stripe/webhook"), IgnoreAntiforgeryToken]
    public async Task<IActionResult> Webhook()
    {
        if (!payments.Ready)
            return BadRequest();
        Stripe.Event evt;
        try
        {
            evt = Stripe.EventUtility.ConstructEvent(
                await new StreamReader(Request.Body).ReadToEndAsync(),
                Request.Headers["Stripe-Signature"],
                config["Stripe:WebhookSecret"],
                throwOnApiVersionMismatch: false
            );
        }
        catch (Stripe.StripeException)
        {
            return BadRequest();
        }
        if (!evt.Livemode && evt.Data.Object is Session session)
            await payments.Sync(session.Id);
        return Ok();
    }
}
