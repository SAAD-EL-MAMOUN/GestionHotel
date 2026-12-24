using System.Security.Claims;
using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin")]
public sealed class ComptesController(
    HotelContext db,
    Microsoft.AspNetCore.Identity.IPasswordHasher<User> hasher
) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Users.Include(x => x.Role).OrderBy(x => x.Username).ToListAsync());

    public IActionResult Create() => View(new User());

    [HttpPost]
    public async Task<IActionResult> Create(
        string username,
        string email,
        string password,
        string confirmPassword,
        string role
    )
    {
        username = (username ?? "").Trim().ToLowerInvariant();
        email = (email ?? "").Trim().ToLowerInvariant();
        password ??= "";
        if (string.IsNullOrEmpty(confirmPassword) || password != confirmPassword)
        {
            ModelState.AddModelError("", "Les mots de passe ne correspondent pas.");
            return View(new User { Username = username, Email = email });
        }
        if (
            string.IsNullOrWhiteSpace(username)
            || string.IsNullOrWhiteSpace(email)
            || password.Length < 10
            || !(role == "Admin" || role == "Personnel")
        )
        {
            ModelState.AddModelError(
                "",
                "Saisissez un identifiant, un e-mail, un mot de passe d’au moins 10 caractères et un rôle valide."
            );
            return View(new User { Username = username, Email = email });
        }
        if (
            await db
                .Users.IgnoreQueryFilters()
                .AnyAsync(x => x.Username == username || x.Email == email)
        )
        {
            ModelState.AddModelError("", "Cet identifiant ou cet e-mail est déjà utilisé.");
            return View(new User { Username = username, Email = email });
        }
        var r = await db.Roles.SingleAsync(x => x.Name == role);
        var u = new User
        {
            Username = username.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            RoleId = r.Id,
        };
        u.PasswordHash = hasher.HashPassword(u, password);
        db.Users.Add(u);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Toggle(int id)
    {
        var u = await db.Users.FindAsync(id);
        if (u is null)
            return NotFound();
        if (
            u.Id
            == int.Parse(User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier)!)
        )
        {
            TempData["Error"] = "Vous ne pouvez pas désactiver votre propre compte.";
            return RedirectToAction(nameof(Index));
        }
        u.IsActive = !u.IsActive;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
