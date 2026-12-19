using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/daily-menus")]
public class DailyMenusApiController : ControllerBase
{
  private readonly ApplicationDbContext _context;

  public DailyMenusApiController(ApplicationDbContext context)
  {
    _context = context;
  }

  [HttpGet]
  public async Task<ActionResult<Dictionary<string, DailyMenu>>> GetAll()
  {
    var menus = await _context.DailyMenus.ToDictionaryAsync(m => m.Date);
    return Ok(menus);
  }

  [HttpGet("{date}")]
  public async Task<ActionResult<DailyMenu>> GetByDate(string date)
  {
    var menu = await _context.DailyMenus.FindAsync(date);
    if (menu == null)
      return NotFound();

    return Ok(menu);
  }

  [HttpPut("{date}")]
  public async Task<ActionResult<DailyMenu>> Upsert(string date, [FromBody] DailyMenu payload)
  {
    var existing = await _context.DailyMenus.FindAsync(date);
    var wasUpdated = existing?.Status == "updated";

    if (existing == null)
    {
      existing = new DailyMenu
      {
        Date = date,
        Status = payload.Status,
        UpdatedAt = payload.UpdatedAt,
        ItemIds = payload.ItemIds ?? []
      };
      _context.DailyMenus.Add(existing);
    }
    else
    {
      existing.Status = payload.Status;
      existing.UpdatedAt = payload.UpdatedAt;
      existing.ItemIds = payload.ItemIds ?? [];
    }

    if (!wasUpdated && existing.Status == "updated")
    {
      var timeStr = (existing.UpdatedAt ?? DateTime.Now.ToString("HH:mm:ss"));
      var shortTime = timeStr.Length >= 5 ? timeStr[..5] : timeStr;
      _context.Notifications.Add(new Notification
      {
        Role = "customer",
        Type = "menu_updated",
        Title = "Menu hôm nay đã được cập nhật",
        Message = $"Thực đơn ngày {date} đã mở đặt món lúc {shortTime}.",
        Time = shortTime,
        Read = false
      });
    }

    await _context.SaveChangesAsync();
    return Ok(existing);
  }
}
