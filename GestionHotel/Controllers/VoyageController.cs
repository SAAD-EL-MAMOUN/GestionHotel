using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

public class ProfileInput
{
    [Required, StringLength(80)]
    public string FirstName { get; set; } = "";

    [Required, StringLength(80)]
    public string LastName { get; set; } = "";

    [StringLength(40)]
    public string? Phone { get; set; }
}

public class Signup : ProfileInput
{
    [Required, EmailAddress, StringLength(180)]
    public string Email { get; set; } = "";

    [Required, MinLength(10)]
    public string Password { get; set; } = "";

    [Required, Compare(nameof(Password), ErrorMessage = "Les mots de passe ne correspondent pas.")]
    public string ConfirmPassword { get; set; } = "";
}

[Authorize(Roles = "Client")]
public class VoyageController(
    HotelContext db,
    IPasswordHasher<Customer> hasher,
    JwtService jwt,
    BookingPayments payments
) : Controller
{
    private int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private IActionResult Login(Customer c, string? returnUrl)
    {
        jwt.Write(Response, c.Id, c.Email, "Client", 0);
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl!)
            : RedirectToAction(nameof(Index));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Connexion(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Connexion(LoginInput input, string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (ModelState.IsValid)
        {
            var c = await db.Customers.SingleOrDefaultAsync(x =>
                x.Email == input.Username.Trim().ToLower()
            );
            if (
                c != null
                && hasher.VerifyHashedPassword(c, c.PasswordHash, input.Password)
                    != PasswordVerificationResult.Failed
            )
                return Login(c, returnUrl);
        }
        ModelState.AddModelError("", "Identifiants incorrects.");
        return View(input);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Inscription(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Inscription(Signup input, string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid)
            return View(input);
        var email = input.Email.Trim().ToLowerInvariant();
        if (await db.Customers.AnyAsync(c => c.Email == email))
        {
            ModelState.AddModelError("", "Ce compte existe déjà.");
            return View(input);
        }
        var c = new Customer
        {
            Email = email,
            FirstName = input.FirstName,
            LastName = input.LastName,
            Phone = input.Phone,
        };
        c.PasswordHash = hasher.HashPassword(c, input.Password);
        db.Customers.Add(c);
        await db.SaveChangesAsync();
        return Login(c, returnUrl);
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Customer = await db.Customers.FindAsync(CustomerId);
        ViewBag.Hotels = await db
            .Tenants.Where(h =>
                db.Reservations.IgnoreQueryFilters()
                    .Any(r => r.CustomerId == CustomerId && r.TenantId == h.Id)
            )
            .ToDictionaryAsync(h => h.Id, h => h.Name);
        return View(
            await db
                .Invoices.IgnoreQueryFilters()
                .Include(i => i.Payments)
                .Include(i => i.Reservation)
                .Where(i => i.Reservation!.CustomerId == CustomerId)
                .OrderByDescending(i => i.Id)
                .ToListAsync()
        );
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var invoice = await db
            .Invoices.IgnoreQueryFilters()
            .Include(i => i.Payments)
            .Include(i => i.Reservation)
                .ThenInclude(r => r!.Rooms)
                    .ThenInclude(rr => rr.Room)
                        .ThenInclude(room => room!.RoomType)
            .SingleOrDefaultAsync(i =>
                i.ReservationId == id
                && i.Reservation!.CustomerId == CustomerId
                && i.TenantId == i.Reservation.TenantId
            );
        if (invoice == null)
            return NotFound();
        ViewBag.Hotel = await db.Tenants.SingleAsync(h => h.Id == invoice.TenantId);
        return View(invoice);
    }

    [HttpPost]
    public async Task<IActionResult> Profil(ProfileInput input)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vérifiez les champs du profil.";
            return RedirectToAction(nameof(Index));
        }
        var c = await db.Customers.SingleAsync(x => x.Id == CustomerId);
        c.FirstName = input.FirstName;
        c.LastName = input.LastName;
        c.Phone = input.Phone;
        TempData["Success"] = "Profil enregistré.";
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Reserver(int id, Search search)
    {
        if (!ModelState.IsValid || !search.Valid)
            return BadRequest();
        var room = await search.Available(db).SingleOrDefaultAsync(r => r.Id == id);
        if (room == null)
            return Conflict("Chambre indisponible.");
        ViewBag.Search = search;
        ViewBag.Hotel = await db.Tenants.SingleAsync(h => h.Id == room.TenantId);
        ViewBag.Ready = payments.Ready || payments.Simulate;
        ViewBag.Simulate = payments.Simulate;
        return View(room);
    }

    [HttpPost]
    public async Task<IActionResult> Payer(
        int id,
        Search search,
        long cents,
        string? card,
        string? holder,
        string? expiry,
        string? code
    )
    {
        if (!ModelState.IsValid || !search.Valid || !(payments.Simulate || payments.Ready))
            return BadRequest();
        if (payments.Simulate)
        {
            if (
                card != "4242424242424242"
                || string.IsNullOrWhiteSpace(holder)
                || expiry != "12/35"
                || code != "123"
            )
            {
                TempData["Error"] =
                    card == "4000000000000002"
                        ? "Carte refusée. Aucun débit."
                        : "Utilisez les données de démonstration indiquées.";
                return RedirectToAction(
                    nameof(Reserver),
                    new
                    {
                        id,
                        arrivee = search.Arrivee.ToString("yyyy-MM-dd"),
                        depart = search.Depart.ToString("yyyy-MM-dd"),
                        personnes = search.Personnes,
                    }
                );
            }
        }
        var url = await payments.Start(CustomerId, id, search, cents);
        if (url != null)
        {
            if (payments.Simulate)
                TempData["Success"] = "Réservation confirmée. Acompte simulé enregistré.";
            return Redirect(url);
        }
        TempData["Error"] =
            "Tarif ou disponibilité modifié, ou paiement indisponible. Recommencez la recherche.";
        return RedirectToAction("Index", "Hotels");
    }

    [HttpPost]
    public async Task<IActionResult> Annuler(int id)
    {
        if (!await payments.Cancel(id, CustomerId, null))
            return BadRequest();
        TempData["Success"] = "Réservation annulée. Consultez le suivi du remboursement.";
        return RedirectToAction(nameof(Index));
    }
}
