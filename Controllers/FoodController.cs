using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Models;

public class Food
{
  public int Id { get; set; }

  [Required(ErrorMessage = "Tên món ăn không được để trống")]
  [StringLength(100, ErrorMessage = "Tên món ăn không được vượt quá 100 ký tự")]
  public string Name { get; set; } = string.Empty;

  [Required(ErrorMessage = "Vui lòng nhập giá")]
  [Range(0, 100000000)]
  public decimal Price { get; set; }

  [StringLength(500)]
  public string? Description { get; set; }

  [Required(ErrorMessage = "Vui lòng nhập danh mục")]
  public string Category { get; set; } = string.Empty;

  public bool IsAvailable { get; set; } = true;

  public string? ImageUrl { get; set; }

}

public class FoodController : Controller
{
  private readonly ApplicationDbContext _context;

  public FoodController(ApplicationDbContext context)
  {
    _context = context;
  }

  // Read
  public async Task<IActionResult> Index()
  {
    var foods = await _context.Foods.ToListAsync();
    return View(foods);
  }

  // Create
  public IActionResult Create()
  {
    return View();
  }

  //Create and Save
  [HttpPost]
  [ValidateAntiForgeryToken]
  public async Task<IActionResult> Create(Food food)
  {
    if (!ModelState.IsValid)
      return View(food);

    _context.Foods.Add(food);
    await _context.SaveChangesAsync();

    return RedirectToAction(nameof(Index));
  }

  //Update
  public async Task<IActionResult> Edit(int id)
  {
    var food = await _context.Foods.FindAsync(id);

    if (food == null)
      return NotFound();

    return View(food);
  }

  //Update and Save
  [HttpPost]
  [ValidateAntiForgeryToken]
  public async Task<IActionResult> Edit(int id, Food food)
  {
    if (id != food.Id)
      return NotFound();

    if (!ModelState.IsValid)
      return View(food);

    _context.Update(food);
    await _context.SaveChangesAsync();

    return RedirectToAction(nameof(Index));
  }

  //Delete
  public async Task<IActionResult> Delete(int id)
  {
    var food = await _context.Foods.FindAsync(id);

    if (food == null)
      return NotFound();

    _context.Foods.Remove(food);
    await _context.SaveChangesAsync();

    return RedirectToAction(nameof(Index));
  }
}