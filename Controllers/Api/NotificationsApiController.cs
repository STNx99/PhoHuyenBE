using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/notifications")]
public class NotificationsApiController : ControllerBase
{
  private readonly ApplicationDbContext _context;

  public NotificationsApiController(ApplicationDbContext context)
  {
    _context = context;
  }

  [HttpGet]
  public async Task<ActionResult<IEnumerable<Notification>>> GetAll([FromQuery] string? role)
  {
    var query = _context.Notifications.AsQueryable();
    if (!string.IsNullOrWhiteSpace(role))
      query = query.Where(n => n.Role == role);

    var items = await query
        .OrderByDescending(n => n.CreatedAt)
        .ToListAsync();

    return Ok(items);
  }

  [HttpPatch("{id}/read")]
  public async Task<IActionResult> MarkRead(string id)
  {
    var notification = await _context.Notifications.FindAsync(id);
    if (notification == null)
      return NotFound();

    notification.Read = true;
    await _context.SaveChangesAsync();
    return Ok(notification);
  }

  [HttpPost("read-all")]
  public async Task<IActionResult> MarkAllRead([FromQuery] string? role)
  {
    var query = _context.Notifications.Where(n => !n.Read);
    if (!string.IsNullOrWhiteSpace(role))
      query = query.Where(n => n.Role == role);

    var items = await query.ToListAsync();
    foreach (var item in items)
      item.Read = true;

    await _context.SaveChangesAsync();
    return Ok(new { updated = items.Count });
  }
}
