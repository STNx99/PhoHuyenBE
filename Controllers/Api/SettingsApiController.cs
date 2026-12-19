using Microsoft.AspNetCore.Mvc;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/settings")]
public class SettingsApiController : ControllerBase
{
  private readonly ApplicationDbContext _context;

  public SettingsApiController(ApplicationDbContext context)
  {
    _context = context;
  }

  [HttpGet]
  public async Task<ActionResult<AppSetting>> Get()
  {
    var setting = await _context.AppSettings.FindAsync(1);
    if (setting == null)
    {
      setting = new AppSetting
      {
        Id = 1,
        BrandName = "Phở Huyền Enterprise",
        CutoffTime = "10:45",
        MenuCleanupTime = "06:00"
      };
      _context.AppSettings.Add(setting);
      await _context.SaveChangesAsync();
    }

    return Ok(setting);
  }

  [HttpPut]
  public async Task<ActionResult<AppSetting>> Update([FromBody] AppSetting payload)
  {
    if (!ModelState.IsValid)
      return ValidationProblem(ModelState);

    var setting = await _context.AppSettings.FindAsync(1);
    if (setting == null)
    {
      setting = new AppSetting { Id = 1 };
      _context.AppSettings.Add(setting);
    }

    setting.BrandName = payload.BrandName.Trim();
    setting.CutoffTime = payload.CutoffTime.Trim();
    setting.MenuCleanupTime = payload.MenuCleanupTime.Trim();

    await _context.SaveChangesAsync();
    return Ok(setting);
  }
}
