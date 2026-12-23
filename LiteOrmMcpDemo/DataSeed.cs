using LiteOrm;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LiteOrmMcpDemo;

public sealed class DataSeed(IServiceScopeFactory scopeFactory, ILogger<DataSeed> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var sp = scope.ServiceProvider;

        var departmentViewDao = sp.GetRequiredService<ObjectViewDAO<Department>>();
        var salespersonViewDao = sp.GetRequiredService<ObjectViewDAO<Salesperson>>();
        var orderViewDao = sp.GetRequiredService<ObjectViewDAO<Order>>();

        if ((await departmentViewDao.Search().GetResultAsync(cancellationToken)).Count > 0
            || (await salespersonViewDao.Search().GetResultAsync(cancellationToken)).Count > 0
            || (await orderViewDao.Search().GetResultAsync(cancellationToken)).Count > 0)
        {
            logger.LogInformation("数据库已有数据，跳过示例数据初始化。");
            return;
        }

        logger.LogInformation("开始写入示例数据...");

        var departmentDao = sp.GetRequiredService<ObjectDAO<Department>>();
        var salespersonDao = sp.GetRequiredService<ObjectDAO<Salesperson>>();
        var orderDao = sp.GetRequiredService<ObjectDAO<Order>>();

        var now = DateTime.Now;

        var headquarters = new Department { Name = "集团总部" };
        await departmentDao.BatchInsertAsync([headquarters], cancellationToken);

        var departments = new[]
        {
            new Department { Name = "研发部", ParentId = headquarters.Id },
            new Department { Name = "销售部", ParentId = headquarters.Id }
        };
        await departmentDao.BatchInsertAsync(departments, cancellationToken);

        var salespersons = new[]
        {
            new Salesperson { Name = "张三", Age = 28, CreateTime = now, DeptId = departments[0].Id },
            new Salesperson { Name = "李四", Age = 32, CreateTime = now, DeptId = departments[1].Id },
            new Salesperson { Name = "王五", Age = 26, CreateTime = now, DeptId = departments[0].Id },
            new Salesperson { Name = "赵六", Age = 30, CreateTime = now, DeptId = departments[1].Id }
        };
        await salespersonDao.BatchInsertAsync(salespersons, cancellationToken);

        var orders = Enumerable.Range(1, 100)
            .Select(i => new Order
            {
                OrderNo = $"ORD-{i:000}",
                SalespersonId = salespersons[(i - 1) % salespersons.Length].Id,
                Amount = 100m + i * 20m,
                CreateTime = now.AddDays(-i)
            })
            .ToArray();
        await orderDao.BatchInsertAsync(orders, cancellationToken);

        logger.LogInformation("示例数据初始化完成：3 个部门、4 个销售人员、100 条订单。");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
