using System.Data;
using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteOrm.Common;
using LiteOrm.Demo.Data;
using LiteOrm.Demo.Infrastructure;
using LiteOrm.Demo.Models;
using LiteOrm.Service;
using static LiteOrm.Common.Expr;

namespace LiteOrm.Demo.Services;

public sealed record LabInfo(string Key, string Title, string Tag, string Description);

public sealed class DemoLabService(
    IServiceProvider services,
    IUserService userService,
    IDepartmentService departmentService,
    ISalesService salesService,
    IDemoOrderService orderService,
    IOrderAuditService auditService,
    IDemoBusinessService businessService)
{
    public static readonly IReadOnlyList<LabInfo> Labs =
    [
        new("lambda", "Lambda / Expr / JSON", "表达式", "同一条查询用 Lambda 表达式与 Expr 模型分别构建，并验证极简 Expr JSON 往返等价。"),
        new("join", "关联视图与自动 JOIN", "关联", "通过 [ForeignType] / [ForeignColumn] 自动生成 JOIN，并演示 Lambda 多表连接投影。"),
        new("sharding", "IArged 按月分表", "分表", "Sales_{0} 按 yyyyMM 路由，一次查询当前月与上月两张物理分表。"),
        new("window", "窗口函数", "分析", "Expr.Func(\"SUM\", ...).Over(PARTITION BY ..., ORDER BY ...) 计算同产品累计销售额。"),
        new("dynamic-projection", "动态投影与聚合", "查询", "SelectExpr + GroupBy 聚合各状态订单数量与金额，同一表达式也用于 MCP liteorm_query_dynamic。"),
        new("update-expr", "UpdateExpr 批量更新", "更新", "以 UpdateExpr 批量刷新 Pending 订单备注与更新时间，返回受影响行数并回读验证。"),
        new("cte", "CTE 公共表表达式", "查询", "With(\"DeptStats\") 抽取聚合子查询，再在主查询中过滤排序，展示 DataViewDAO + DataTable。"),
        new("exists-related", "ExistsRelated 关联过滤", "关联", "基于 [ForeignType] 元数据自动推断 EXISTS 子查询，无需手写关联条件。"),
        new("date-format", "日期格式化下推", "方言", "Lambda 中 DateTime.ToString(\"yyyy-MM-dd\") 自动转换为当前数据库方言的日期函数。"),
        new("json-node", "JsonNode 列读写", "映射", "User.Info 以 JSON 文本存储，Lambda 索引访问自动翻译为 json_extract 过滤。"),
        new("transaction-commit", "声明式事务 · 提交", "事务", "[Transaction] 跨用户表与销售分表写入：插入用户与首笔销售记录并同时提交。"),
        new("transaction-rollback", "声明式事务 · 回滚", "事务", "[Transaction] 在两次写入后模拟业务异常，验证用户与分表销售记录整体回滚。")
    ];

    public async Task<object> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var orders = await orderService.SearchAsync(From(typeof(OrderView)).Where(Prop(nameof(Order.Id)) > 0), cancellationToken: cancellationToken);
        var userCount = await userService.CountAsync(cancellationToken: cancellationToken);
        var departmentCount = await departmentService.CountAsync(cancellationToken: cancellationToken);
        var auditCount = await auditService.CountAsync(cancellationToken: cancellationToken);
        var month = DateTime.Now.ToString("yyyyMM");
        var previousMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1).ToString("yyyyMM");
        var monthSales = await QuerySalesRowsAsync(month, 200, cancellationToken);
        var previousSalesCount = await salesService.CountAsync(
            From(typeof(SalesRecordView), previousMonth).Where(Prop(nameof(SalesRecord.Id)) > 0),
            [previousMonth],
            cancellationToken);

        return new
        {
            counts = new
            {
                orders = orders.Count,
                users = userCount,
                departments = departmentCount,
                audits = auditCount,
                salesCurrentMonth = monthSales.Count,
                salesPreviousMonth = previousSalesCount
            },
            revenue = orders.Sum(o => o.TotalAmount),
            statuses = orders
                .GroupBy(o => o.Status)
                .OrderBy(g => (int)g.Key)
                .Select(g => new { status = g.Key.ToString(), value = (int)g.Key, count = g.Count(), amount = g.Sum(o => o.TotalAmount) })
                .ToArray(),
            salesByProduct = monthSales
                .GroupBy(s => s.ProductName)
                .OrderByDescending(g => g.Sum(s => s.Amount))
                .Select(g => new { productName = g.Key, amount = g.Sum(s => s.Amount), count = g.Count() })
                .ToArray(),
            recentOrders = orders.OrderByDescending(o => o.CreatedTime).Take(6).Select(ToOrderRow).ToArray(),
            months = new[] { previousMonth, month }
        };
    }

    public async Task<LabResult> RunLabAsync(string key, CancellationToken cancellationToken)
    {
        var info = Labs.FirstOrDefault(l => l.Key == key);
        SqlTraceHelper.Reset();
        try
        {
            var result = key switch
            {
                "lambda" => await RunLambdaAsync(cancellationToken),
                "join" => await RunJoinAsync(cancellationToken),
                "sharding" => await RunShardingAsync(cancellationToken),
                "window" => await RunWindowAsync(cancellationToken),
                "dynamic-projection" => await RunDynamicProjectionAsync(cancellationToken),
                "update-expr" => await RunUpdateExprAsync(cancellationToken),
                "cte" => await RunCteAsync(cancellationToken),
                "exists-related" => await RunExistsRelatedAsync(cancellationToken),
                "date-format" => await RunDateFormatAsync(cancellationToken),
                "json-node" => await RunJsonNodeAsync(cancellationToken),
                "transaction-commit" => await RunTransactionAsync(false, cancellationToken),
                "transaction-rollback" => await RunTransactionAsync(true, cancellationToken),
                _ => new LabResult
                {
                    Ok = false,
                    Key = key,
                    Title = info?.Title ?? key,
                    Summary = info?.Description ?? string.Empty,
                    Error = $"未知的特性演示：{key}"
                }
            };
            result.Key = key;
            result.Title = info?.Title ?? key;
            result.Sql = SqlTraceHelper.GetLatestSql(12);
            return result;
        }
        catch (Exception ex)
        {
            return new LabResult
            {
                Ok = false,
                Key = key,
                Title = info?.Title ?? key,
                Summary = info?.Description ?? string.Empty,
                Error = ex.Message,
                Sql = SqlTraceHelper.GetLatestSql(12)
            };
        }
    }

    #region 特性实验室

    private async Task<LabResult> RunLambdaAsync(CancellationToken ct)
    {
        Expression<Func<UserView, bool>> where = u => u.Age >= 28;
        var lambdaRows = await userService.SearchAsync(where, cancellationToken: ct);

        LogicExpr condition = (Prop(nameof(User.Age)) >= 28) & (Prop(nameof(User.DeptId)) > 0);
        var exprJson = JsonSerializer.Serialize<Expr>(condition);
        var roundTrip = JsonSerializer.Deserialize<Expr>(exprJson);
        var equal = condition.Equals(roundTrip);

        var exprRows = await userService.SearchAsync(
            From(typeof(UserView))
                .Where(Prop(nameof(User.Age)) >= 28)
                .OrderBy(Prop(nameof(User.Age)).Desc())
                .Section(0, 8),
            cancellationToken: ct);

        var rows = exprRows.Select(u => new
        {
            u.Id,
            u.UserName,
            u.Age,
            u.DeptId,
            u.DeptName,
            u.ParentDeptName
        }).ToList();

        return new LabResult
        {
            Summary = $"Lambda 查询命中 {lambdaRows.Count} 条；Expr 模型命中前 {rows.Count} 条（显示最多 8 条）。极简 Expr JSON 往返等价：{(equal ? "通过" : "未通过")}。",
            Code = """
                Expression<Func<UserView, bool>> where = u => u.Age >= 28;
                var lambdaRows = await userService.SearchAsync(where);

                LogicExpr condition = (Prop("Age") >= 28) & (Prop("DeptId") > 0);
                var exprJson = JsonSerializer.Serialize<Expr>(condition);
                var roundTrip = JsonSerializer.Deserialize<Expr>(exprJson);

                var exprRows = await userService.SearchAsync(
                    From(typeof(UserView))
                        .Where(Prop("Age") >= 28)
                        .OrderBy(Prop("Age").Desc())
                        .Section(0, 8));
                """,
            ExprJson = exprJson,
            Data = rows,
            Meta = new Dictionary<string, object?>
            {
                ["lambdaCount"] = lambdaRows.Count,
                ["exprCount"] = exprRows.Count,
                ["roundTripEqual"] = equal,
                ["exprType"] = roundTrip?.GetType().Name
            }
        };
    }

    private async Task<LabResult> RunJoinAsync(CancellationToken ct)
    {
        // 1) 特性映射：OrderView 通过 [ForeignColumn] 自动 JOIN Users / Departments
        var paidOrders = await orderService.SearchAsync(
            From(typeof(OrderView))
                .Where(Prop(nameof(Order.Status)) == (int)OrderStatus.Paid)
                .OrderBy(Prop(nameof(Order.TotalAmount)).Desc())
                .Section(0, 6),
            cancellationToken: ct);

        // 2) 显式多表连接：JoinRelated 按外键元数据自动推断 ON 条件
        var userDao = services.GetRequiredService<ObjectViewDAO<User>>();
        var joinQuery = From<User>()
            .JoinRelated<Department>()
            .Where((u, d) => u.Age >= 30)
            .OrderBy((u, d) => u.Age)
            .Select((u, d) => new JoinUserDeptRow
            {
                UserName = u.UserName,
                Age = u.Age,
                DepartmentName = d.Name
            });
        var joinedRows = await userDao.SearchAs(joinQuery).GetResultAsync();

        return new LabResult
        {
            Summary = $"OrderView 自动带出创建人与部门（Paid 订单 {paidOrders.Count} 条）；JoinRelated<Department> 多表连接命中 {joinedRows.Count} 名 30 岁及以上用户。",
            Code = """
                // 1) 特性映射：视图实体通过 [TableJoin] + [ForeignColumn] 自动 JOIN
                var orders = await orderService.SearchAsync(
                    From(typeof(OrderView))
                        .Where(Prop("Status") == 1)
                        .OrderBy(Prop("TotalAmount").Desc())
                        .Section(0, 6));

                // 2) 显式连接：JoinRelated 依据 [ForeignType] 自动推断 ON 条件
                var query = From<User>()
                    .JoinRelated<Department>()
                    .Where((u, d) => u.Age >= 30)
                    .Select((u, d) => new JoinUserDeptRow
                    {
                        UserName = u.UserName,
                        Age = u.Age,
                        DepartmentName = d.Name
                    });
                var rows = await userDao.SearchAs(query).GetResultAsync();
                """,
            Data = new
            {
                orderView = paidOrders.Select(o => new
                {
                    o.OrderNo,
                    o.CustomerName,
                    o.TotalAmount,
                    Status = o.Status.ToString(),
                    o.CreatedByUserName,
                    o.DepartmentName
                }).ToList(),
                explicitJoin = joinedRows
            },
            Meta = new Dictionary<string, object?>
            {
                ["orderViewCount"] = paidOrders.Count,
                ["joinedUserCount"] = joinedRows.Count
            }
        };
    }

    private async Task<LabResult> RunShardingAsync(CancellationToken ct)
    {
        var currentMonth = DateTime.Now.ToString("yyyyMM");
        var previousMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1).ToString("yyyyMM");

        var currentRows = await salesService.SearchAsync(
            From(typeof(SalesRecordView), currentMonth)
                .Where(Prop(nameof(SalesRecord.Amount)) >= 500)
                .OrderBy(Prop(nameof(SalesRecord.Amount)).Desc())
                .Section(0, 6),
            [currentMonth], ct);
        var previousRows = await salesService.SearchAsync(
            From(typeof(SalesRecordView), previousMonth)
                .Where(Prop(nameof(SalesRecord.Amount)) >= 500)
                .OrderBy(Prop(nameof(SalesRecord.Amount)).Desc())
                .Section(0, 6),
            [previousMonth], ct);

        var rows = currentRows.Select(r => new ShardRow(currentMonth, r.ProductName, r.Amount, r.SaleTime, r.UserName, r.DepartmentName))
            .Concat(previousRows.Select(r => new ShardRow(previousMonth, r.ProductName, r.Amount, r.SaleTime, r.UserName, r.DepartmentName)))
            .ToList();

        return new LabResult
        {
            Summary = $"Sales_{currentMonth}（金额≥500）返回 {currentRows.Count} 条，Sales_{previousMonth} 返回 {previousRows.Count} 条；分表路由完全由 TableArgs 决定。",
            Code = """
                var month = DateTime.Now.ToString("yyyyMM");
                var lastMonth = DateTime.Today.AddMonths(-1).ToString("yyyyMM");

                var currentRows = await salesService.SearchAsync(
                    From(typeof(SalesRecordView), month)
                        .Where(Prop("Amount") >= 500)
                        .OrderBy(Prop("Amount").Desc())
                        .Section(0, 6),
                    [month]);

                var previousRows = await salesService.SearchAsync(
                    From(typeof(SalesRecordView), lastMonth)
                        .Where(Prop("Amount") >= 500)
                        .OrderBy(Prop("Amount").Desc())
                        .Section(0, 6),
                    [lastMonth]);
                """,
            Data = rows,
            Meta = new Dictionary<string, object?>
            {
                ["currentMonth"] = currentMonth,
                ["previousMonth"] = previousMonth,
                ["currentCount"] = currentRows.Count,
                ["previousCount"] = previousRows.Count
            }
        };
    }

    private async Task<LabResult> RunWindowAsync(CancellationToken ct)
    {
        var month = DateTime.Now.ToString("yyyyMM");
        var runningTotal = Func("SUM", Prop(nameof(SalesRecord.Amount)))
            .Over(
                [Prop(nameof(SalesRecord.ProductId))],
                [Prop(nameof(SalesRecord.SaleTime)).Asc()]);

        var selectExpr = From(typeof(SalesRecord), month)
            .OrderBy(Prop(nameof(SalesRecord.ProductId)).Asc())
            .Select(
                nameof(SalesRecord.Id),
                nameof(SalesRecord.ProductId),
                nameof(SalesRecord.ProductName),
                nameof(SalesRecord.Amount),
                nameof(SalesRecord.SaleTime))
            .SelectMore(new SelectItemExpr(runningTotal, nameof(SalesWindowView.RunningTotal)));

        var allRows = await salesService.SearchAsAsync<SalesWindowView>(selectExpr, [month], ct);
        var rows = allRows.Take(12).ToList();

        return new LabResult
        {
            Summary = $"在 Sales_{month} 上按 ProductId 分区、SaleTime 升序计算累计金额，返回前 {rows.Count} 行（每行附带 RunningTotal）。",
            Code = """
                var month = DateTime.Now.ToString("yyyyMM");
                var runningTotal = Func("SUM", Prop("Amount"))
                    .Over(
                        [Prop("ProductId")],
                        [Prop("SaleTime").Asc()]);

                var selectExpr = From(typeof(SalesRecord), month)
                    .OrderBy(Prop("ProductId").Asc())
                    .Select("Id", "ProductId", "ProductName", "Amount", "SaleTime")
                    .SelectMore(new SelectItemExpr(runningTotal, "RunningTotal"));

                var rows = (await salesService.SearchAsAsync<SalesWindowView>(selectExpr, [month]))
                    .Take(12)
                    .ToList();
                """,
            ExprJson = JsonSerializer.Serialize<Expr>(selectExpr),
            Data = rows,
            Meta = new Dictionary<string, object?>
            {
                ["month"] = month,
                ["rowCount"] = rows.Count
            }
        };
    }

    private async Task<LabResult> RunDynamicProjectionAsync(CancellationToken ct)
    {
        var selectExpr = BuildOrderStatusProjection();
        var rows = await orderService.SearchAsDictAsync(selectExpr, null, ct);
        var exprJson = JsonSerializer.Serialize<Expr>(selectExpr);

        return new LabResult
        {
            Summary = $"SelectExpr 按 Status 分组聚合，返回 {rows.Count} 行；相同表达式 JSON 可直接交给 MCP 工具 liteorm_query_dynamic 执行。",
            Code = """
                var selectExpr = From(typeof(Order))
                    .GroupBy(Prop("Status"))
                    .Select(
                        Prop("Status"),
                        Prop("Id").Count().As("OrderCount"),
                        Prop("TotalAmount").Sum().As("TotalAmount"))
                    .OrderBy(Prop("TotalAmount").Desc());

                var rows = await orderService.SearchAsDictAsync(selectExpr);
                """,
            ExprJson = exprJson,
            Data = rows,
            Meta = new Dictionary<string, object?>
            {
                ["rowCount"] = rows.Count,
                ["projectionType"] = "Dictionary<string, object?>"
            }
        };
    }

    private async Task<LabResult> RunUpdateExprAsync(CancellationToken ct)
    {
        var note = $"批量更新 {DateTime.Now:HH:mm:ss}";
        var update = new UpdateExpr(From(typeof(Order)), Lambda<Order>(o => o.Status == OrderStatus.Pending))
            .Set(
                (nameof(Order.Note), Const(note + " · 等待支付")),
                (nameof(Order.UpdatedTime), Const(DateTime.Now)));

        var affected = await orderService.UpdateAllAsync(update, cancellationToken: ct);
        var after = await orderService.SearchAsync(
            From(typeof(OrderView))
                .Where(Prop(nameof(Order.Status)) == (int)OrderStatus.Pending)
                .OrderBy(Prop(nameof(Order.OrderNo)).Asc())
                .Section(0, 6),
            cancellationToken: ct);

        return new LabResult
        {
            Summary = $"UpdateExpr 将 status=Pending 的订单批量刷新为同一备注与更新时间，受影响 {affected} 行；回读前 {after.Count} 条验证。",
            Code = """
                var update = new UpdateExpr(
                        From<Order>(),
                        Lambda<Order>(o => o.Status == OrderStatus.Pending))
                    .Set(
                        ("Note", Const("批量更新 · 等待支付")),
                        ("UpdatedTime", Const(DateTime.Now)));

                var affected = await orderService.UpdateAllAsync(update);
                """,
            ExprJson = JsonSerializer.Serialize<Expr>(update),
            Data = after.Select(o => new { o.OrderNo, Status = o.Status.ToString(), o.Note, o.UpdatedTime }).ToList(),
            Meta = new Dictionary<string, object?>
            {
                ["affected"] = affected
            }
        };
    }

    private async Task<LabResult> RunCteAsync(CancellationToken ct)
    {
        var userDao = services.GetRequiredService<DataViewDAO<User>>();

        var deptStats = From(typeof(User))
            .Where(Prop(nameof(User.Age)) >= 25)
            .GroupBy(Prop(nameof(User.DeptId)))
            .Select(
                Prop(nameof(User.DeptId)),
                Prop(nameof(User.Id)).Count().As("UserCount"),
                Prop(nameof(User.Age)).Avg().As("AvgAge"));

        var query = deptStats.With("DeptAdultStats")
            .Where(Prop("UserCount") >= 2)
            .OrderBy(Prop("UserCount").Desc())
            .Select(Prop("DeptId"), Prop("UserCount"), Prop("AvgAge"));

        var dataTable = await userDao.Search(query).GetResultAsync();
        var rows = ToRows(dataTable);

        return new LabResult
        {
            Summary = $"CTE DeptAdultStats 先统计 25 岁及以上用户，再在主查询过滤 UserCount ≥ 2，返回 {rows.Count} 个部门（DataViewDAO → DataTable）。",
            Code = """
                var deptStats = From(typeof(User))
                    .Where(Prop("Age") >= 25)
                    .GroupBy(Prop("DeptId"))
                    .Select(
                        Prop("DeptId"),
                        Prop("Id").Count().As("UserCount"),
                        Prop("Age").Avg().As("AvgAge"));

                var query = deptStats.With("DeptAdultStats")
                    .Where(Prop("UserCount") >= 2)
                    .OrderBy(Prop("UserCount").Desc())
                    .Select(Prop("DeptId"), Prop("UserCount"), Prop("AvgAge"));

                var dataTable = await userDao.Search(query).GetResultAsync();
                """,
            ExprJson = JsonSerializer.Serialize<Expr>(query),
            Data = rows,
            Meta = new Dictionary<string, object?>
            {
                ["rowCount"] = rows.Count
            }
        };
    }

    private async Task<LabResult> RunExistsRelatedAsync(CancellationToken ct)
    {
        var expr = ExistsRelated(typeof(DepartmentView), Prop(nameof(Department.Name)) == "研发中心");
        var users = await userService.SearchAsync(expr, cancellationToken: ct);

        return new LabResult
        {
            Summary = $"ExistsRelated(typeof(DepartmentView), Name == \"研发中心\") 自动推断 EXISTS 子查询，命中 {users.Count} 名研发中心成员。",
            Code = """
                var expr = ExistsRelated(
                    typeof(DepartmentView),
                    Prop("Name") == "研发中心");

                var users = await userService.SearchAsync(expr);
                """,
            ExprJson = JsonSerializer.Serialize<Expr>(expr),
            Data = users.OrderBy(u => u.Id).Select(u => new
            {
                u.Id,
                u.UserName,
                u.Age,
                u.DeptId,
                u.DeptName
            }).ToList(),
            Meta = new Dictionary<string, object?>
            {
                ["count"] = users.Count
            }
        };
    }

    private async Task<LabResult> RunDateFormatAsync(CancellationToken ct)
    {
        Expression<Func<UserView, bool>> where = u => u.CreateTime.ToString("yyyy-MM-dd") == "2024-12-25";
        var users = await userService.SearchAsync(where, cancellationToken: ct);

        return new LabResult
        {
            Summary = $"Lambda 中 DateTime.ToString(\"yyyy-MM-dd\") 被翻译为 SQLite strftime 表达式，按日期命中 {users.Count} 条记录。",
            Code = """
                Expression<Func<UserView, bool>> where =
                    u => u.CreateTime.ToString("yyyy-MM-dd") == "2024-12-25";

                var users = await userService.SearchAsync(where);
                """,
            Data = users.Select(u => new
            {
                u.Id,
                u.UserName,
                u.CreateTime,
                u.DeptName
            }).ToList(),
            Meta = new Dictionary<string, object?>
            {
                ["count"] = users.Count,
                ["dialect"] = "SQLite → strftime('%Y-%m-%d', CreateTime)"
            }
        };
    }

    private async Task<LabResult> RunJsonNodeAsync(CancellationToken ct)
    {
        Expression<Func<UserView, bool>> where = u => u.Info!["Level"]!.GetValue<string>() == "gold";
        var users = await userService.SearchAsync(where, cancellationToken: ct);

        return new LabResult
        {
            Summary = $"User.Info 为 JsonNode 列；Lambda u.Info[\"Level\"].GetValue<string>() == \"gold\" 生成 json_extract 过滤，命中 {users.Count} 条。",
            Code = """
                Expression<Func<UserView, bool>> where =
                    u => u.Info!["Level"]!.GetValue<string>() == "gold";

                var users = await userService.SearchAsync(where);
                """,
            Data = users.Select(u => new
            {
                u.Id,
                u.UserName,
                u.Age,
                u.DeptName,
                Level = u.Info?["Level"]?.GetValue<string>(),
                InfoJson = u.Info?.ToJsonString()
            }).ToList(),
            Meta = new Dictionary<string, object?>
            {
                ["count"] = users.Count
            }
        };
    }

    private async Task<LabResult> RunTransactionAsync(bool rollback, CancellationToken ct)
    {
        var suffix = DateTime.Now.ToString("HHmmssfff");
        var userName = rollback ? $"TxnRollback_{suffix}" : $"TxnCommit_{suffix}";
        var user = new User
        {
            UserName = userName,
            Age = 29,
            DeptId = 2,
            Info = new JsonObject { ["Level"] = "gold", ["Source"] = "transaction" }
        };
        var sale = new SalesRecord
        {
            ProductId = 101,
            ProductName = "笔记本电脑",
            Amount = 5999
        };

        Exception? failure = null;
        try
        {
            await businessService.RegisterUserWithInitialSaleAsync(user, sale, rollback, ct);
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        var saved = await userService.GetByUserNameAsync(userName, ct);
        var month = DateTime.Now.ToString("yyyyMM");
        var persistedSales = saved is null
            ? new List<SalesRecordView>()
            : await salesService.SearchAsync(
                From(typeof(SalesRecordView), month)
                    .Where(Prop(nameof(SalesRecord.SalesUserId)) == saved.Id),
                [month], ct);

        if (rollback)
        {
            var rolledBack = failure is not null && saved is null && persistedSales.Count == 0;
            return new LabResult
            {
                Ok = rolledBack,
                Summary = rolledBack
                    ? "两次写入完成后抛出业务异常，事务拦截器回滚：用户记录与销售分表记录均不存在。"
                    : $"回滚验证未通过：异常={(failure?.Message ?? "无")}，用户仍存在={saved is not null}，销售记录数={persistedSales.Count}。",
                Code = """
                    var user = new User { UserName = $"TxnRollback_{suffix}", Age = 29, DeptId = 2 };
                    var sale = new SalesRecord { ProductId = 101, ProductName = "笔记本电脑", Amount = 5999 };

                    try
                    {
                        // [Transaction] 方法：写入用户 → 写入 Sales_yyyyMM → 抛出业务异常
                        await businessService.RegisterUserWithInitialSaleAsync(user, sale, failAfterInsert: true);
                    }
                    catch (InvalidOperationException)
                    {
                        // 拦截器已自动回滚事务
                    }

                    var saved = await userService.GetByUserNameAsync(user.UserName); // null
                    """,
                Data = new List<object>
                {
                    new
                    {
                        userName,
                        simulatedFailure = failure?.Message ?? "未抛出异常",
                        exceptionThrown = failure is not null,
                        userPersisted = saved is not null,
                        salesPersisted = persistedSales.Count,
                        rolledBack
                    }
                },
                Meta = new Dictionary<string, object?>
                {
                    ["exceptionThrown"] = failure is not null,
                    ["userPersisted"] = saved is not null,
                    ["salesPersisted"] = persistedSales.Count,
                    ["rolledBack"] = rolledBack,
                    ["error"] = failure?.Message
                }
            };
        }

        var committed = failure is null && saved is not null && persistedSales.Count == 1;
        return new LabResult
        {
            Ok = committed,
            Summary = committed
                ? $"事务提交成功：用户 {saved!.UserName}（Id={saved.Id}）与首笔销售（Id={persistedSales[0].Id}，Sales_{month}）同时持久化。"
                : $"事务提交结果异常：异常={failure?.Message ?? "无"}，用户存在={saved is not null}，销售记录数={persistedSales.Count}。",
            Code = """
                var user = new User { UserName = $"TxnCommit_{suffix}", Age = 29, DeptId = 2 };
                var sale = new SalesRecord { ProductId = 101, ProductName = "笔记本电脑", Amount = 5999 };

                // [Transaction] 方法：写入用户 → 写入 Sales_yyyyMM（同一事务上下文）
                await businessService.RegisterUserWithInitialSaleAsync(user, sale, failAfterInsert: false);

                var saved = await userService.GetByUserNameAsync(user.UserName); // 已持久化
                """,
            Data = new List<object>
            {
                new
                {
                    userId = saved?.Id,
                    saved?.UserName,
                    saved?.Age,
                    saleId = persistedSales.FirstOrDefault()?.Id,
                    salesTable = $"Sales_{month}",
                    saleAmount = persistedSales.FirstOrDefault()?.Amount,
                    committed
                }
            },
            Meta = new Dictionary<string, object?>
            {
                ["committed"] = committed,
                ["userId"] = saved?.Id,
                ["saleId"] = persistedSales.FirstOrDefault()?.Id,
                ["error"] = failure?.Message
            }
        };
    }

    /// <summary>
    /// 与 MCP liteorm_query_dynamic 示例共用的分组投影。
    /// </summary>
    public static SelectExpr BuildOrderStatusProjection() =>
        From(typeof(Order))
            .GroupBy(Prop(nameof(Order.Status)))
            .Select(
                Prop(nameof(Order.Status)),
                Prop(nameof(Order.Id)).Count().As("OrderCount"),
                Prop(nameof(Order.TotalAmount)).Sum().As("TotalAmount"));

    #endregion

    #region 数据浏览器

    public async Task<object> QueryOrdersAsync(string? keyword, int? status, int skip, int take, CancellationToken ct)
    {
        skip = Math.Max(0, skip);
        take = Math.Clamp(take <= 0 ? 20 : take, 1, 100);

        LogicExpr filter = Prop(nameof(Order.Id)) > 0;
        if (status.HasValue)
        {
            filter = filter & (Prop(nameof(Order.Status)) == status.Value);
        }
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim();
            filter = filter & (
                Prop(nameof(Order.OrderNo)).Contains(kw)
                | Prop(nameof(Order.CustomerName)).Contains(kw)
                | Prop(nameof(Order.ProductName)).Contains(kw));
        }

        SqlTraceHelper.Reset();
        var total = await orderService.CountAsync(filter, cancellationToken: ct);
        var items = await orderService.SearchAsync(
            From(typeof(OrderView))
                .Where(filter)
                .OrderBy(Prop(nameof(Order.OrderNo)).Desc())
                .Section(skip, take),
            cancellationToken: ct);

        return new
        {
            total,
            skip,
            take,
            items = items.Select(ToOrderRow).ToArray(),
            sql = SqlTraceHelper.GetLatestSql(3)
        };
    }

    public async Task<object> QueryUsersAsync(string? keyword, CancellationToken ct)
    {
        SqlTraceHelper.Reset();
        LogicExpr filter = Prop(nameof(User.Id)) > 0;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim();
            filter = filter & (Prop(nameof(User.UserName)).Contains(kw) | Prop(nameof(UserView.DeptName)).Contains(kw));
        }
        var items = await userService.SearchAsync(
            From(typeof(UserView))
                .Where(filter)
                .OrderBy(Prop(nameof(User.Id)).Asc())
                .Section(0, 60),
            cancellationToken: ct);

        return new
        {
            total = items.Count,
            items = items.Select(u => new
            {
                u.Id,
                u.UserName,
                u.Age,
                u.CreateTime,
                u.DeptId,
                u.DeptName,
                u.ParentDeptName,
                Level = u.Info?["Level"]?.GetValue<string>(),
                InfoJson = u.Info?.ToJsonString()
            }).ToArray(),
            sql = SqlTraceHelper.GetLatestSql(3)
        };
    }

    public async Task<object> QuerySalesAsync(string? month, CancellationToken ct)
    {
        var resolved = string.IsNullOrWhiteSpace(month) ? DateTime.Now.ToString("yyyyMM") : month.Trim();
        if (resolved.Length != 6 || !resolved.All(char.IsDigit))
        {
            throw new ArgumentException("月份格式必须为 yyyyMM。", nameof(month));
        }

        SqlTraceHelper.Reset();
        var items = await QuerySalesRowsAsync(resolved, 100, ct);
        return new
        {
            month = resolved,
            total = items.Count,
            items = items.Select(s => new
            {
                s.Id,
                s.ProductId,
                s.ProductName,
                s.Amount,
                s.SaleTime,
                s.ShipTime,
                s.SalesUserId,
                s.UserName,
                s.DepartmentName,
                Table = $"Sales_{resolved}"
            }).ToArray(),
            sql = SqlTraceHelper.GetLatestSql(3)
        };
    }

    private async Task<List<SalesRecordView>> QuerySalesRowsAsync(string month, int take, CancellationToken ct) =>
        await salesService.SearchAsync(
            From(typeof(SalesRecordView), month)
                .Where(Prop(nameof(SalesRecord.Id)) > 0)
                .OrderBy(Prop(nameof(SalesRecord.SaleTime)).Desc())
                .Section(0, take),
            [month], ct);

    private static object ToOrderRow(OrderView o) => new
    {
        o.Id,
        o.OrderNo,
        o.CustomerName,
        o.ProductName,
        o.Quantity,
        o.UnitPrice,
        o.TotalAmount,
        Status = o.Status.ToString(),
        StatusValue = (int)o.Status,
        o.Note,
        o.CreatedTime,
        o.UpdatedTime,
        o.CreatedByUserId,
        o.CreatedByUserName,
        o.DepartmentName
    };

    private static List<Dictionary<string, object?>> ToRows(DataTable table)
    {
        var rows = new List<Dictionary<string, object?>>();
        foreach (DataRow row in table.Rows)
        {
            var dict = new Dictionary<string, object?>();
            foreach (DataColumn column in table.Columns)
            {
                dict[column.ColumnName] = row.IsNull(column) ? null : row[column];
            }
            rows.Add(dict);
        }
        return rows;
    }

    #endregion
}

public sealed class JoinUserDeptRow
{
    public string? UserName { get; set; }
    public int Age { get; set; }
    public string? DepartmentName { get; set; }
}

public sealed record ShardRow(string Month, string ProductName, int Amount, DateTime SaleTime, string? UserName, string? DepartmentName);

