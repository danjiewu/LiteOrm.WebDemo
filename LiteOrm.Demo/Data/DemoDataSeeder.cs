using System.Text.Json.Nodes;
using LiteOrm.Common;
using LiteOrm.Demo.Models;
using LiteOrm.Demo.Services;
using Microsoft.Data.Sqlite;

namespace LiteOrm.Demo.Data;

/// <summary>
/// 演示数据初始化与重置。与 LiteOrm 的表结构同步协作：
/// RegisterLiteOrm 注册的 LiteOrmCoreInitializer 先建表，本 IHostedService 后写入种子数据。
/// </summary>
public sealed class DemoDataSeeder(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<DemoDataSeeder> logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    private string ConnectionString =>
        configuration["LiteOrm:DataSources:0:ConnectionString"] ?? "Data Source=LiteOrm.Demo.db";

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var services = scope.ServiceProvider;
            var departmentService = services.GetRequiredService<IDepartmentService>();
            var userService = services.GetRequiredService<IUserService>();
            var orderService = services.GetRequiredService<IDemoOrderService>();
            var auditService = services.GetRequiredService<IOrderAuditService>();
            var salesService = services.GetRequiredService<ISalesService>();

            var currentMonth = DateTime.Now.ToString("yyyyMM");
            var salesCount = 0;
            if (await TableExistsAsync($"Sales_{currentMonth}", cancellationToken))
            {
                salesCount = await salesService.CountAsync(
                    Expr.Prop(nameof(SalesRecord.Id)) > 0,
                    [currentMonth],
                    cancellationToken);
            }

            var counts = (
                Departments: await departmentService.CountAsync(cancellationToken: cancellationToken),
                Users: await userService.CountAsync(cancellationToken: cancellationToken),
                Orders: await orderService.CountAsync(cancellationToken: cancellationToken),
                Audits: await auditService.CountAsync(cancellationToken: cancellationToken),
                Sales: salesCount);

            if (counts.Departments > 0 && counts.Users > 0 && counts.Orders > 0)
            {
                logger.LogInformation(
                    "Demo data ready: {Departments} departments, {Users} users, {Orders} orders, {Sales} sales records.",
                    counts.Departments, counts.Users, counts.Orders, counts.Sales);
                return;
            }

            await SeedAsync(services, cancellationToken);
            logger.LogInformation("Demo data seeded: 11 departments, 22 users, 24 orders, 48 sharded sales records.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var services = scope.ServiceProvider;
            var departmentService = services.GetRequiredService<IDepartmentService>();
            var userService = services.GetRequiredService<IUserService>();
            var orderService = services.GetRequiredService<IDemoOrderService>();
            var auditService = services.GetRequiredService<IOrderAuditService>();
            var salesService = services.GetRequiredService<ISalesService>();

            await auditService.DeleteAllAsync(Expr.Prop(nameof(OrderAudit.Id)) > 0, cancellationToken: cancellationToken);
            await orderService.DeleteAllAsync(Expr.Prop(nameof(Order.Id)) > 0, cancellationToken: cancellationToken);

            foreach (var month in GetSeededMonths())
            {
                try
                {
                    await salesService.DeleteAllAsync(Expr.Prop(nameof(SalesRecord.Id)) > 0, [month], cancellationToken);
                }
                catch (Exception ex)
                {
                    // 首次启动尚未创建分表时忽略
                    logger.LogDebug(ex, "Skip clearing shard {Month}", month);
                }
            }

            await userService.DeleteAllAsync(Expr.Prop(nameof(User.Id)) > 0, cancellationToken: cancellationToken);
            await departmentService.DeleteAllAsync(Expr.Prop(nameof(Department.Id)) > 0, cancellationToken: cancellationToken);

            // 重置 SQLite 自增序列，保证重新写入后种子 ID 与关联外键（DeptId / CreatedByUserId 等）一致
            await ResetSqliteSequencesAsync(cancellationToken);

            await SeedAsync(services, cancellationToken);
            logger.LogInformation("Demo data reset and reseeded.");
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
        command.Parameters.AddWithValue("$name", tableName);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result) > 0;
    }

    private async Task ResetSqliteSequencesAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using (var clearShards = connection.CreateCommand())
        {
            clearShards.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name LIKE 'Sales_%'";
            var shardTables = new List<string>();
            await using (var reader = await clearShards.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    shardTables.Add(reader.GetString(0));
                }
            }
            foreach (var shard in shardTables)
            {
                await using var deleteShard = connection.CreateCommand();
                deleteShard.CommandText = $"DELETE FROM \"{shard.Replace("\"", "\"\"")}\"";
                await deleteShard.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM sqlite_sequence";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static IEnumerable<string> GetSeededMonths()
    {
        var first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        yield return first.ToString("yyyyMM");
        yield return first.AddMonths(-1).ToString("yyyyMM");
    }

    private static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var departmentService = services.GetRequiredService<IDepartmentService>();
        var userService = services.GetRequiredService<IUserService>();
        var orderService = services.GetRequiredService<IDemoOrderService>();
        var salesService = services.GetRequiredService<ISalesService>();

        // 1. 部门（演示自关联 ParentId）
        var departments = new[]
        {
            new Department { Id = 1, Name = "集团总部" },
            new Department { Id = 2, Name = "研发中心", ParentId = 1 },
            new Department { Id = 3, Name = "市场部", ParentId = 1 },
            new Department { Id = 4, Name = "销售部", ParentId = 1 },
            new Department { Id = 5, Name = "人工智能实验室", ParentId = 2 },
            new Department { Id = 6, Name = "财务部", ParentId = 1 },
            new Department { Id = 7, Name = "人力资源部", ParentId = 1 },
            new Department { Id = 8, Name = "上海研发部", ParentId = 2 },
            new Department { Id = 9, Name = "广州分公司", ParentId = 4 },
            new Department { Id = 10, Name = "研发一部", ParentId = 2 },
            new Department { Id = 11, Name = "研发二部", ParentId = 2 }
        };
        await departmentService.BatchInsertAsync(departments, cancellationToken);

        // 2. 用户（20 名普通用户 + 2 名日期格式化演示用户；Info 为 JsonNode）
        var now = DateTime.Now;
        var userNames = new[]
        {
            "Admin", "研发负责人", "张三", "李四", "王五", "项目经理", "钱七", "财务负责人", "财务助理", "HRBP-Lucy",
            "老王", "小李", "赵六", "孙八", "周九", "吴十", "郑一", "王二", "陈三", "林四"
        };
        var ages = new[] { 35, 32, 25, 28, 30, 33, 26, 38, 24, 29, 40, 22, 27, 31, 23, 34, 28, 36, 25, 30 };
        var deptIds = new[] { 1, 2, 2, 2, 3, 4, 4, 6, 6, 7, 8, 9, 2, 3, 4, 5, 5, 8, 9, 9 };
        var users = new List<User>();
        for (var i = 0; i < userNames.Length; i++)
        {
            var level = i % 4 == 0 ? "gold" : i % 4 == 2 ? "silver" : "standard";
            users.Add(new User
            {
                Id = i + 1,
                UserName = userNames[i],
                Age = ages[i],
                CreateTime = now.AddDays(-(i + 2)),
                DeptId = deptIds[i],
                Info = new JsonObject
                {
                    ["Level"] = level,
                    ["Tags"] = new JsonArray(level, i % 2 == 0 ? "vip" : "demo"),
                    ["Profile"] = new JsonObject { ["City"] = i % 2 == 0 ? "上海" : "广州", ["Score"] = 60 + i }
                }
            });
        }

        // 两名固定日期的用户，用于演示 DateTime.ToString("yyyy-MM-dd") 自动转换为方言日期函数
        users.Add(new User
        {
            Id = 21,
            UserName = "DateFormatDemo_Alice",
            Age = 25,
            CreateTime = new DateTime(2024, 6, 15, 10, 30, 0),
            DeptId = 2,
            Info = new JsonObject { ["Level"] = "gold", ["Tags"] = new JsonArray("date-demo") }
        });
        users.Add(new User
        {
            Id = 22,
            UserName = "DateFormatDemo_Bob",
            Age = 30,
            CreateTime = new DateTime(2024, 12, 25, 8, 0, 0),
            DeptId = 2,
            Info = new JsonObject { ["Level"] = "silver", ["Tags"] = new JsonArray("date-demo") }
        });
        await userService.BatchInsertAsync(users, cancellationToken);

        // 3. 补全部门负责人（ManagerId → User）
        var departmentsWithManager = departments.Select(d => new Department
        {
            Id = d.Id,
            Name = d.Name,
            ParentId = d.ParentId,
            ManagerId = d.Id switch
            {
                1 => 1,
                2 => 2,
                4 => 6,
                6 => 8,
                7 => 10,
                8 => 11,
                9 => 12,
                _ => null
            }
        }).ToArray();
        await departmentService.BatchUpdateAsync(departmentsWithManager, cancellationToken);

        // 4. 订单（24 条，覆盖全部状态、客户与产品，并带创建人/部门关联）
        var statuses = Enum.GetValues<OrderStatus>();
        var customerPool = new[] { "Contoso", "Fabrikam", "Northwind", "Adventure Works", "Woodgrove" };
        var productPool = new[] { "Laptop", "Monitor", "Keyboard", "Dock", "Chair", "Camera" };
        var notes = new[] { "priority", "demo customer", "follow-up", "standard", "expedite", "bulk order" };
        var year = now.Year;
        var orders = new List<Order>();
        for (var index = 1; index <= 24; index++)
        {
            var quantity = index % 5 + 1;
            var unitPrice = 80m + index * 15m;
            var created = now.AddDays(-(index % 24)).AddHours(-(index % 10));
            orders.Add(new Order
            {
                Id = index,
                OrderNo = $"ORD-{year}-{index:000}",
                CustomerName = customerPool[(index - 1) % customerPool.Length],
                ProductName = productPool[(index - 1) % productPool.Length],
                Quantity = quantity,
                UnitPrice = unitPrice,
                TotalAmount = quantity * unitPrice,
                Status = statuses[(index - 1) % statuses.Length],
                Note = notes[(index - 1) % notes.Length],
                CreatedTime = created,
                UpdatedTime = created.AddHours(index % 7 + 1),
                CreatedByUserId = 2 + (index % 4)
            });
        }
        await orderService.BatchInsertAsync(orders, cancellationToken);

        // 5. 分表销售记录：当前月 + 上月，每月 24 条，支持分表、窗口函数、日期格式化与销售汇总
        var salesProductPool = new[]
        {
            (Id: 101, Name: "笔记本电脑", Price: 5999),
            (Id: 102, Name: "显示器", Price: 1299),
            (Id: 103, Name: "机械键盘", Price: 499),
            (Id: 201, Name: "无线鼠标", Price: 199),
            (Id: 202, Name: "人体工学椅", Price: 1599),
            (Id: 301, Name: "Type-C 扩展坞", Price: 259),
            (Id: 302, Name: "4K 摄像头", Price: 699),
            (Id: 401, Name: "空气净化器", Price: 2499),
            (Id: 402, Name: "加湿器", Price: 3299),
            (Id: 501, Name: "电竞笔记本", Price: 8999)
        };
        var salesUserIds = new[] { 3L, 4, 6, 7, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 };
        var firstOfMonth = new DateTime(now.Year, now.Month, 1);
        var monthStarts = new[] { firstOfMonth.AddMonths(-1), firstOfMonth };
        var records = new List<SalesRecord>();
        foreach (var monthStart in monthStarts)
        {
            var daysInMonth = DateTime.DaysInMonth(monthStart.Year, monthStart.Month);
            for (var i = 0; i < 24; i++)
            {
                var product = salesProductPool[i % salesProductPool.Length];
                var day = 1 + (i * 5 + monthStart.Month) % Math.Min(24, daysInMonth);
                var saleTime = new DateTime(monthStart.Year, monthStart.Month, day, 9 + i % 9, (i * 7) % 60, 0);
                var amount = product.Price + (i % 4) * 50;
                records.Add(new SalesRecord
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Amount = amount,
                    SaleTime = saleTime,
                    ShipTime = i % 3 == 0 ? null : saleTime.AddHours(24 + i % 12),
                    SalesUserId = salesUserIds[(i + monthStart.Month) % salesUserIds.Length]
                });
            }
        }
        await salesService.BatchInsertAsync(records, cancellationToken);
    }
}

public sealed class DemoDataHostedService(DemoDataSeeder seeder) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => seeder.InitializeAsync(cancellationToken);
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
