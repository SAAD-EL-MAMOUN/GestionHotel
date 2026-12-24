using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel;

internal static class Demo
{
    private const string DatabaseName = "GestionHotelSoutenance";
    private const string TravelerEmail = "salma.voyage@example.com";
    private static readonly (string First, string Last)[] Guests =
    [
        ("Leïla", "Amani"), ("Adam", "Bennani"), ("Nora", "El Idrissi"), ("Yanis", "Kettani"),
        ("Camille", "Morel"), ("Rayan", "Tazi"), ("Maya", "Belkacem"), ("Nadia", "Slaoui"),
        ("Inès", "Mernissi"), ("Sami", "Amrani"), ("Aya", "Fassi"), ("Karim", "Tahiri"),
        ("Lina", "Saïdi"), ("Mehdi", "Rami"), ("Sofia", "Zahraoui"), ("Salma", "Naciri"),
    ];

    public static async Task Seed(IServiceProvider services)
    {
        var db = services.GetRequiredService<HotelContext>();
        if (!string.Equals(db.Database.GetDbConnection().Database, DatabaseName, StringComparison.Ordinal))
            throw new InvalidOperationException($"Le chargement de soutenance cible uniquement {DatabaseName}.");

        var password = services.GetRequiredService<IConfiguration>()["Soutenance:Password"];
        if (password?.Length is null or < 10)
            throw new InvalidOperationException("Définir Soutenance:Password dans les secrets utilisateur.");

        var staffHasher = services.GetRequiredService<IPasswordHasher<User>>();
        var travelerHasher = services.GetRequiredService<IPasswordHasher<Customer>>();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (await db.Customers.AnyAsync(x => x.Email == TravelerEmail))
        {
            Console.WriteLine("La base de soutenance est déjà initialisée.");
            return;
        }

        if (await db.Tenants.AnyAsync())
            throw new InvalidOperationException("La base de soutenance contient déjà des hôtels.");

        var catalog = Path.Combine(AppContext.BaseDirectory, "public-demo-hotels.sql");
        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(catalog));

        var traveler = new Customer { Email = TravelerEmail, FirstName = "Salma", LastName = "Naciri" };
        traveler.PasswordHash = travelerHasher.HashPassword(traveler, password);
        db.Customers.Add(traveler);

        var roles = await db.Roles.ToDictionaryAsync(x => x.Name, x => x.Id);
        var hotels = await db.Tenants.OrderBy(x => x.Name).ToListAsync();
        var today = DateTime.Today;
        for (var i = 0; i < hotels.Count; i++)
        {
            var hotel = hotels[i];
            var loginPrefix = $"demo{i + 1}";
            var admin = Staff(hotel.Id, roles["Admin"], $"{loginPrefix}.admin", password, staffHasher);
            var reception = Staff(hotel.Id, roles["Personnel"], $"{loginPrefix}.reception", password, staffHasher);
            db.Users.AddRange(admin, reception);
            var rooms = await db.Rooms.IgnoreQueryFilters().Where(x => x.TenantId == hotel.Id)
                .Include(x => x.RoomType).OrderBy(x => x.RoomNumber).ToListAsync();
            var breakfast = await db.Services.IgnoreQueryFilters()
                .SingleAsync(x => x.TenantId == hotel.Id && x.Name == "Petit déjeuner");

            for (var j = 0; j < 12; j++)
            {
                // Les quatre derniers séjours alimentent aussi la courbe des 30 derniers jours.
                var daysAgo = j < 8 ? (8 - j) * 28 + 21 : (12 - j) * 6;
                var start = today.AddDays(-daysAgo);
                var room = rooms[(j + i) % rooms.Count];
                var paidShare = (j % 6) switch { 0 => 0m, 1 => 0.5m, _ => 1m };
                AddStay(db, room, Guests[(j + i) % 12], start, start.AddDays(2 + j % 3),
                    StayStatus.Finished, paidShare, reception, breakfast: j % 2 == 0 ? breakfast : null);
            }

            AddStay(db, rooms[0], Guests[12], today, today.AddDays(2),
                StayStatus.Confirmed, 0m, reception);
            AddStay(db, rooms[1], Guests[13], today.AddDays(1), today.AddDays(3),
                StayStatus.Confirmed, 0.3m, reception);
            rooms[2].Status = "Occupée";
            AddStay(db, rooms[2], Guests[14], today.AddDays(-2), today.AddDays(i == 0 ? 1 : 0),
                StayStatus.Active, 0.3m, reception, breakfast: breakfast);
            AddStay(db, rooms[4], Guests[15], today.AddDays(4), today.AddDays(6),
                StayStatus.Confirmed, 0.3m, null, traveler);

            db.Employees.AddRange(
                new Employee { TenantId = hotel.Id, FirstName = "Rim", LastName = "Berrada",
                    EmployeeRoleId = 1, Salary = 5800, HireDate = today.AddYears(-2) },
                new Employee { TenantId = hotel.Id, FirstName = "Amine", LastName = "Laraki",
                    EmployeeRoleId = 2, Salary = 7400, HireDate = today.AddYears(-1) });
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine("Soutenance initialisée : 3 hôtels, 30 chambres, 48 séjours.");
    }

    private static User Staff(int hotelId, int roleId, string username, string password, IPasswordHasher<User> hasher)
    {
        var user = new User
        {
            TenantId = hotelId, RoleId = roleId, Username = username, Email = username + "@example.com",
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        return user;
    }

    private static void AddStay(
        HotelContext db, Room room, (string First, string Last) name, DateTime start, DateTime end,
        string status, decimal paidShare, User? staff, Customer? traveler = null, HotelService? breakfast = null)
    {
        var hotelId = room.TenantId;
        var price = room.RoomType!.BasePrice;
        var finished = status == StayStatus.Finished;
        var bookedAt = (start < DateTime.Today ? start.AddDays(-4) : DateTime.Today.AddDays(-1)).AddHours(10).ToUniversalTime();
        var lodging = price * (end - start).Days;
        var total = lodging + (finished ? breakfast?.Price ?? 0m : 0m);
        var paid = Math.Round(total * paidShare, 2, MidpointRounding.AwayFromZero);
        var stay = new Reservation
        {
            TenantId = hotelId,
            Guest = new Guest
            {
                TenantId = hotelId, FirstName = name.First, LastName = name.Last,
                Email = traveler?.Email ?? $"client.{room.RoomNumber}.{start:yyyyMMdd}.{hotelId}@example.com",
            },
            User = staff,
            Customer = traveler,
            PartySize = 2,
            CheckInDate = start,
            CheckOutDate = end,
            ReservationDate = bookedAt,
            ActualCheckIn = status == StayStatus.Confirmed ? null : start.AddHours(15).ToUniversalTime(),
            ActualCheckOut = finished ? end.AddHours(11).ToUniversalTime() : null,
            Status = status,
            TotalAmount = total,
            Deposit = finished ? 0m : paid,
            Rooms = [new ReservationRoom { TenantId = hotelId, Room = room, PricePerNight = price }],
        };
        var invoice = new Invoice
        {
            TenantId = hotelId,
            Reservation = stay,
            InvoiceDate = stay.ActualCheckOut ?? bookedAt,
            TotalAmount = total,
            Status = paid == 0m ? "À payer" : paid == total ? "Payée" : "Partiellement payée",
        };
        if (paid > 0m)
            invoice.Payments.Add(new Payment
            {
                TenantId = hotelId,
                Amount = paid,
                Method = traveler is null ? "Carte" : BookingPayments.DemoMethod,
                PaymentDate = invoice.InvoiceDate,
                Status = "Confirmé",
            });
        db.Invoices.Add(invoice);

        if (breakfast is not null)
            db.ServiceOrders.Add(new ServiceOrder
            {
                TenantId = hotelId, Reservation = stay, Service = breakfast, Quantity = 1,
                TotalPrice = breakfast.Price, OrderDate = start.AddDays(1).AddHours(8).ToUniversalTime(),
            });
    }
}
