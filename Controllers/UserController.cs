using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Authorization;
using PhoHuyenWeb.Controllers.Api;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UserController : ControllerBase
{
    private static readonly HashSet<string> Roles =
        new(["Admin", "Seller", "Customer"], StringComparer.Ordinal);

    private readonly UserManager<ApplicationUser> _userManager;

    public UserController(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    [HttpGet]
    [RequirePermission(AppPermissions.UsersRead)]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _userManager.Users
            .OrderByDescending(u => u.CreatedAt)
            .ToListAsync();

        return Ok(users.Select(AuthApiController.ToSafeUser));
    }

    [HttpGet("{userId}")]
    [RequirePermission(AppPermissions.UsersRead)]
    public async Task<IActionResult> GetUser(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return NotFound();

        return Ok(AuthApiController.ToSafeUser(user));
    }

    [HttpPost]
    [RequirePermission(AppPermissions.UsersCreate)]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        if (!Roles.Contains(request.Role))
            return BadRequest(new { message = "Role phải là Admin, Seller, hoặc Customer." });

        if (request.Role == "Admin" && !AppAccessClaims.IsAdmin(User))
            return Forbid();

        var email = request.Email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(email) is not null)
            return Conflict(new { message = "Email này đã tồn tại." });

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            Role = request.Role,
            Permissions = AppPermissions.DefaultsForRole(request.Role).ToList(),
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

        return CreatedAtAction(nameof(GetUser), new { userId = user.Id }, AuthApiController.ToSafeUser(user));
    }

    [HttpPut("{userId}")]
    [RequirePermission(AppPermissions.UsersUpdate)]
    public async Task<IActionResult> UpdateUser(string userId, [FromBody] UpdateUserRequest request)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return NotFound();

        if (!string.IsNullOrWhiteSpace(request.DisplayName))
            user.DisplayName = request.DisplayName.Trim();

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        return Ok(AuthApiController.ToSafeUser(user));
    }

    [HttpPatch("{userId}/access")]
    [RequirePermission(AppPermissions.PermissionsManage)]
    public async Task<IActionResult> UpdateUserAccess(
        string userId,
        [FromBody] UpdateUserAccessRequest request)
    {
        if (!Roles.Contains(request.Role))
            return BadRequest(new { message = "Role phải là Admin, Seller, hoặc Customer." });

        if (request.Role == "Admin" && !AppAccessClaims.IsAdmin(User))
            return Forbid();

        var permissions = request.Permissions is { Count: > 0 }
            ? request.Permissions
            : AppPermissions.DefaultsForRole(request.Role).ToList();

        if (permissions.Any(p => !AppPermissions.All.Contains(p, StringComparer.Ordinal)))
        {
            return BadRequest(new
            {
                message = "Một hoặc nhiều quyền không được hỗ trợ.",
                allowedPermissions = AppPermissions.All
            });
        }

        if (!AppAccessClaims.IsAdmin(User) &&
            permissions.Contains(AppPermissions.PermissionsManage, StringComparer.Ordinal))
        {
            return Forbid();
        }

        var currentUserId = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.Equals(currentUserId, userId, StringComparison.Ordinal) &&
            request.Role != "Admin")
        {
            return Conflict(new { message = "Không thể tự hạ quyền Admin của chính mình." });
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return NotFound();

        user.Role = request.Role;
        user.Permissions = permissions.Distinct(StringComparer.Ordinal).ToList();

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        return Ok(AuthApiController.ToSafeUser(user));
    }

    [HttpGet("permissions")]
    [RequirePermission(AppPermissions.PermissionsManage)]
    public IActionResult GetPermissions() => Ok(AppPermissions.All);

    [HttpDelete("{userId}")]
    [RequirePermission(AppPermissions.UsersDelete)]
    public async Task<IActionResult> DeleteUser(string userId)
    {
        var currentUserId = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.Equals(currentUserId, userId, StringComparison.Ordinal))
            return Conflict(new { message = "Bạn không thể tự xóa tài khoản của mình." });

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return NotFound();

        await _userManager.DeleteAsync(user);
        return NoContent();
    }
}

public sealed class CreateUserRequest
{
    [Required]
    [StringLength(100)]
    public string DisplayName { get; init; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [MinLength(6)]
    public string Password { get; init; } = string.Empty;

    public string Role { get; init; } = "Customer";
}

public sealed class UpdateUserRequest
{
    [StringLength(100)]
    public string? DisplayName { get; init; }
}

public sealed class UpdateUserAccessRequest
{
    [Required]
    public string Role { get; init; } = string.Empty;

    public List<string>? Permissions { get; init; }
}
