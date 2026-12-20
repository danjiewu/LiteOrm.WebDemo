using System.ComponentModel;
using Autofac.Extras.DynamicProxy;
using LiteOrm.Common;
using LiteOrm.Demo.Models;
using LiteOrm.DependencyInjection;
using LiteOrm.Service;
using static LiteOrm.Common.Expr;

namespace LiteOrm.Demo.Services;

[Service]
[ServicePermission(true)]
[Description("演示业务服务：提供订单看板、事务下单、状态流转与分表销售汇总，可直接通过 MCP 工具 liteorm_service_invoke 调用。")]
public interface IDemoBusinessService
{
    [Description("查询订单看板：按状态统计订单数量与金额，并返回客户排行；可按客户名称模糊过滤。")]
    Task<OrderPulse> GetOrderPulseAsync(
        [Description("客户名称关键字，可选")] string? customer = null,
        CancellationToken cancellationToken = default);

    [Description("按订单号查询订单视图，返回创建人用户名与所属部门名称。")]
    Task<OrderView?> GetOrderByNoAsync(
        [Description("订单号，例如 ORD-2026-001")] string orderNo,
        CancellationToken cancellationToken = default);

    [Transaction]
    [Description("事务创建订单并写入审计记录，返回带自增主键的订单；数量或单价非法时抛出异常并回滚。")]
    Task<Order> CreateOrderAsync(
        [Description("客户名称")] string customerName,
        [Description("产品名称")] string productName,
        [Description("购买数量，必须大于 0")] int quantity,
        [Description("单价，必须大于 0")] decimal unitPrice,
        [Description("订单备注，可选")] string? note = null,
        CancellationToken cancellationToken = default);

    [Description("推进订单状态：Pending → Paid → Shipped → Completed，Paid/Pending 可转为 Cancelled。")]
    Task<OrderView?> AdvanceOrderAsync(
        [Description("订单号，例如 ORD-2026-001")] string orderNo,
        [Description("目标状态：Paid、Shipped、Completed 或 Cancelled")] string targetStatus,
        CancellationToken cancellationToken = default);

    [Description("按产品汇总指定月份分表的销售额与订单数，月份格式 yyyyMM，省略则取当前月。")]
    Task<List<ProductSalesSummary>> GetProductSalesAsync(
        [Description("分表月份 yyyyMM，例如 202612；省略则使用当前月")] string? month = null,
        CancellationToken cancellationToken = default);

    [Transaction]
    [Description("事务注册用户并写入首笔销售记录（按月自动分表）；failAfterInsert=true 时在两次写入后抛出异常，用于验证回滚。")]
    Task<bool> RegisterUserWithInitialSaleAsync(
        [Description("要注册的用户")] User user,
        [Description("首笔销售记录")] SalesRecord firstSale,
        [Description("是否在写入后模拟异常以演示事务回滚")] bool failAfterInsert = false,
        CancellationToken cancellationToken = default);
}

[AutoRegister(Lifetime = Lifetime.Scoped)]
[Intercept(typeof(ServiceInvokeInterceptor))]
public class BusinessService(
    IUserService userService,
    IDemoOrderService orderService,
    IOrderAuditService auditService,
    ISalesService salesService) : IDemoBusinessService
{
    public async Task<OrderPulse> GetOrderPulseAsync(string? customer = null, CancellationToken cancellationToken = default)
    {
        var orders = await orderService.SearchAsync(From(typeof(OrderView)).Where(Prop(nameof(Order.Id)) > 0), cancellationToken: cancellationToken);
        if (!string.IsNullOrWhiteSpace(customer))
        {
            orders = orders.Where(o => o.CustomerName.Contains(customer.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var statusNames = Enum.GetValues<OrderStatus>()
            .ToDictionary(s => (int)s, s => s.ToString());

        return new OrderPulse
        {
            TotalOrders = orders.Count,
            TotalAmount = orders.Sum(o => o.TotalAmount),
            Statuses = orders
                .GroupBy(o => o.Status)
                .OrderBy(g => (int)g.Key)
                .Select(g => new StatusPulse
                {
                    Status = statusNames[(int)g.Key],
                    StatusValue = (int)g.Key,
                    Count = g.Count(),
                    Amount = g.Sum(o => o.TotalAmount)
                })
                .ToList(),
            TopCustomers = orders
                .GroupBy(o => o.CustomerName)
                .OrderByDescending(g => g.Sum(o => o.TotalAmount))
                .Take(5)
                .Select(g => new CustomerPulse
                {
                    CustomerName = g.Key,
                    Count = g.Count(),
                    Amount = g.Sum(o => o.TotalAmount)
                })
                .ToList(),
            GeneratedAt = DateTime.Now
        };
    }

    public async Task<OrderView?> GetOrderByNoAsync(string orderNo, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderNo))
        {
            throw new ArgumentException("订单号不能为空。", nameof(orderNo));
        }

        return await orderService.SearchOneAsync(
            Prop(nameof(Order.OrderNo)) == orderNo.Trim(),
            cancellationToken: cancellationToken);
    }

    public async Task<Order> CreateOrderAsync(
        string customerName,
        string productName,
        int quantity,
        decimal unitPrice,
        string? note = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(customerName)) throw new ArgumentException("客户名称不能为空。", nameof(customerName));
        if (string.IsNullOrWhiteSpace(productName)) throw new ArgumentException("产品名称不能为空。", nameof(productName));
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity), "购买数量必须大于 0。");
        if (unitPrice <= 0) throw new ArgumentOutOfRangeException(nameof(unitPrice), "单价必须大于 0。");

        var now = DateTime.Now;
        var order = new Order
        {
            OrderNo = await GenerateOrderNoAsync(cancellationToken),
            CustomerName = customerName.Trim(),
            ProductName = productName.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            TotalAmount = quantity * unitPrice,
            Status = OrderStatus.Pending,
            Note = string.IsNullOrWhiteSpace(note) ? "created via LiteOrm.Demo" : note.Trim(),
            CreatedTime = now,
            UpdatedTime = now,
            CreatedByUserId = 2
        };

        if (!await orderService.InsertAsync(order, cancellationToken))
        {
            throw new InvalidOperationException("创建订单失败。");
        }

        await auditService.InsertAsync(new OrderAudit
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            Action = "Created",
            Detail = $"创建订单：{order.CustomerName} / {order.ProductName} × {order.Quantity}",
            CreatedTime = now
        }, cancellationToken);

        return order;
    }

    public async Task<OrderView?> AdvanceOrderAsync(string orderNo, string targetStatus, CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<OrderStatus>(targetStatus?.Trim(), true, out var next))
        {
            throw new ArgumentException("目标状态必须是 Pending、Paid、Shipped、Completed 或 Cancelled。", nameof(targetStatus));
        }

        var order = await GetOrderByNoAsync(orderNo, cancellationToken)
            ?? throw new InvalidOperationException($"订单 {orderNo} 不存在。");

        if (!CanAdvance(order.Status, next))
        {
            throw new InvalidOperationException($"订单状态不能从 {order.Status} 变更为 {next}。");
        }

        var previous = order.Status;
        order.Status = next;
        order.UpdatedTime = DateTime.Now;
        if (!await orderService.UpdateAsync(order, cancellationToken))
        {
            throw new InvalidOperationException("更新订单状态失败。");
        }

        await auditService.InsertAsync(new OrderAudit
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            Action = "StatusChanged",
            Detail = $"{previous} → {next}",
            CreatedTime = order.UpdatedTime
        }, cancellationToken);

        return await GetOrderByNoAsync(orderNo, cancellationToken);
    }

    public async Task<List<ProductSalesSummary>> GetProductSalesAsync(string? month = null, CancellationToken cancellationToken = default)
    {
        month = string.IsNullOrWhiteSpace(month) ? DateTime.Now.ToString("yyyyMM") : month.Trim();
        if (month.Length != 6 || !month.All(char.IsDigit))
        {
            throw new ArgumentException("月份格式必须为 yyyyMM。", nameof(month));
        }

        // 分表查询：使用 Expr.From(实体, 分表参数) + tableArgs 双重指定，关联视图自动带出销售员与部门
        var query = From(typeof(SalesRecordView), month)
            .Where(Prop(nameof(SalesRecord.Amount)) > 0)
            .OrderBy(Prop(nameof(SalesRecord.SaleTime)).Asc());
        var rows = await salesService.SearchAsync(query, [month], cancellationToken);

        return rows
            .GroupBy(r => r.ProductName)
            .OrderByDescending(g => g.Sum(r => r.Amount))
            .Select(g => new ProductSalesSummary
            {
                Month = month,
                ProductName = g.Key,
                OrderCount = g.Count(),
                SalesAmount = g.Sum(r => r.Amount)
            })
            .ToList();
    }

    public async Task<bool> RegisterUserWithInitialSaleAsync(
        User user,
        SalesRecord firstSale,
        bool failAfterInsert = false,
        CancellationToken cancellationToken = default)
    {
        user.CreateTime = DateTime.Now;
        await userService.InsertAsync(user, cancellationToken);

        firstSale.SalesUserId = user.Id;
        firstSale.SaleTime = DateTime.Now;
        await salesService.InsertAsync(firstSale, cancellationToken);

        if (failAfterInsert)
        {
            throw new InvalidOperationException("模拟业务异常：用户与销售记录写入后抛出异常，事务应整体回滚。");
        }

        return true;
    }

    private async Task<string> GenerateOrderNoAsync(CancellationToken cancellationToken)
    {
        var year = DateTime.Now.Year;
        var count = await orderService.CountAsync(cancellationToken: cancellationToken);
        for (var i = count + 1; i < count + 1000; i++)
        {
            var candidate = $"ORD-{year}-{i:000}";
            var exists = await orderService.CountAsync(Prop(nameof(Order.OrderNo)) == candidate, cancellationToken: cancellationToken);
            if (exists == 0)
            {
                return candidate;
            }
        }

        return $"ORD-{year}-{Guid.NewGuid():N}"[..16];
    }

    private static bool CanAdvance(OrderStatus current, OrderStatus next)
    {
        if (current == next) return false;
        return current switch
        {
            OrderStatus.Pending => next is OrderStatus.Paid or OrderStatus.Cancelled,
            OrderStatus.Paid => next is OrderStatus.Shipped or OrderStatus.Cancelled,
            OrderStatus.Shipped => next is OrderStatus.Completed,
            _ => false
        };
    }
}

