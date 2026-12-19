using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Authorization;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/orders")]
public class OrdersApiController : ControllerBase
{
  private readonly ApplicationDbContext _context;

  public OrdersApiController(ApplicationDbContext context)
  {
    _context = context;
  }

  [HttpGet]
  public async Task<ActionResult<IEnumerable<Order>>> GetAll(
      [FromQuery] string? date,
      [FromQuery] string? status,
      [FromQuery] string? customerName)
  {
    var query = _context.Orders.AsQueryable();

    if (!string.IsNullOrWhiteSpace(date))
      query = query.Where(o => o.OrderDate == date);

    if (!string.IsNullOrWhiteSpace(status) && status != "all")
      query = query.Where(o => o.Status == status);

    if (!string.IsNullOrWhiteSpace(customerName))
      query = query.Where(o => o.CustomerName == customerName);

    var orders = await query
        .OrderByDescending(o => o.CreatedAt)
        .ThenByDescending(o => o.OrderDate)
        .ThenByDescending(o => o.OrderTime)
        .ToListAsync();

    return Ok(orders);
  }

  [HttpPost]
  public async Task<ActionResult<Order>> Create([FromBody] CreateOrderRequest request)
  {
    if (!ModelState.IsValid)
      return ValidationProblem(ModelState);

    var foodEntity = await _context.Foods.FindAsync(request.FoodId);
    if (foodEntity is not null && !foodEntity.IsAvailable)
      return BadRequest(new { message = $"Món \"{foodEntity.Name}\" hiện đã hết, vui lòng chọn món khác." });

    var now = DateTime.Now;
    var orderDate = string.IsNullOrWhiteSpace(request.OrderDate)
        ? now.ToString("yyyy-MM-dd")
        : request.OrderDate;
    var orderTime = string.IsNullOrWhiteSpace(request.OrderTime)
        ? now.ToString("HH:mm:ss")
        : request.OrderTime;

    var addons = request.Addons ?? [];
    var addonsTotal = addons.Sum(a => a.Price);
    var qty = Math.Max(1, request.Quantity);
    var totalPrice = (request.UnitPrice + addonsTotal) * qty;

    var countToday = await _context.Orders.CountAsync(o => o.OrderDate == orderDate);
    var orderId = $"ORD-{now:yyyyMMdd}-{countToday + 1:D3}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";

    var order = new Order
    {
      Id = orderId,
      UserId = User.FindFirst("sub")?.Value,
      CustomerName = request.CustomerName.Trim(),
      RecipientName = request.RecipientName.Trim(),
      AddressId = request.AddressId,
      AddressName = request.AddressName,
      Floor = request.Floor,
      FoodId = request.FoodId,
      FoodName = request.FoodName,
      UnitPrice = request.UnitPrice,
      Quantity = qty,
      Addons = addons,
      Notes = request.Notes ?? [],
      TotalPrice = totalPrice,
      OrderDate = orderDate,
      OrderTime = orderTime,
      IsPrepared = false,
      IsPaid = false,
      Status = "placed",
      CreatedAt = DateTime.UtcNow
    };

    _context.Orders.Add(order);

    var shortTime = orderTime.Length >= 5 ? orderTime[..5] : orderTime;
    _context.Notifications.Add(new Notification
    {
      Role = "seller",
      Type = "new_order",
      Title = $"Đơn hàng mới {order.Id}",
      Message = $"{order.RecipientName} ({order.Floor}) vừa đặt {order.Quantity}x {order.FoodName}.",
      Time = shortTime,
      Read = false,
      CreatedAt = DateTime.UtcNow
    });

    await _context.SaveChangesAsync();
    return CreatedAtAction(nameof(GetAll), new { id = order.Id }, order);
  }

  [HttpPatch("{id}/prepared")]
  public async Task<ActionResult<Order>> TogglePrepared(string id, [FromBody] ToggleFlagRequest? request)
  {
    var order = await _context.Orders.FindAsync(id);
    if (order == null)
      return NotFound(new { message = "Không tìm thấy đơn hàng" });

    if (order.Status == "cancelled")
      return BadRequest(new { message = "Đơn hàng đã hủy không thể cập nhật trạng thái làm món." });

    order.IsPrepared = request?.Value ?? !order.IsPrepared;
    await _context.SaveChangesAsync();
    return Ok(order);
  }

  [HttpPatch("{id}/paid")]
  public async Task<ActionResult<Order>> TogglePaid(string id, [FromBody] ToggleFlagRequest? request)
  {
    var order = await _context.Orders.FindAsync(id);
    if (order == null)
      return NotFound(new { message = "Không tìm thấy đơn hàng" });

    if (order.Status == "cancelled")
      return BadRequest(new { message = "Đơn hàng đã hủy không thể cập nhật trạng thái thanh toán." });

    order.IsPaid = request?.Value ?? !order.IsPaid;
    await _context.SaveChangesAsync();
    return Ok(order);
  }

  [HttpPatch("{id}/status")]
  public async Task<ActionResult<Order>> UpdateStatus(string id, [FromBody] UpdateOrderStatusRequest request)
  {
    var order = await _context.Orders.FindAsync(id);
    if (order == null)
      return NotFound(new { message = "Không tìm thấy đơn hàng" });

    order.Status = request.Status;

    if (request.Status == "ready" || request.Status == "delivering" || request.Status == "completed")
    {
      var shortTime = DateTime.Now.ToString("HH:mm");
      var statusLabel = request.Status switch
      {
        "ready" => "đã lên món",
        "delivering" => "đang được giao",
        "completed" => "đã hoàn thành",
        _ => "đã cập nhật"
      };
      _context.Notifications.Add(new Notification
      {
        Role = "customer",
        Type = "order_status",
        Title = $"Đơn {order.Id} {statusLabel}",
        Message = $"Phần {order.FoodName} ({order.Floor}) {statusLabel}.",
        Time = shortTime,
        Read = false,
        CreatedAt = DateTime.UtcNow
      });
    }

    await _context.SaveChangesAsync();
    return Ok(order);
  }

  [HttpPost("{id}/cancel")]
  public async Task<ActionResult<Order>> Cancel(string id)
  {
    var order = await _context.Orders.FindAsync(id);
    if (order == null)
      return NotFound(new { message = "Không tìm thấy đơn hàng" });

    if (order.Status == "cancelled")
      return Ok(order);

    var isAdmin = AppAccessClaims.IsAdmin(User);
    if (!isAdmin)
    {
      if (order.IsPrepared || order.IsPaid || order.Status == "completed" || order.Status == "delivered")
      {
        return BadRequest(new
        {
          message = "Chỉ được hủy đơn khi món chưa làm và chưa thanh toán."
        });
      }
    }

    order.Status = "cancelled";
    var shortTime = DateTime.Now.ToString("HH:mm");
    _context.Notifications.Add(new Notification
    {
      Role = isAdmin ? "customer" : "seller",
      Type = "order_cancelled",
      Title = $"Đơn {order.Id} đã bị hủy",
      Message = isAdmin
          ? $"Admin đã hủy đơn {order.FoodName} ({order.OrderDate})."
          : $"{order.CustomerName} ({order.Floor}) đã hủy đơn {order.FoodName}.",
      Time = shortTime,
      Read = false,
      CreatedAt = DateTime.UtcNow
    });

    await _context.SaveChangesAsync();
    return Ok(order);
  }
}

public sealed class CreateOrderRequest
{
  public string CustomerName { get; set; } = string.Empty;
  public string RecipientName { get; set; } = string.Empty;
  public string AddressId { get; set; } = string.Empty;
  public string AddressName { get; set; } = string.Empty;
  public string Floor { get; set; } = string.Empty;
  public int FoodId { get; set; }
  public string FoodName { get; set; } = string.Empty;
  public decimal UnitPrice { get; set; }
  public int Quantity { get; set; } = 1;
  public List<OrderAddon>? Addons { get; set; }
  public List<string>? Notes { get; set; }
  public string? OrderDate { get; set; }
  public string? OrderTime { get; set; }
}

public sealed class ToggleFlagRequest
{
  public bool? Value { get; set; }
}

public sealed class UpdateOrderStatusRequest
{
  public string Status { get; set; } = string.Empty;
}
