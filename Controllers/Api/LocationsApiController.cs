using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/locations")]
public class LocationsApiController : ControllerBase
{
  private readonly ApplicationDbContext _context;

  public LocationsApiController(ApplicationDbContext context)
  {
    _context = context;
  }

  [HttpGet]
  public async Task<ActionResult<IEnumerable<Location>>> GetAll()
  {
    var locations = await _context.Locations.OrderBy(l => l.Name).ToListAsync();
    return Ok(locations);
  }

  [HttpPost]
  public async Task<ActionResult<Location>> Create([FromBody] Location location)
  {
    if (!ModelState.IsValid)
      return ValidationProblem(ModelState);

    if (string.IsNullOrWhiteSpace(location.Id))
      location.Id = $"loc-{Guid.NewGuid():N}"[..16];

    if (location.Floors.Count == 0)
      location.Floors = ["Lầu 1"];

    _context.Locations.Add(location);
    await _context.SaveChangesAsync();

    return CreatedAtAction(nameof(GetAll), new { id = location.Id }, location);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<Location>> Update(string id, [FromBody] Location location)
  {
    var existing = await _context.Locations.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy địa chỉ" });

    existing.Name = location.Name;
    existing.AddressDetail = location.AddressDetail;
    existing.Enabled = location.Enabled;
    existing.Hidden = location.Hidden;
    existing.Floors = location.Floors;

    await _context.SaveChangesAsync();
    return Ok(existing);
  }

  [HttpDelete("{id}")]
  public async Task<IActionResult> Delete(string id)
  {
    var existing = await _context.Locations.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy địa chỉ" });

    _context.Locations.Remove(existing);
    await _context.SaveChangesAsync();
    return NoContent();
  }
}
