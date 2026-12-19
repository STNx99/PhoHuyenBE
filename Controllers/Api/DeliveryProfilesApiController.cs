using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/delivery-profiles")]
public class DeliveryProfilesApiController : ControllerBase
{
  private readonly ApplicationDbContext _context;

  public DeliveryProfilesApiController(ApplicationDbContext context)
  {
    _context = context;
  }

  [HttpGet]
  public async Task<ActionResult<IEnumerable<DeliveryProfile>>> GetAll()
  {
    var userId = User.FindFirst("sub")?.Value;
    var query = _context.DeliveryProfiles.AsQueryable();

    if (!string.IsNullOrWhiteSpace(userId))
    {
      query = query.Where(p => p.UserId == userId || p.UserId == null);
    }

    var profiles = await query.OrderByDescending(p => p.IsDefault).ToListAsync();
    return Ok(profiles);
  }

  [HttpPost]
  public async Task<ActionResult<DeliveryProfile>> Create([FromBody] DeliveryProfile profile)
  {
    if (!ModelState.IsValid)
      return ValidationProblem(ModelState);

    var userId = User.FindFirst("sub")?.Value;
    if (string.IsNullOrWhiteSpace(profile.Id))
      profile.Id = $"dp-{Guid.NewGuid():N}"[..16];

    profile.UserId ??= userId;

    if (profile.IsDefault)
    {
      var others = await _context.DeliveryProfiles
          .Where(p => p.UserId == profile.UserId)
          .ToListAsync();
      foreach (var other in others)
      {
        other.IsDefault = false;
      }
    }

    _context.DeliveryProfiles.Add(profile);
    await _context.SaveChangesAsync();

    return CreatedAtAction(nameof(GetAll), new { id = profile.Id }, profile);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<DeliveryProfile>> Update(string id, [FromBody] DeliveryProfile profile)
  {
    var existing = await _context.DeliveryProfiles.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy thông tin nhận cơm" });

    existing.AddressId = profile.AddressId;
    existing.Floor = profile.Floor;
    existing.RecipientName = profile.RecipientName;
    existing.IsDefault = profile.IsDefault;

    if (profile.IsDefault)
    {
      var others = await _context.DeliveryProfiles
          .Where(p => p.Id != id && p.UserId == existing.UserId)
          .ToListAsync();
      foreach (var other in others)
      {
        other.IsDefault = false;
      }
    }

    await _context.SaveChangesAsync();
    return Ok(existing);
  }

  [HttpDelete("{id}")]
  public async Task<IActionResult> Delete(string id)
  {
    var existing = await _context.DeliveryProfiles.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy thông tin nhận cơm" });

    _context.DeliveryProfiles.Remove(existing);
    await _context.SaveChangesAsync();
    return NoContent();
  }
}
