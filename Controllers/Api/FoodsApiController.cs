using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/foods")]
public class FoodsApiController : ControllerBase
{
  private readonly ApplicationDbContext _context;

  public FoodsApiController(ApplicationDbContext context)
  {
    _context = context;
  }

  [HttpGet]
  public async Task<ActionResult<IEnumerable<Food>>> GetAll([FromQuery] string? category, [FromQuery] string? search)
  {
    var query = _context.Foods.AsQueryable();

    if (!string.IsNullOrWhiteSpace(category) && category != "all")
    {
      query = query.Where(f => f.Category == category);
    }

    if (!string.IsNullOrWhiteSpace(search))
    {
      var term = search.Trim().ToLower();
      query = query.Where(f =>
          f.Name.ToLower().Contains(term) ||
          (f.Description != null && f.Description.ToLower().Contains(term)) ||
          f.Category.ToLower().Contains(term));
    }

    var foods = await query.OrderByDescending(f => f.Id).ToListAsync();
    return Ok(foods);
  }

  [HttpGet("{id:int}")]
  public async Task<ActionResult<Food>> GetById(int id)
  {
    var food = await _context.Foods.FindAsync(id);
    if (food == null)
      return NotFound(new { message = "Không tìm thấy món ăn" });

    return Ok(food);
  }

  [HttpPost]
  public async Task<ActionResult<Food>> Create([FromBody] Food food)
  {
    if (!ModelState.IsValid)
      return ValidationProblem(ModelState);

    _context.Foods.Add(food);
    await _context.SaveChangesAsync();

    return CreatedAtAction(nameof(GetById), new { id = food.Id }, food);
  }

  [HttpPut("{id:int}")]
  public async Task<ActionResult<Food>> Update(int id, [FromBody] Food food)
  {
    if (id != food.Id)
      return BadRequest(new { message = "ID món ăn không khớp" });

    if (!ModelState.IsValid)
      return ValidationProblem(ModelState);

    var existing = await _context.Foods.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy món ăn" });

    existing.Name = food.Name;
    existing.Price = food.Price;
    existing.Description = food.Description;
    existing.Category = food.Category;
    existing.IsAvailable = food.IsAvailable;
    existing.ImageUrl = food.ImageUrl;

    await _context.SaveChangesAsync();
    return Ok(existing);
  }

  [HttpPatch("{id:int}/availability")]
  public async Task<ActionResult<Food>> ToggleAvailability(int id, [FromBody] ToggleAvailabilityRequest? request)
  {
    var existing = await _context.Foods.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy món ăn" });

    existing.IsAvailable = request?.IsAvailable ?? !existing.IsAvailable;
    await _context.SaveChangesAsync();
    return Ok(existing);
  }

  [HttpDelete("{id:int}")]
  public async Task<IActionResult> Delete(int id)
  {
    var food = await _context.Foods.FindAsync(id);
    if (food == null)
      return NotFound(new { message = "Không tìm thấy món ăn" });

    _context.Foods.Remove(food);
    await _context.SaveChangesAsync();

    return NoContent();
  }
}

public sealed class ToggleAvailabilityRequest
{
  public bool? IsAvailable { get; set; }
}
