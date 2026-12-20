using System.Diagnostics;
using System.Text.Json;
using LiteOrm.Common;
using LiteOrm.Demo.Infrastructure;
using LiteOrm.Demo.Models;
using LiteOrm.Demo.Services;
using LiteOrm.Mcp;
using static LiteOrm.Common.Expr;

namespace LiteOrm.Demo.Endpoints;

public sealed class RpcProxyRequest
{
    public JsonElement Payload { get; set; }
    public bool Anonymous { get; set; }
}

public sealed class PolicyChangeRequest
{
    public string? Mode { get; set; }
}

public static class McpEndpoints
{
    public static IEndpointRouteBuilder MapMcpEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/mcp");

        group.MapGet("/status", (HttpContext context, IConfiguration configuration, McpPolicyState policy, LiteOrmMcpOptions options) =>
        {
            var mcp = configuration.GetSection("Mcp");
            var enabled = mcp.GetValue("Enabled", true);
            var path = "/" + (mcp["Path"] ?? "/mcp").TrimStart('/');
            var auth = mcp.GetSection("Auth");
            var authEnabled = auth.GetValue("Enabled", true);
            var apiKeyHeader = auth["ApiKeyHeader"] ?? "X-Api-Key";
            var apiKey = auth["ApiKey"];
            var baseUrl = $"{context.Request.Scheme}://{context.Request.Host}";

            return Results.Ok(new
            {
                enabled,
                path,
                serverName = options.ServerName,
                serverVersion = options.ServerVersion,
                littleOrmVersion = typeof(LiteOrmMcpOptions).Assembly.GetName().Version?.ToString(3) ?? "8.2.8",
                endpoint = baseUrl + path,
                remoteInvokeEndpoint = baseUrl + "/api/remote/invoke",
                signInEndpoint = baseUrl + "/api/remote/signin",
                auth = new
                {
                    enabled = authEnabled,
                    header = apiKeyHeader,
                    apiKey = authEnabled ? apiKey : null,
                    ticketLifetimeMinutes = auth.GetValue("TicketLifetimeMinutes", 120)
                },
                policy = policy.Describe(),
                limits = new
                {
                    maxRows = options.MaxRows,
                    maxSelectItems = options.MaxSelectItems,
                    maxOutputCharacters = options.MaxOutputCharacters
                },
                customizations = new
                {
                    tools = options.Tools.Select(t => t.Name).ToArray(),
                    resources = options.Resources.Select(r => r.Uri).ToArray()
                }
            });
        });

        group.MapPut("/policy", (PolicyChangeRequest request, McpPolicyState policy) =>
        {
            if (string.IsNullOrWhiteSpace(request.Mode) ||
                !Enum.TryParse<McpPolicyMode>(request.Mode.Trim(), true, out var mode) ||
                !Enum.IsDefined(mode))
            {
                return Results.BadRequest(new
                {
                    error = "无效策略，可选：ReadOnly、ReadWrite、Full。"
                });
            }

            policy.SetMode(mode);
            return Results.Ok(policy.Describe());
        });

        group.MapGet("/catalog", async (HttpContext context, McpProxy proxy, CancellationToken ct) =>
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var (session, error, initResult) = await proxy.InitializeAsync(context, true, ct);
                if (session is null)
                {
                    return Results.Ok(new
                    {
                        error = $"MCP 握手失败（HTTP {error?.StatusCode}）",
                        statusCode = error?.StatusCode,
                        rawBody = error?.RawBody,
                        json = error?.Json
                    });
                }

                var tools = await proxy.CallRpcAsync(context, "tools/list", new { }, 2, session, ct);
                var resources = await proxy.CallRpcAsync(context, "resources/list", new { }, 3, session, ct);
                var templates = await proxy.CallRpcAsync(context, "resources/templates/list", new { }, 4, session, ct);
                sw.Stop();

                return Results.Ok(new
                {
                    initialize = initResult,
                    tools,
                    resources,
                    templates,
                    elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2)
                });
            }
            catch (Exception ex)
            {
                return Results.Ok(new { error = ex.Message });
            }
        });

        group.MapPost("/rpc", async (RpcProxyRequest request, HttpContext context, McpProxy proxy, CancellationToken ct) =>
        {
            if (request.Payload.ValueKind != JsonValueKind.Object)
            {
                return Results.BadRequest(new { error = "payload 必须是 JSON-RPC 对象。" });
            }

            var payload = request.Payload;
            var method = payload.TryGetProperty("method", out var methodElement) && methodElement.ValueKind == JsonValueKind.String
                ? methodElement.GetString()
                : null;
            var sw = Stopwatch.StartNew();
            object? handshake = null;
            McpProxyResponse response;

            if (string.Equals(method, "initialize", StringComparison.Ordinal))
            {
                response = await proxy.SendRawAsync(context, payload, !request.Anonymous, null, ct);
            }
            else
            {
                var (session, error, initResult) = await proxy.InitializeAsync(context, !request.Anonymous, ct);
                if (session is null)
                {
                    response = error!;
                }
                else
                {
                    handshake = new
                    {
                        protocolVersion = session.ProtocolVersion,
                        sessionId = session.SessionId,
                        initializeResult = initResult
                    };
                    response = await proxy.SendRawAsync(context, payload, !request.Anonymous, session, ct);
                }
            }

            sw.Stop();
            return Results.Ok(new
            {
                statusCode = response.StatusCode,
                contentType = response.ContentType,
                elapsedMs = response.ElapsedMs,
                totalElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                requestJson = payload.GetRawText(),
                rawBody = response.RawBody,
                json = response.Json,
                authSent = response.AuthSent,
                isSse = response.IsSse,
                handshake
            });
        });

        group.MapGet("/examples", async (IDemoOrderService orders, IConfiguration configuration, CancellationToken ct) =>
        {
            var orderList = await orders.SearchAsync(
                From(typeof(OrderView))
                    .Where(Prop(nameof(Order.Id)) > 0)
                    .OrderBy(Prop(nameof(Order.OrderNo)).Asc())
                    .Section(0, 100),
                cancellationToken: ct);
            var pending = orderList.FirstOrDefault(o => o.Status == OrderStatus.Pending) ?? orderList.FirstOrDefault();
            var paid = orderList.FirstOrDefault(o => o.Status == OrderStatus.Paid) ?? orderList.FirstOrDefault();
            var last = orderList.LastOrDefault();
            var year = DateTime.Now.Year;
            var nowIso = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
            var currentMonth = DateTime.Now.ToString("yyyyMM");
            var pendingId = pending?.Id ?? 1;
            var pendingOrderNo = pending?.OrderNo ?? $"ORD-{year}-001";
            var lastId = last?.Id ?? 24;

            var filterJson = """{"&":[{"==":[{"#":"Status"},{"@":0}]},{"contains":[{"#":"CustomerName"},{"@":"Contoso"}]}]}""";
            var filterElement = ParseJson(filterJson);
            var statusFilter = ParseJson("""{"==":[{"#":"Status"},{"@":0}]}""");

            var update = new UpdateExpr(From(typeof(Order)), Prop(nameof(Order.OrderNo)) == pendingOrderNo)
                .Set(
                    (nameof(Order.Note), Const("bulk-updated via MCP")),
                    (nameof(Order.UpdatedTime), Const(DateTime.Now)));

            var examples = new Dictionary<string, object?>
            {
                ["liteorm_list_entities"] = new { keyword = "Order" },
                ["liteorm_describe_entity"] = new { entity = "Order" },
                ["liteorm_describe_entity_relations"] = new { entity = "Order" },
                ["liteorm_list_services"] = new { },
                ["liteorm_describe_service"] = new { service = "IDemoBusinessService" },
                ["liteorm_validate_expr"] = new { entity = "Order", mode = "query", expr = filterElement },
                ["liteorm_query"] = new
                {
                    entity = "Order",
                    filter = filterElement,
                    orderBy = "TotalAmount:desc",
                    skip = 0,
                    take = 5,
                    includeTotal = true
                },
                ["liteorm_query_dynamic"] = new
                {
                    entity = "Order",
                    selectExpr = ExprElement(DemoLabService.BuildOrderStatusProjection()),
                    includeTotal = true
                },
                ["liteorm_count"] = new { entity = "Order", filter = statusFilter },
                ["liteorm_get"] = new { entity = "Order", id = pendingId },
                ["liteorm_insert"] = new
                {
                    entity = "Order",
                    data = new Dictionary<string, object?>
                    {
                        ["orderNo"] = $"ORD-MCP-{DateTime.Now:HHmmss}-{Random.Shared.Next(100, 999)}",
                        ["customerName"] = "Contoso",
                        ["productName"] = "Laptop",
                        ["quantity"] = 1,
                        ["unitPrice"] = 100m,
                        ["totalAmount"] = 100m,
                        ["status"] = 0,
                        ["note"] = "inserted via MCP liteorm_insert",
                        ["createdTime"] = nowIso,
                        ["updatedTime"] = nowIso,
                        ["createdByUserId"] = 2
                    }
                },
                ["liteorm_update"] = new
                {
                    entity = "Order",
                    data = new Dictionary<string, object?>
                    {
                        ["id"] = pendingId,
                        ["note"] = "updated via MCP liteorm_update"
                    }
                },
                ["liteorm_delete"] = new { entity = "Order", id = lastId },
                ["liteorm_update_where"] = new
                {
                    entity = "Order",
                    updateExpr = ExprElement(update)
                },
                ["liteorm_service_invoke"] = new
                {
                    service = "IDemoBusinessService",
                    method = "GetOrderPulseAsync",
                    arguments = new { customer = "Contoso" }
                },
                ["demo_order_pulse"] = new { customer = "Contoso" }
            };

            var servicePresets = new object[]
            {
                new
                {
                    label = "订单看板（只读）",
                    service = "IDemoBusinessService",
                    method = "GetOrderPulseAsync",
                    arguments = new { customer = "Contoso" }
                },
                new
                {
                    label = "分表销售汇总（只读）",
                    service = "IDemoBusinessService",
                    method = "GetProductSalesAsync",
                    arguments = new { month = currentMonth }
                },
                new
                {
                    label = "事务创建订单（写入）",
                    service = "IDemoBusinessService",
                    method = "CreateOrderAsync",
                    arguments = new
                    {
                        customerName = "Contoso",
                        productName = "Monitor",
                        quantity = 2,
                        unitPrice = 1299m,
                        note = "created via liteorm_service_invoke"
                    }
                },
                new
                {
                    label = "推进订单状态（写入）",
                    service = "IDemoBusinessService",
                    method = "AdvanceOrderAsync",
                    arguments = new { orderNo = pendingOrderNo, targetStatus = "Paid" }
                },
                new
                {
                    label = "事务回滚演示（写入后抛错）",
                    service = "IDemoBusinessService",
                    method = "RegisterUserWithInitialSaleAsync",
                    arguments = new
                    {
                        user = new
                        {
                            userName = $"McpTxn_{DateTime.Now:HHmmss}",
                            age = 30,
                            deptId = 2
                        },
                        firstSale = new
                        {
                            productId = 101,
                            productName = "笔记本电脑",
                            amount = 5999
                        },
                        failAfterInsert = true
                    }
                }
            };

            var resourceSamples = new object[]
            {
                new { uri = "liteorm://expr-format", label = "Expr 极简 JSON 格式说明（内置）" },
                new { uri = "liteorm://entities", label = "实体目录（内置）" },
                new { uri = "liteorm://entities/Order", label = "Order 实体结构（内置，含索引与关联）" },
                new { uri = "liteorm://relations/Order", label = "Order 正反向关联关系（8.2.8 新增）" },
                new { uri = "liteorm://services", label = "服务目录（内置）" },
                new { uri = "liteorm://services/IDemoBusinessService", label = "业务服务方法签名（内置）" },
                new { uri = $"demo://orders/{pendingOrderNo}", label = "订单详情（自定义模板资源）" }
            };

            return Results.Ok(new
            {
                examples,
                servicePresets,
                resourceSamples,
                context = new
                {
                    year,
                    currentMonth,
                    pendingOrderNo,
                    pendingOrderId = pendingId,
                    paidOrderNo = paid?.OrderNo,
                    lastOrderId = lastId
                }
            });
        });

        return endpoints;
    }

    private static JsonElement ParseJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static JsonElement ExprElement(Expr expr)
    {
        var json = JsonSerializer.Serialize<Expr>(expr);
        return ParseJson(json);
    }
}

