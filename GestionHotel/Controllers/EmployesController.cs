using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Controllers;

[Authorize(Roles = "Admin")]
public sealed class EmployesController(HotelContext db) : Controller
{
    public async Task<IActionResult> Index() =>
        View(
            await db.Employees.Include(x => x.EmployeeRole).OrderBy(x => x.LastName).ToListAsync()
        );

    public async Task<IActionResult> Create()
    {
        ViewBag.Roles = await db.EmployeeRoles.ToListAsync();
        return View(new Employee());
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [Bind("FirstName,LastName,Phone,Email,Salary,HireDate,EmployeeRoleId,IsActive")] Employee x
    )
    {
        ViewBag.Roles = await db.EmployeeRoles.ToListAsync();
        if (
            !ModelState.IsValid
            || x.Salary < 0
            || !await db.EmployeeRoles.AnyAsync(role => role.Id == x.EmployeeRoleId)
        )
            return View(x);
        db.Employees.Add(x);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var x = await db.Employees.FindAsync(id);
        if (x is null)
            return NotFound();
        ViewBag.Roles = await db.EmployeeRoles.ToListAsync();
        return View(x);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, Employee input)
    {
        var x = await db.Employees.FindAsync(id);
        if (x is null)
            return NotFound();
        ViewBag.Roles = await db.EmployeeRoles.ToListAsync();
        if (
            !ModelState.IsValid
            || input.Salary < 0
            || !await db.EmployeeRoles.AnyAsync(role => role.Id == input.EmployeeRoleId)
        )
            return View(input);
        x.FirstName = input.FirstName;
        x.LastName = input.LastName;
        x.Email = input.Email;
        x.Phone = input.Phone;
        x.HireDate = input.HireDate;
        x.Salary = input.Salary;
        x.EmployeeRoleId = input.EmployeeRoleId;
        x.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
