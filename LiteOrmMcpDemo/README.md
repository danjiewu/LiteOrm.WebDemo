# 从 0 开始创建 LiteOrm MCP 服务（初学者教程）

本教程手把手演示：**如何从一个空项目开始，创建一个可运行、带固定 API Key 鉴权的 LiteOrm MCP 服务**。

最终你会得到一个：

- 没有 `appsettings.json`、没有任何配置文件
- 使用 SQLite，启动时自动建表
- 包含 `Department`、`Salesperson`、`Order` 以及关联视图 `OrderView`
- 使用固定 `X-Api-Key` 鉴权
- 通过 Streamable HTTP 暴露 MCP 工具，可供任意 AI Agent / MCP 客户端调用

## 先看效果：MCP 服务的使用

假设 MCP 服务已运行在 `http://localhost:5240/`，在支持 Streamable HTTP 的 MCP 客户端中添加如下配置：

```json
{
  "mcpServers": {
    "liteorm": {
      "type": "streamable-http",
      "url": "http://localhost:5240/mcp",
      "headers": {
        "X-Api-Key": "liteorm-demo-key"
      }
    }
  }
}
```

连接成功后，直接在对话中用自然语言提问即可，Agent 会自动通过 MCP 工具查询数据。例如：

**示例 1：查询最近 2 天的销售订单**

> 用户：使用服务 http://localhost:5240/mcp，列出最近 2 天的销售订单

Agent 调用 `liteorm_query` 查询 `Order` 视图并按 `CreateTime` 筛选，返回：

| 订单号 | 销售员 | 部门 | 金额 | 创建时间 |
|-|-|-|-:|-|
| ORD-001 | 张三 | 研发部 | 120 | 2026-12-22 23:34:14 |
| ORD-002 | 李四 | 销售部 | 140 | 2026-12-21 23:34:14 |

合计金额 260。

**示例 2：统计最近一个月各部门的销售额**

> 用户：最近一个月各部门的销售额

Agent 汇总 `OrderView` 的 `Amount` 字段，返回：

| 部门 | 销售额 | 订单数 | 单均金额 |
|-|-|-:|-:|
| 销售部 | 6300 | 15 | 420 |
| 研发部 | 6000 | 15 | 400 |
| 合计 | 12300 | 30 | 410 |

要实现这个例子的步骤非常简单，只需要 2 步：定义实体和元数据，引入 LiteOrm MCP 服务。

---

## 第 1 步：定义实体和元数据

在项目根目录新建 `Entities.cs`，把实体和视图都放在这一个文件里：

```csharp
using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrmMcpDemo;

[Description("部门表")]
[Table("Departments")]
public class Department
{
    [Description("部门主键")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("部门名称")]
    [Column("Name")]
    public string Name { get; set; } = string.Empty;

    [Description("上级部门编号")]
    [Column("ParentId")]
    [ForeignType(typeof(Department), Alias = "Parent")]
    public int? ParentId { get; set; }
}

[Description("销售人员表")]
[Table("Salespersons")]
public class Salesperson
{
    [Description("销售人员主键")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("销售人员姓名")]
    [Column("Name")]
    public string Name { get; set; } = string.Empty;

    [Description("年龄")]
    [Column("Age")]
    public int Age { get; set; }

    [Description("创建时间")]
    [Column("CreateTime")]
    public DateTime CreateTime { get; set; }

    [Description("所属部门编号")]
    [Column("DeptId")]
    [ForeignType(typeof(Department), Alias = "Dept")]
    public int DeptId { get; set; }
}

[Description("订单表")]
[Table("Orders")]
public class Order
{
    [Description("订单主键")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("订单号")]
    [Column("OrderNo")]
    public string OrderNo { get; set; } = string.Empty;

    [Description("销售员编号")]
    [Column("SalespersonId")]
    [ForeignType(typeof(Salesperson), Alias = "Salesperson", AutoExpand = true)]
    public int SalespersonId { get; set; }

    [Description("订单金额")]
    [Column("Amount")]
    public decimal Amount { get; set; }

    [Description("创建时间")]
    [Column("CreateTime")]
    public DateTime CreateTime { get; set; }
}

[Description("订单视图")]
public class OrderView : Order
{
    [Description("销售人员姓名")]
    [ForeignColumn(typeof(Salesperson), Property = nameof(Salesperson.Name))]
    public string? SalespersonName { get; set; }

    [Description("销售人员所属部门名称")]
    [ForeignColumn(typeof(Department), Property = nameof(Department.Name))]
    public string? DepartmentName { get; set; }
}
```

---

## 第 2 步：引入 LiteOrm MCP 服务

打开模板自带的 `Program.cs`，替换为下面的完整代码：

```csharp
using System.Security.Claims;
using Autofac;
using LiteOrm;
using LiteOrm.Common;
using LiteOrmMcpDemo;
using LiteOrm.DependencyInjection;
using LiteOrm.Remote.Server;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

const string ApiKey = "liteorm-demo-key";

var builder = WebApplication.CreateBuilder(args);

// 控制台日志
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);
builder.Logging.AddFilter("LiteOrm", LogLevel.Debug);

// 注册 LiteOrm
builder.Host.RegisterLiteOrm();

// 配置 SQLite 数据源
var dataSourceProvider = new DataSourceProvider()
    .AddDataSource(new DataSourceConfig(typeof(SqliteConnection), "Data Source=LiteOrmMcpDemo.db")
    {
        Name = "SQLite",
        SyncTable = true
    })
    .SetDefaultDataSource("SQLite");

// 用代码中的数据源覆盖默认配置
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
{
    container.RegisterInstance(dataSourceProvider)
        .As<IDataSourceProvider>()
        .As<DataSourceProvider>();
});

// 固定 API Key 鉴权
builder.Services.AddRemoteServer(options =>
{
    options.Assemblies = [typeof(Program).Assembly];
    options.Authentication.ApiKeyHeader = "X-Api-Key";
    options.Authentication.ValidateApiKey = (key, _) =>
        ValueTask.FromResult(string.Equals(key, ApiKey, StringComparison.Ordinal)
            ? new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, "demo-client"),
                new Claim(ClaimTypes.Role, "LiteOrmUser")
            ], "LiteOrmMcpDemo"))
            : null);
});

// 注册 MCP 服务
builder.Services.AddLiteOrmMcp(options =>
{
    options.ServerName = "liteorm-demo";
    options.Assemblies = [typeof(Salesperson).Assembly];
    options.ToolFilter = _ => true;
});

var app = builder.Build();

// 保护 /mcp 端点并启动服务
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/mcp"),
    branch => branch.UseRemoteAuthentication());

app.MapLiteOrmMcp("/mcp");
app.Run("http://localhost:5240");
```
