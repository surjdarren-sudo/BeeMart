using System.Security.Claims;
using Asp.Versioning;
using BeeMart.Api.Dtos;
using BeeMart.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BeeMart.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public class TransactionsController : ControllerBase
{
    private readonly AppDbContext _context;

    public TransactionsController(AppDbContext context)
    {
        _context = context;
    }

    private string GetCurrentUserId() =>
        User.FindFirstValue("IdUser")
        ?? throw new InvalidOperationException("Token tidak memiliki IdUser.");

    private string GetCurrentRole() =>
        User.FindFirstValue(ClaimTypes.Role) ?? Roles.Cashier;

    
    private async Task<string> GenerateNextInvoiceAsync(string idUser, DateTime date)
    {
        string prefix = $"{idUser.PadLeft(5, '0')}{date:ddMMyy}";

        var lastInvoice = await _context.TrTransactions
            .Where(t => t.InvoiceNo.StartsWith(prefix))
            .OrderByDescending(t => t.InvoiceNo)
            .Select(t => t.InvoiceNo)
            .FirstOrDefaultAsync();

        int nextNumber = 1;
        if (!string.IsNullOrEmpty(lastInvoice) && lastInvoice.Length >= 14 &&
            int.TryParse(lastInvoice.Substring(11, 3), out int lastNum))
        {
            nextNumber = lastNum + 1;
        }

        return $"{prefix}{nextNumber:D3}";
    }

    [HttpGet("next-invoice")]
    public async Task<IActionResult> GetNextInvoice()
    {
        string invoiceNo = await GenerateNextInvoiceAsync(GetCurrentUserId(), DateTime.Now);
        return Ok(new { invoiceNo });
    }

    [HttpGet("payment-methods")]
    public async Task<ActionResult<IEnumerable<PaymentMethodDto>>> GetPaymentMethods()
    {
        var methods = await _context.LtPaymentMethods
            .Where(m => m.Stsrc)
            .OrderBy(m => m.IdPaymentMethod)
            .Select(m => new PaymentMethodDto
            {
                IdPaymentMethod = m.IdPaymentMethod,
                MethodName = m.MethodName
            })
            .ToListAsync();

        return Ok(methods);
    }

    [HttpPost]
    public async Task<IActionResult> CreateTransaction([FromBody] CreateTransactionRequest req)
    {
        if (req.Items == null || !req.Items.Any())
            return BadRequest(new { message = "Daftar belanjaan tidak boleh kosong." });

        if (req.Items.Any(i => string.IsNullOrWhiteSpace(i.IdProduct) || i.Qty < 1))
            return BadRequest(new { message = "Qty minimal 1." });

        bool paymentOk = await _context.LtPaymentMethods
            .AnyAsync(m => m.IdPaymentMethod == req.IdPaymentMethod && m.Stsrc);
        if (!paymentOk)
            return BadRequest(new { message = "Metode pembayaran tidak valid." });

      
        var lines = req.Items
            .GroupBy(i => i.IdProduct)
            .Select(g => new { IdProduct = g.Key, Qty = g.Sum(x => x.Qty) })
            .ToList();

        var ids = lines.Select(l => l.IdProduct).ToList();
        var products = await _context.MsProducts
            .Where(p => ids.Contains(p.IdProduct) && p.Stsrc)
            .ToDictionaryAsync(p => p.IdProduct);

        string idUser = GetCurrentUserId();
        DateTime now = DateTime.Now;

        using var dbTx = await _context.Database.BeginTransactionAsync();

        string invoiceNo = await GenerateNextInvoiceAsync(idUser, now);

        var transaction = new TrTransaction
        {
            IdTransaction = Guid.NewGuid().ToString(),
            InvoiceNo = invoiceNo,
            TransactionDate = now,
            IdUser = idUser,
            IdPaymentMethod = req.IdPaymentMethod,
            TotalPrice = 0,
            Stsrc = true,
            Datein = now,
            Userin = idUser
        };

        decimal grandTotal = 0;

        foreach (var line in lines)
        {
            if (!products.TryGetValue(line.IdProduct, out var product))
                return BadRequest(new { message = "Barang tidak ditemukan di database." });

            if (line.Qty > product.Stock)
                return BadRequest(new { message = "Jumlah barang yang dimasukkan melebihi sisa stok." });

            decimal subTotal = line.Qty * product.Price * (1m - product.Discount / 100m);

            product.Stock -= line.Qty;
            product.Dateup = now;
            product.Userup = idUser;

            _context.TrTransactionDetails.Add(new TrTransactionDetail
            {
                IdTransactionDetail = Guid.NewGuid().ToString(),
                IdTransaction = transaction.IdTransaction,
                IdProduct = product.IdProduct,
                Qty = line.Qty,
                Price = product.Price,
                Discount = product.Discount,
                SubTotal = subTotal,
                Stsrc = true,
                Datein = now,
                Userin = idUser
            });

            grandTotal += subTotal;
        }

        transaction.TotalPrice = grandTotal;
        _context.TrTransactions.Add(transaction);

        await _context.SaveChangesAsync();
        await dbTx.CommitAsync();

        string nextInvoiceNo = await GenerateNextInvoiceAsync(idUser, DateTime.Now);
        return Ok(new
        {
            message = "Transaksi berhasil disimpan!",
            invoiceNo = transaction.InvoiceNo,
            nextInvoiceNo
        });
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetHistory([FromQuery] DateTime? date, [FromQuery] int page = 1)
    {
        if (date == null)
            return BadRequest(new { message = "Silakan pilih tanggal transaksi terlebih dahulu." });

        const int pageSize = 20;
        if (page < 1) page = 1;

        string idUser = GetCurrentUserId();
        string role = GetCurrentRole();

        DateTime startDate = date.Value.Date;
        DateTime endDate = startDate.AddDays(1);

        var query = _context.TrTransactions
            .Where(t => t.Stsrc && t.TransactionDate >= startDate && t.TransactionDate < endDate);

        if (!string.Equals(role, Roles.Admin, StringComparison.OrdinalIgnoreCase))
            query = query.Where(t => t.IdUser == idUser);

        int totalItems = await query.CountAsync();
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)pageSize));

        var items = await query
            .OrderBy(t => t.TransactionDate)
            .ThenBy(t => t.IdTransaction)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TransactionHistoryDto
            {
                InvoiceNo = t.InvoiceNo,
                TransactionDate = t.TransactionDate,
                CashierName = t.IdUserNavigation.FullName,
                TotalItems = t.TrTransactionDetails.Sum(d => d.Qty),
                PaymentMethod = t.IdPaymentMethodNavigation.MethodName,
                TotalPrice = t.TotalPrice
            })
            .ToListAsync();

        return Ok(new { page, pageSize, totalItems, totalPages, items });
    }
}