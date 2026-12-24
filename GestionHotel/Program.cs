using System.Security.Claims;
using System.Text;
using GestionHotel;
using GestionHotel.Data;
using GestionHotel.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var soutenance = builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Soutenance:Enabled");
if (soutenance)
    builder.Configuration["Jwt:SigningKey"] = builder.Configuration["Soutenance:SigningKey"];

builder.Services.AddControllersWithViews(o =>
    o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute())
);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddDbContext<HotelContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("HotelDb"))
);
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IPasswordHasher<Customer>, PasswordHasher<Customer>>();
builder.Services.AddScoped<GestionHotel.BookingPayments>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<HotelPictures>();
builder.Services.AddHostedService<GestionHotel.BookingWorker>();
var signingKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
    throw new InvalidOperationException(
        "Configure Jwt:SigningKey with at least 32 bytes using user secrets or an environment variable."
    );
builder
    .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "GestionHotel",
            ValidateAudience = true,
            ValidAudience = "GestionHotel.Web",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Cookies[JwtService.GetCookieName(builder.Configuration)];
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<HotelContext>();
                var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var tenantId = context.Principal?.FindFirstValue("tenant_id");
                var role = context.Principal?.FindFirstValue(ClaimTypes.Role);
                if (role == "Client")
                {
                    if (
                        tenantId != "0"
                        || !int.TryParse(id, out var customerId)
                        || !await db.Customers.AnyAsync(c => c.Id == customerId)
                    )
                        context.Fail("Invalid customer");
                    return;
                }
                if (
                    !int.TryParse(id, out var userId)
                    || !int.TryParse(tenantId, out var hotelId)
                    || !await db
                        .Users.IgnoreQueryFilters()
                        .AnyAsync(u =>
                            u.Id == userId
                            && u.TenantId == hotelId
                            && u.IsActive
                            && u.Role!.Name == role
                        )
                )
                    context.Fail("Account is no longer active.");
            },
            OnChallenge = context =>
            {
                if (!context.Response.HasStarted)
                {
                    context.HandleResponse();
                    context.Response.Redirect(
                        (
                            context.Request.Path.StartsWithSegments("/Voyage")
                                ? "/Voyage/Connexion"
                                : "/Compte/Connexion"
                        )
                            + "?returnUrl="
                            + Uri.EscapeDataString(
                                context.Request.Path + context.Request.QueryString
                            )
                    );
                }
                return Task.CompletedTask;
            },
            OnForbidden = context =>
            {
                context.Response.Redirect("/Compte/AccesRefuse");
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(name: "default", pattern: "{controller=Hotels}/{action=Index}/{id?}");
if (args.Contains("--seed-demo"))
{
    if (!soutenance)
        throw new InvalidOperationException("Lancer --seed-demo avec le profil Soutenance.");
    using var scope = app.Services.CreateScope();
    await GestionHotel.Demo.Seed(scope.ServiceProvider);
    return;
}
app.Run();

public sealed class HttpTenantContext(IHttpContextAccessor accessor) : ITenantContext
{
    public int TenantId =>
        int.TryParse(accessor.HttpContext?.User.FindFirstValue("tenant_id"), out var id) ? id : 0;
}
