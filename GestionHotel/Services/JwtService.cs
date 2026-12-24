using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace GestionHotel;

public class JwtService(IConfiguration configuration)
{
    public static string GetCookieName(IConfiguration config) =>
        config["Jwt:CookieName"] ?? "GestionHotel.Auth";

    public string CookieName => GetCookieName(configuration);

    public void Write(HttpResponse response, int id, string name, string role, int tenant)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, id.ToString()),
            new Claim(ClaimTypes.Name, name),
            new Claim(ClaimTypes.Role, role),
            new Claim("tenant_id", tenant.ToString()),
        };
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!)
        );
        var token = new JwtSecurityToken(
            "GestionHotel",
            "GestionHotel.Web",
            claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );
        response.Cookies.Append(
            CookieName,
            new JwtSecurityTokenHandler().WriteToken(token),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                MaxAge = TimeSpan.FromHours(8),
            }
        );
    }
}
