namespace LiteOrm.Demo.Models;

public sealed class OrderPulse
{
    public int TotalOrders { get; set; }
    public decimal TotalAmount { get; set; }
    public List<StatusPulse> Statuses { get; set; } = [];
    public List<CustomerPulse> TopCustomers { get; set; } = [];
    public DateTime GeneratedAt { get; set; }
}

public sealed class StatusPulse
{
    public string Status { get; set; } = string.Empty;
    public int StatusValue { get; set; }
    public int Count { get; set; }
    public decimal Amount { get; set; }
}

public sealed class CustomerPulse
{
    public string CustomerName { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Amount { get; set; }
}

public sealed class ProductSalesSummary
{
    public string Month { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public int SalesAmount { get; set; }
}

public sealed class CreateOrderRequest
{
    public string CustomerName { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public string? Note { get; set; }
}

public sealed class AdvanceOrderRequest
{
    public string TargetStatus { get; set; } = string.Empty;
}

public sealed class LabResult
{
    public bool Ok { get; set; } = true;
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? ExprJson { get; set; }
    public List<string> Sql { get; set; } = [];
    public object? Data { get; set; }
    public Dictionary<string, object?>? Meta { get; set; }
    public string? Error { get; set; }
}
