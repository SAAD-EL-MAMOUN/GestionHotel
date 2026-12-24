using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

public sealed class CompteController(HotelContext db, IPasswordHasher<User> hasher, JwtService jwt)
    : Controller
{
    [AllowAnonymous]
    public IActionResult Inscription() =>
        User.Identity?.IsAuthenticated == true ? Forbid() : View(new RegisterInput());

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Inscription(RegisterInput input)
    {
        if (!ModelState.IsValid)
            return View(input);
        if (User.Identity?.IsAuthenticated == true)
            return Forbid();
        var username = input.Username.Trim().ToLowerInvariant();
        var email = input.Email.Trim().ToLowerInvariant();
        if (
            await db
                .Users.IgnoreQueryFilters()
                .AnyAsync(x => x.Username == username || x.Email == email)
        )
        {
            ModelState.AddModelError(
                nameof(input.Username),
                "Ce nom d’utilisateur ou cet e-mail est déjà utilisé."
            );
            return View(input);
        }
        var role = await db.Roles.SingleAsync(x => x.Name == "Admin");
        var tenant = new Tenant
        {
            Name = input.HotelName.Trim(),
            Address = input.Address?.Trim(),
            Phone = input.Phone?.Trim(),
            Email = email,
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        var user = new User
        {
            TenantId = tenant.Id,
            RoleId = role.Id,
            Username = username,
            Email = email,
        };
        user.PasswordHash = hasher.HashPassword(user, input.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        jwt.Write(Response, user.Id, user.Username, role.Name, user.TenantId);
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult Connexion(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View(new LoginInput());
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Connexion(LoginInput input, string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid)
            return View(input);
        var user = await db
            .Users.IgnoreQueryFilters()
            .Include(x => x.Role)
            .SingleOrDefaultAsync(x => x.Username == input.Username.Trim().ToLowerInvariant());
        if (
            user is null
            || !user.IsActive
            || hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password)
                == PasswordVerificationResult.Failed
        )
        {
            ModelState.AddModelError("", "Identifiants incorrects ou compte désactivé.");
            return View(input);
        }
        jwt.Write(Response, user.Id, user.Username, user.Role!.Name, user.TenantId);
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Deconnexion()
    {
        Response.Cookies.Delete(jwt.CookieName);
        await Task.CompletedTask;
        return User.IsInRole("Client") ? Redirect("/") : RedirectToAction(nameof(Connexion));
    }

    [AllowAnonymous]
    public IActionResult AccesRefuse() => View();
}
