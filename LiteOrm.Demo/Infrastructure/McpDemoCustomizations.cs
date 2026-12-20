using System.Text.Json.Nodes;
using LiteOrm.Demo.Services;
using LiteOrm.Mcp;
using Microsoft.Extensions.DependencyInjection;

namespace LiteOrm.Demo.Infrastructure;

/// <summary>
/// LiteOrm 8.2.8 新增的 MCP 扩展点示例：自定义工具 + 自定义模板资源。
/// </summary>
public static class McpDemoCustomizations
{
    public static LiteOrmMcpOptions AddDemoCustomizations(this LiteOrmMcpOptions options)
    {
        options.AddTool(new LiteOrmMcpToolDefinition
        {
            Name = "demo_order_pulse",
            Description = "自定义 MCP 工具（8.2.8 扩展点）：调用宿主的 IDemoBusinessService，返回订单状态分布、总金额与客户排行；可用 customer 关键字过滤。",
            InputSchema = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["customer"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "客户名称关键字，可省略"
                    }
                }
            },
            Handler = async (ctx, ct) =>
            {
                var business = ctx.Services!.GetRequiredService<IDemoBusinessService>();
                return await business.GetOrderPulseAsync(ctx.Arguments.GetString("customer"), ct);
            }
        });

        options.AddResource(new LiteOrmMcpResourceDefinition
        {
            Uri = "demo://orders/{orderNo}",
            Name = "demo-order-detail",
            Title = "订单详情",
            Description = "自定义模板资源：按订单号返回订单及其关联的创建人、部门信息，处理器在独立 DI 作用域中解析业务服务。",
            MimeType = "application/json",
            Handler = async (ctx, ct) =>
            {
                var orderNo = ctx.Variables.TryGetValue("orderNo", out var value) ? Uri.UnescapeDataString(value) : string.Empty;
                var business = ctx.Services!.GetRequiredService<IDemoBusinessService>();
                var order = await business.GetOrderByNoAsync(orderNo, ct);
                return new
                {
                    found = order is not null,
                    orderNo,
                    order
                };
            }
        });

        return options;
    }
}
