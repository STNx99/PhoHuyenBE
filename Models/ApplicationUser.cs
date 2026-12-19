using Microsoft.AspNetCore.Identity;

namespace PhoHuyenWeb.Models;

public class ApplicationUser : IdentityUser
{
  public string? DisplayName { get; set; }

  public string Role { get; set; } = "Customer";

  public List<string> Permissions { get; set; } = [];

  public string? GoogleId { get; set; }

  public string? AvatarUrl { get; set; }

  public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
