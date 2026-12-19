using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using PhoHuyenWeb.Authorization;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Services;

public sealed class JwtTokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public string CreateToken(ApplicationUser user)
    {
        var keyString = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var issuer = _configuration["Jwt:Issuer"] ?? "PhoHuyenWeb";
        var audience = _configuration["Jwt:Audience"] ?? "PhoHuyenWebClient";

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new("email", user.Email ?? string.Empty),
            new("name", user.DisplayName ?? user.UserName ?? user.Email ?? "User"),
            new("role", user.Role),
            new(ClaimTypes.Role, user.Role),
        };

        var permissions = user.Permissions.Count > 0
            ? user.Permissions
            : AppPermissions.DefaultsForRole(
                user.Role is "Admin" or "Seller" or "Customer" ? user.Role : "Customer");

        foreach (var permission in permissions.Distinct(StringComparer.Ordinal))
        {
            claims.Add(new Claim("permission", permission));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
