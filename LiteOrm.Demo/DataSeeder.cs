using System.Text.Json.Nodes;
using LiteOrm.Service;

namespace LiteOrm.Demo;

/// <summary>
/// 演示数据初始化：LiteOrm 启动时先同步表结构，本托管服务随后写入种子数据。
/// </summary>
public sealed class DemoDataSeeder(IServiceScopeFactory scopeFactory, ILogger<DemoDataSeeder> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var sp = scope.ServiceProvider;
        var departmentViews = sp.GetRequiredService<IEntityViewServiceAsync<DepartmentView>>();
        var userViews = sp.GetRequiredService<IEntityViewServiceAsync<UserView>>();
        var orderViews = sp.GetRequiredService<IEntityViewServiceAsync<OrderView>>();

        if (await departmentViews.CountAsync(cancellationToken: cancellationToken) > 0
            && await userViews.CountAsync(cancellationToken: cancellationToken) > 0
            && await orderViews.CountAsync(cancellationToken: cancellationToken) > 0)
        {
            logger.LogInformation("Demo data already present; skip seeding.");
            return;
        }

        await SeedAsync(sp, cancellationToken);
        logger.LogInformation("Demo data seeded: 5 departments, 8 users, 12 orders.");
    }

    private static async Task SeedAsync(IServiceProvider sp, CancellationToken cancellationToken)
    {
        var departments = sp.GetRequiredService<IEntityServiceAsync<Department>>();
        var users = sp.GetRequiredService<IEntityServiceAsync<User>>();
        var orders = sp.GetRequiredService<IEntityServiceAsync<Order>>();

        await departments.BatchInsertAsync(
        [
            new Department { Id = 1, Name = "集团总部" },
            new Department { Id = 2, Name = "研发中心", ParentId = 1 },
            new Department { Id = 3, Name = "销售部", ParentId = 1 },
            new Department { Id = 4, Name = "财务部", ParentId = 1 },
            new Department { Id = 5, Name = "研发一部", ParentId = 2 }
        ], cancellationToken);

        var now = DateTime.Now;
        var names = new[] { "Admin", "研发负责人", "张三", "李四", "王五", "财务负责人", "财务助理", "赵六" };
        var ages = new[] { 35, 32, 25, 28, 30, 38, 24, 27 };
        var deptIds = new[] { 1, 2, 2, 3, 3, 4, 4, 5 };
        var userList = new List<User>();
        for (var i = 0; i < names.Length; i++)
        {
            var level = i % 4 == 0 ? "gold" : i % 4 == 2 ? "silver" : "standard";
            userList.Add(new User
            {
                Id = i + 1,
                UserName = names[i],
                Age = ages[i],
                CreateTime = now.AddDays(-(i + 2)),
                DeptId = deptIds[i],
                Info = new JsonObject
                {
                    ["Level"] = level,
                    ["Tags"] = new JsonArray(level, i % 2 == 0 ? "vip" : "demo")
                }
            });
        }
        await users.BatchInsertAsync(userList, cancellationToken);

        await departments.BatchUpdateAsync(
        [
            new Department { Id = 1, Name = "集团总部", ManagerId = 1 },
            new Department { Id = 2, Name = "研发中心", ParentId = 1, ManagerId = 2 },
            new Department { Id = 3, Name = "销售部", ParentId = 1, ManagerId = 4 },
            new Department { Id = 4, Name = "财务部", ParentId = 1, ManagerId = 6 },
            new Department { Id = 5, Name = "研发一部", ParentId = 2, ManagerId = 3 }
        ], cancellationToken);

        var statuses = Enum.GetValues<OrderStatus>();
        var customers = new[] { "Contoso", "Fabrikam", "Northwind" };
        var products = new[] { "Laptop", "Monitor", "Keyboard", "Dock" };
        var orderList = new List<Order>();
        for (var i = 1; i <= 12; i++)
        {
            var quantity = i % 5 + 1;
            var unitPrice = 100m + i * 25m;
            var created = now.AddDays(-i).AddHours(-(i % 8));
            orderList.Add(new Order
            {
                Id = i,
                OrderNo = $"ORD-{now.Year}-{i:000}",
                CustomerName = customers[(i - 1) % customers.Length],
                ProductName = products[(i - 1) % products.Length],
                Quantity = quantity,
                UnitPrice = unitPrice,
                TotalAmount = quantity * unitPrice,
                Status = statuses[(i - 1) % statuses.Length],
                Note = i % 3 == 0 ? "follow-up" : "standard",
                CreatedTime = created,
                UpdatedTime = created.AddHours(i % 6 + 1),
                CreatedByUserId = 2 + i % 4
            });
        }
        await orders.BatchInsertAsync(orderList, cancellationToken);
    }
}

public sealed class DemoDataHostedService(DemoDataSeeder seeder) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => seeder.InitializeAsync(cancellationToken);
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
