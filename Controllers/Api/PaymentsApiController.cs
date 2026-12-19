using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoHuyenWeb.Data;
using PhoHuyenWeb.Models;
using PhoHuyenWeb.Services;

namespace PhoHuyenWeb.Controllers.Api;

[ApiController]
[Route("api/payments/momo")]
public sealed class PaymentsApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly MoMoPaymentService _momo;

    public PaymentsApiController(
        ApplicationDbContext context,
        MoMoPaymentService momo)
    {
        _context = context;
        _momo = momo;
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create([FromBody] CreateMoMoPaymentRequest request)
    {
        if (request.OrderIds is null || request.OrderIds.Count == 0)
            return BadRequest(new { message = "Thiếu mã đơn hàng để thanh toán MoMo." });

        var orders = await _context.Orders
            .Where(o => request.OrderIds.Contains(o.Id))
            .ToListAsync();

        if (orders.Count == 0)
            return NotFound(new { message = "Không tìm thấy đơn hàng." });

        var amount = (long)Math.Round(orders.Sum(o => o.TotalPrice));
        if (amount < 1000)
            return BadRequest(new { message = "Số tiền thanh toán MoMo tối thiểu 1.000₫." });

        var orderInfo = orders.Count == 1
            ? $"Thanh toan don {orders[0].Id} - {orders[0].FoodName}"
            : $"Thanh toan {orders.Count} don com Pho Huyen";

        var result = await _momo.CreatePaymentAsync(
            orders.Select(o => o.Id).ToList(),
            amount,
            orderInfo);

        if (!result.Success || string.IsNullOrWhiteSpace(result.PayUrl))
        {
            return BadRequest(new
            {
                message = result.Message ?? "Không thể tạo liên kết thanh toán MoMo.",
                resultCode = result.ResultCode
            });
        }

        return Ok(new
        {
            payUrl = result.PayUrl,
            momoOrderId = result.MoMoOrderId,
            requestId = result.RequestId,
            mode = result.Mode
        });
    }

    [HttpPost("ipn")]
    public async Task<IActionResult> Ipn([FromBody] MoMoCallbackRequest callback)
    {
        var validSig = _momo.VerifyCallbackSignature(
            callback.PartnerCode,
            callback.OrderId,
            callback.RequestId,
            callback.Amount,
            callback.OrderInfo,
            callback.OrderType,
            callback.TransId,
            callback.ResultCode,
            callback.Message,
            callback.PayType,
            callback.ResponseTime,
            callback.ExtraData,
            callback.Signature);

        if (!validSig)
            return BadRequest(new { message = "Chữ ký MoMo không hợp lệ." });

        if (callback.ResultCode == 0)
        {
            await MarkOrdersPaidAndPreparingAsync(callback.OrderId, callback.ExtraData);
        }

        return NoContent();
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify([FromBody] MoMoCallbackRequest callback)
    {
        var validSig = _momo.VerifyCallbackSignature(
            callback.PartnerCode,
            callback.OrderId,
            callback.RequestId,
            callback.Amount,
            callback.OrderInfo,
            callback.OrderType,
            callback.TransId,
            callback.ResultCode,
            callback.Message,
            callback.PayType,
            callback.ResponseTime,
            callback.ExtraData,
            callback.Signature);

        if (!validSig)
            return BadRequest(new { success = false, message = "Chữ ký MoMo không hợp lệ." });

        if (callback.ResultCode != 0)
        {
            return Ok(new
            {
                success = false,
                message = string.IsNullOrWhiteSpace(callback.Message)
                    ? "Thanh toán MoMo chưa hoàn tất hoặc đã bị hủy."
                    : callback.Message
            });
        }

        var updated = await MarkOrdersPaidAndPreparingAsync(callback.OrderId, callback.ExtraData);
        return Ok(new
        {
            success = true,
            message = "Thanh toán MoMo thành công! Đơn hàng đã chuyển sang trạng thái Đang chuẩn bị.",
            orders = updated
        });
    }

    private async Task<List<Order>> MarkOrdersPaidAndPreparingAsync(string? orderId, string? extraData)
    {
        var ids = MoMoPaymentService.ExtractOrderIds(orderId, extraData);
        if (ids.Count == 0) return [];

        var orders = await _context.Orders
            .Where(o => ids.Contains(o.Id))
            .ToListAsync();

        var shortTime = DateTime.Now.ToString("HH:mm");
        foreach (var order in orders)
        {
            if (order.Status == "cancelled") continue;

            var justPaid = !order.IsPaid;
            order.IsPaid = true;
            if (order.Status is "placed" or "accepted")
            {
                order.Status = "preparing";
            }

            if (justPaid)
            {
                _context.Notifications.Add(new Notification
                {
                    Role = "seller",
                    Type = "momo_paid",
                    Title = $"Đơn {order.Id} đã thanh toán MoMo",
                    Message = $"{order.RecipientName} ({order.Floor}) đã thanh toán {order.FoodName}. Đơn chuyển sang Đang làm.",
                    Time = shortTime,
                    Read = false,
                    CreatedAt = DateTime.UtcNow
                });
                _context.Notifications.Add(new Notification
                {
                    Role = "customer",
                    Type = "momo_paid",
                    Title = $"Thanh toán MoMo thành công ({order.Id})",
                    Message = $"Đơn {order.FoodName} đã được thanh toán và chuyển sang trạng thái Đang chuẩn bị.",
                    Time = shortTime,
                    Read = false,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync();
        return orders;
    }
}

public sealed class CreateMoMoPaymentRequest
{
    public List<string> OrderIds { get; set; } = [];
}

public sealed class MoMoCallbackRequest
{
    public string? PartnerCode { get; set; }
    public string? OrderId { get; set; }
    public string? RequestId { get; set; }
    public long Amount { get; set; }
    public string? OrderInfo { get; set; }
    public string? OrderType { get; set; }
    public long TransId { get; set; }
    public int ResultCode { get; set; }
    public string? Message { get; set; }
    public string? PayType { get; set; }
    public long ResponseTime { get; set; }
    public string? ExtraData { get; set; }
    public string? Signature { get; set; }
}
