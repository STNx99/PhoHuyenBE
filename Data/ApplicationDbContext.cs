using System.Text.Json;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
  {
  }

  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    base.OnModelCreating(modelBuilder);

    modelBuilder.Entity<Food>()
        .Property(food => food.Price)
        .HasPrecision(18, 2);

    modelBuilder.Entity<Order>()
        .Property(o => o.UnitPrice)
        .HasPrecision(18, 2);

    modelBuilder.Entity<Order>()
        .Property(o => o.TotalPrice)
        .HasPrecision(18, 2);

    modelBuilder.Entity<Voucher>()
        .Property(v => v.DiscountAmount)
        .HasPrecision(18, 2);

    var stringListConverter = new ValueConverter<List<string>, string>(
        v => JsonSerializer.Serialize(v, JsonOptions),
        v => string.IsNullOrWhiteSpace(v) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(v, JsonOptions) ?? new List<string>());

    var stringListComparer = new ValueComparer<List<string>>(
        (c1, c2) => JsonSerializer.Serialize(c1, JsonOptions) == JsonSerializer.Serialize(c2, JsonOptions),
        c => JsonSerializer.Serialize(c, JsonOptions).GetHashCode(),
        c => c.ToList());

    var intListConverter = new ValueConverter<List<int>, string>(
        v => JsonSerializer.Serialize(v, JsonOptions),
        v => string.IsNullOrWhiteSpace(v) ? new List<int>() : JsonSerializer.Deserialize<List<int>>(v, JsonOptions) ?? new List<int>());

    var intListComparer = new ValueComparer<List<int>>(
        (c1, c2) => JsonSerializer.Serialize(c1, JsonOptions) == JsonSerializer.Serialize(c2, JsonOptions),
        c => JsonSerializer.Serialize(c, JsonOptions).GetHashCode(),
        c => c.ToList());

    var addonListConverter = new ValueConverter<List<OrderAddon>, string>(
        v => JsonSerializer.Serialize(v, JsonOptions),
        v => string.IsNullOrWhiteSpace(v) ? new List<OrderAddon>() : JsonSerializer.Deserialize<List<OrderAddon>>(v, JsonOptions) ?? new List<OrderAddon>());

    var addonListComparer = new ValueComparer<List<OrderAddon>>(
        (c1, c2) => JsonSerializer.Serialize(c1, JsonOptions) == JsonSerializer.Serialize(c2, JsonOptions),
        c => JsonSerializer.Serialize(c, JsonOptions).GetHashCode(),
        c => c.Select(a => new OrderAddon { Id = a.Id, Label = a.Label, Price = a.Price }).ToList());

    modelBuilder.Entity<Location>()
        .Property(l => l.Floors)
        .HasConversion(stringListConverter, stringListComparer);

    modelBuilder.Entity<DailyMenu>()
        .Property(m => m.ItemIds)
        .HasConversion(intListConverter, intListComparer);

    modelBuilder.Entity<Order>()
        .Property(o => o.Addons)
        .HasConversion(addonListConverter, addonListComparer);

    modelBuilder.Entity<Order>()
        .Property(o => o.Notes)
        .HasConversion(stringListConverter, stringListComparer);

    modelBuilder.Entity<ApplicationUser>()
        .Property(u => u.Permissions)
        .HasConversion(stringListConverter, stringListComparer);
  }

  public DbSet<Food> Foods { get; set; } = null!;
  public DbSet<Location> Locations { get; set; } = null!;
  public DbSet<DeliveryProfile> DeliveryProfiles { get; set; } = null!;
  public DbSet<DailyMenu> DailyMenus { get; set; } = null!;
  public DbSet<Order> Orders { get; set; } = null!;
  public DbSet<Notification> Notifications { get; set; } = null!;
  public DbSet<Voucher> Vouchers { get; set; } = null!;
  public DbSet<RedeemedVoucher> RedeemedVouchers { get; set; } = null!;
  public DbSet<AppSetting> AppSettings { get; set; } = null!;
}
