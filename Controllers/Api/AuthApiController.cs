using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Authorization;
using PhoHuyenWeb.Models;
using PhoHuyenWeb.Services;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/auth")]
public sealed class AuthApiController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly JwtTokenService _jwtTokenService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public AuthApiController(
        UserManager<ApplicationUser> userManager,
        JwtTokenService jwtTokenService,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var email = request.Email.Trim().ToLowerInvariant();
        var existingByEmail = await _userManager.FindByEmailAsync(email);
        if (existingByEmail is not null)
            return Conflict(new { message = "Email này đã được đăng ký." });

        var username = email;
        var user = new ApplicationUser
        {
            UserName = username,
            Email = email,
            DisplayName = request.FullName.Trim(),
            Role = "Customer",
            Permissions = AppPermissions.DefaultsForRole("Customer").ToList(),
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = string.Join(" ", result.Errors.Select(e => e.Description))
            });
        }

        var token = _jwtTokenService.CreateToken(user);
        return Ok(new { token, user = ToSafeUser(user) });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var identifier = request.Identifier.Trim();
        var user = await _userManager.FindByEmailAsync(identifier)
            ?? await _userManager.FindByNameAsync(identifier);

        if (user is null)
            return Unauthorized(new { message = "Tài khoản hoặc mật khẩu không đúng." });

        var valid = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!valid)
            return Unauthorized(new { message = "Tài khoản hoặc mật khẩu không đúng." });

        var token = _jwtTokenService.CreateToken(user);
        return Ok(new { token, user = ToSafeUser(user) });
    }

    [HttpPost("google")]
    public async Task<IActionResult> GoogleSignIn([FromBody] GoogleAuthRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.IdToken))
            return BadRequest(new { message = "Thiếu Google ID token." });

        var client = _httpClientFactory.CreateClient();
        var response = await client.GetAsync(
            $"https://oauth2.googleapis.com/tokeninfo?id_token={Uri.EscapeDataString(request.IdToken)}");

        if (!response.IsSuccessStatusCode)
            return Unauthorized(new { message = "Token Google không hợp lệ hoặc đã hết hạn." });

        var payloadText = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(payloadText);
        var root = doc.RootElement;

        var configuredClientId = _configuration["Google:ClientId"];
        if (!string.IsNullOrWhiteSpace(configuredClientId))
        {
            var aud = root.TryGetProperty("aud", out var audProp) ? audProp.GetString() : null;
            if (!string.Equals(aud, configuredClientId, StringComparison.Ordinal))
                return Unauthorized(new { message = "Google Client ID không khớp." });
        }

        var googleId = root.TryGetProperty("sub", out var subProp) ? subProp.GetString() : null;
        var email = root.TryGetProperty("email", out var emailProp) ? emailProp.GetString()?.Trim().ToLowerInvariant() : null;
        var name = root.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
        var picture = root.TryGetProperty("picture", out var picProp) ? picProp.GetString() : null;

        if (string.IsNullOrWhiteSpace(googleId) || string.IsNullOrWhiteSpace(email))
            return Unauthorized(new { message = "Không thể lấy thông tin email từ Google." });

        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.GoogleId == googleId)
            ?? await _userManager.FindByEmailAsync(email);

        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = string.IsNullOrWhiteSpace(name) ? email.Split('@')[0] : name,
                GoogleId = googleId,
                AvatarUrl = picture,
                Role = "Customer",
                Permissions = AppPermissions.DefaultsForRole("Customer").ToList(),
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(user);
            if (!createResult.Succeeded)
            {
                return BadRequest(new
                {
                    message = string.Join(" ", createResult.Errors.Select(e => e.Description))
                });
            }
        }
        else
        {
            var changed = false;
            if (string.IsNullOrWhiteSpace(user.GoogleId))
            {
                user.GoogleId = googleId;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(picture) && user.AvatarUrl != picture)
            {
                user.AvatarUrl = picture;
                changed = true;
            }
            if (changed)
                await _userManager.UpdateAsync(user);
        }

        var token = _jwtTokenService.CreateToken(user);
        return Ok(new { token, user = ToSafeUser(user) });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return Unauthorized();

        return Ok(ToSafeUser(user));
    }

    internal static object ToSafeUser(ApplicationUser user) => new
    {
        id = user.Id,
        username = user.UserName,
        email = user.Email,
        displayName = user.DisplayName ?? user.UserName ?? user.Email,
        role = user.Role,
        permissions = user.Permissions.Count > 0
            ? user.Permissions
            : AppPermissions.DefaultsForRole(
                user.Role is "Admin" or "Seller" or "Customer" ? user.Role : "Customer"),
        avatarUrl = user.AvatarUrl,
        hasGoogle = !string.IsNullOrWhiteSpace(user.GoogleId),
        createdAt = user.CreatedAt
    };
}

public sealed class RegisterRequest
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [StringLength(100)]
    public string FullName { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    [MinLength(6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    public string Password { get; init; } = string.Empty;
}

public sealed class LoginRequest
{
    [Required(ErrorMessage = "Vui lòng nhập email hoặc tên đăng nhập")]
    public string Identifier { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    public string Password { get; init; } = string.Empty;
}

public sealed class GoogleAuthRequest
{
    [Required]
    public string IdToken { get; init; } = string.Empty;
}
