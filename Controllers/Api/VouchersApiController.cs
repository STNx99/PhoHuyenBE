using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/vouchers")]
public class VouchersApiController : ControllerBase
{
  private readonly ApplicationDbContext _context;

  public VouchersApiController(ApplicationDbContext context)
  {
    _context = context;
  }

  [HttpGet]
  public async Task<ActionResult<IEnumerable<Voucher>>> GetAll()
  {
    var vouchers = await _context.Vouchers.OrderBy(v => v.Code).ToListAsync();
    return Ok(vouchers);
  }

  [HttpPost]
  public async Task<ActionResult<Voucher>> Create([FromBody] Voucher voucher)
  {
    if (!ModelState.IsValid)
      return ValidationProblem(ModelState);

    if (string.IsNullOrWhiteSpace(voucher.Id))
      voucher.Id = $"v-{Guid.NewGuid():N}"[..16];

    voucher.Code = voucher.Code.Trim().ToUpperInvariant();
    voucher.RequiredTicks = Math.Max(1, voucher.RequiredTicks);

    _context.Vouchers.Add(voucher);
    await _context.SaveChangesAsync();

    return CreatedAtAction(nameof(GetAll), new { id = voucher.Id }, voucher);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<Voucher>> Update(string id, [FromBody] Voucher voucher)
  {
    var existing = await _context.Vouchers.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy voucher" });

    existing.Code = voucher.Code.Trim().ToUpperInvariant();
    existing.Title = voucher.Title.Trim();
    existing.Description = voucher.Description?.Trim();
    existing.DiscountAmount = voucher.DiscountAmount;
    existing.RequiredTicks = Math.Max(1, voucher.RequiredTicks);
    existing.Active = voucher.Active;

    await _context.SaveChangesAsync();
    return Ok(existing);
  }

  [HttpPatch("{id}/toggle")]
  public async Task<ActionResult<Voucher>> Toggle(string id)
  {
    var existing = await _context.Vouchers.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy voucher" });

    existing.Active = !existing.Active;
    await _context.SaveChangesAsync();
    return Ok(existing);
  }

  [HttpDelete("{id}")]
  public async Task<IActionResult> Delete(string id)
  {
    var existing = await _context.Vouchers.FindAsync(id);
    if (existing == null)
      return NotFound(new { message = "Không tìm thấy voucher" });

    _context.Vouchers.Remove(existing);
    await _context.SaveChangesAsync();
    return NoContent();
  }

  [HttpGet("redeemed")]
  public async Task<ActionResult<IEnumerable<RedeemedVoucher>>> GetRedeemed([FromQuery] string? customerName)
  {
    var query = _context.RedeemedVouchers.AsQueryable();
    if (!string.IsNullOrWhiteSpace(customerName))
      query = query.Where(r => r.CustomerName == customerName);

    var items = await query.OrderByDescending(r => r.RedeemedAt).ToListAsync();
    return Ok(items);
  }

  [HttpPost("{id}/redeem")]
  public async Task<ActionResult<RedeemedVoucher>> Redeem(string id, [FromBody] RedeemVoucherRequest request)
  {
    var voucher = await _context.Vouchers.FindAsync(id);
    if (voucher == null)
      return NotFound(new { message = "Không tìm thấy voucher" });

    if (!voucher.Active)
      return BadRequest(new { message = "Voucher hiện đang tắt" });

    var redeemed = new RedeemedVoucher
    {
      Id = $"rdm-{Guid.NewGuid():N}"[..18],
      VoucherId = voucher.Id,
      UserId = User.FindFirst("sub")?.Value,
      CustomerName = request.CustomerName.Trim(),
      Code = voucher.Code,
      Title = voucher.Title,
      TicksUsed = Math.Max(1, voucher.RequiredTicks),
      RedeemedAt = DateTime.Now.ToString("yyyy-MM-dd")
    };

    _context.RedeemedVouchers.Add(redeemed);
    await _context.SaveChangesAsync();
    return Ok(redeemed);
  }
}

public sealed class RedeemVoucherRequest
{
  public string CustomerName { get; set; } = string.Empty;
}
