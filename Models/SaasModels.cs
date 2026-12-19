using System.ComponentModel.DataAnnotations;

namespace PhoHuyenWeb.Models;

public class Location
{
  [Key]
  [StringLength(64)]
  public string Id { get; set; } = $"loc-{Guid.NewGuid():N}"[..16];

  [Required]
  [StringLength(150)]
  public string Name { get; set; } = string.Empty;

  [StringLength(300)]
  public string AddressDetail { get; set; } = string.Empty;

  public bool Enabled { get; set; } = true;

  public bool Hidden { get; set; } = false;

  public List<string> Floors { get; set; } = [];
}

public class DeliveryProfile
{
  [Key]
  [StringLength(64)]
  public string Id { get; set; } = $"dp-{Guid.NewGuid():N}"[..16];

  [StringLength(128)]
  public string? UserId { get; set; }

  [Required]
  [StringLength(64)]
  public string AddressId { get; set; } = string.Empty;

  [Required]
  [StringLength(50)]
  public string Floor { get; set; } = string.Empty;

  [Required]
  [StringLength(30)]
  public string RecipientName { get; set; } = string.Empty;

  public bool IsDefault { get; set; }
}

public class DailyMenu
{
  [Key]
  [StringLength(10)]
  public string Date { get; set; } = string.Empty;

  [Required]
  [StringLength(32)]
  public string Status { get; set; } = "not_updated";

  [StringLength(16)]
  public string? UpdatedAt { get; set; }

  public List<int> ItemIds { get; set; } = [];
}

public class OrderAddon
{
  public string Id { get; set; } = string.Empty;
  public string Label { get; set; } = string.Empty;
  public decimal Price { get; set; }
}

public class Order
{
  [Key]
  [StringLength(64)]
  public string Id { get; set; } = string.Empty;

  [StringLength(128)]
  public string? UserId { get; set; }

  [Required]
  [StringLength(120)]
  public string CustomerName { get; set; } = string.Empty;

  [Required]
  [StringLength(120)]
  public string RecipientName { get; set; } = string.Empty;

  [Required]
  [StringLength(64)]
  public string AddressId { get; set; } = string.Empty;

  [Required]
  [StringLength(150)]
  public string AddressName { get; set; } = string.Empty;

  [Required]
  [StringLength(50)]
  public string Floor { get; set; } = string.Empty;

  public int FoodId { get; set; }

  [Required]
  [StringLength(150)]
  public string FoodName { get; set; } = string.Empty;

  public decimal UnitPrice { get; set; }

  public int Quantity { get; set; } = 1;

  public List<OrderAddon> Addons { get; set; } = [];

  public List<string> Notes { get; set; } = [];

  public decimal TotalPrice { get; set; }

  [Required]
  [StringLength(10)]
  public string OrderDate { get; set; } = string.Empty;

  [Required]
  [StringLength(16)]
  public string OrderTime { get; set; } = string.Empty;

  public bool IsPrepared { get; set; }

  public bool IsPaid { get; set; }

  [Required]
  [StringLength(32)]
  public string Status { get; set; } = "placed";

  public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Notification
{
  [Key]
  [StringLength(64)]
  public string Id { get; set; } = $"n-{Guid.NewGuid():N}"[..16];

  [Required]
  [StringLength(32)]
  public string Role { get; set; } = "customer";

  [Required]
  [StringLength(50)]
  public string Type { get; set; } = "info";

  [Required]
  [StringLength(200)]
  public string Title { get; set; } = string.Empty;

  [Required]
  [StringLength(500)]
  public string Message { get; set; } = string.Empty;

  [Required]
  [StringLength(16)]
  public string Time { get; set; } = string.Empty;

  public bool Read { get; set; }

  public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Voucher
{
  [Key]
  [StringLength(64)]
  public string Id { get; set; } = $"v-{Guid.NewGuid():N}"[..16];

  [Required]
  [StringLength(64)]
  public string Code { get; set; } = string.Empty;

  [Required]
  [StringLength(150)]
  public string Title { get; set; } = string.Empty;

  [StringLength(500)]
  public string? Description { get; set; }

  public decimal DiscountAmount { get; set; }

  public int RequiredTicks { get; set; } = 10;

  public bool Active { get; set; } = true;
}

public class RedeemedVoucher
{
  [Key]
  [StringLength(64)]
  public string Id { get; set; } = $"rdm-{Guid.NewGuid():N}"[..18];

  [Required]
  [StringLength(64)]
  public string VoucherId { get; set; } = string.Empty;

  [StringLength(128)]
  public string? UserId { get; set; }

  [Required]
  [StringLength(120)]
  public string CustomerName { get; set; } = string.Empty;

  [Required]
  [StringLength(64)]
  public string Code { get; set; } = string.Empty;

  [Required]
  [StringLength(150)]
  public string Title { get; set; } = string.Empty;

  public int TicksUsed { get; set; } = 10;

  [Required]
  [StringLength(10)]
  public string RedeemedAt { get; set; } = string.Empty;
}

public class AppSetting
{
  [Key]
  public int Id { get; set; } = 1;

  [Required]
  [StringLength(120)]
  public string BrandName { get; set; } = "Phở Huyền Enterprise";

  [Required]
  [StringLength(10)]
  public string CutoffTime { get; set; } = "10:45";

  [Required]
  [StringLength(10)]
  public string MenuCleanupTime { get; set; } = "06:00";
}
