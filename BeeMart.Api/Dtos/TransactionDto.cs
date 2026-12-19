namespace BeeMart.Api.Dtos;

public class PaymentMethodDto
{
    public int IdPaymentMethod { get; set; }
    public string MethodName { get; set; } = string.Empty;
}

public class TransactionItemRequest
{
    public string IdProduct { get; set; } = string.Empty;
    public int Qty { get; set; }
}

public class CreateTransactionRequest
{
    public int IdPaymentMethod { get; set; }
    public List<TransactionItemRequest> Items { get; set; } = new();
}

public class TransactionHistoryDto
{
    public string InvoiceNo { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public string CashierName { get; set; } = string.Empty;
    public int TotalItems { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public decimal TotalPrice { get; set; }
}