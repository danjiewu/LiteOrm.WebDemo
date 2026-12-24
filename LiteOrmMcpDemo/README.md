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

const string ApiKey = "liteorm-demo-key";

var builder = WebApplication.CreateBuilder(args);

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

---

## 原理说明

整个服务可以分成四层：

1. **实体与元数据层**（`Entities.cs`）
   `[Table]`、`[Column]` 描述数据库表结构，`[ForeignType]`、`[ForeignColumn]` 描述实体之间的关联和视图字段。LiteOrm 通过反射读取这些特性，生成表元数据、外键关系和查询视图。

2. **LiteOrm 服务层**
   `RegisterLiteOrm()` 把 LiteOrm 的核心服务注册进 Autofac 容器，包括 `SessionManager`、`ObjectDAO<T>`、`ObjectViewDAO<T>` 以及泛型服务 `IEntityServiceAsync<T>` / `IEntityViewServiceAsync<T>`。`DataSourceProvider` 告诉 LiteOrm 连接哪个数据库，`SyncTable = true` 让启动时的初始化器根据实体自动建表。

3. **MCP 适配层**
   `AddLiteOrmMcp()` 注册 MCP 网关（`ILiteOrmMcpGateway`）和内置工具。启动时它会扫描 `options.Assemblies` 指定的程序集，把找到的实体暴露成 `liteorm_list_entities`、`liteorm_describe_entity`、`liteorm_query`、`liteorm_insert` 等工具，并把实体关系暴露成 `liteorm://relations/{entity}` 资源。`MapLiteOrmMcp("/mcp")` 再把这些能力挂到标准的 MCP Streamable HTTP 端点上。

4. **HTTP 与鉴权层**
   Agent / MCP 客户端发送的 `tools/call` 请求先经过 ASP.NET Core 管道；`UseRemoteAuthentication()` 校验 `X-Api-Key` 请求头，校验通过后把请求交给 MCP SDK，最终由 `LiteOrmMcpService` 解析参数、构造查询并调用 LiteOrm 服务完成数据库操作。

一次工具调用的完整链路：

```text
用户 / AI Agent
  → MCP 客户端（带 X-Api-Key）
  → POST http://localhost:5240/mcp（JSON-RPC tools/call）
  → UseRemoteAuthentication 校验 API Key
  → MCP SDK 路由到对应工具
  → LiteOrmMcpService 解析参数，生成 QueryExpr 或调用实体服务
  → IEntityServiceAsync<T> / IEntityViewServiceAsync<T>
  → ObjectDAO<T> / ObjectViewDAO<T>
  → SessionManager
  → SQLite
  → 返回 JSON 结果给 Agent
```

几个关键机制：

- **为什么查询 `Order` 会返回 `OrderView` 的字段？**
  MCP 在解析实体时会自动查找同名的 `OrderView` 作为查询视图；`OrderView` 上的 `[ForeignColumn]` 告诉 LiteOrm 需要 JOIN 哪些关联表并取出对应列，所以结果里会多出 `salespersonName` 和 `departmentName`。

- **`AutoExpand` 的作用**
  `Order.SalespersonId` 只直接关联 `Salesperson`，默认只能取到销售人员的字段；加上 `AutoExpand = true` 后，LiteOrm 会继续沿着 `Salesperson.DeptId` 找到 `Department`，这样 `OrderView` 才能直接声明 `DepartmentName` 并生成两级 JOIN。

- **为什么没有配置文件也能读到数据源？**
  `RegisterLiteOrm()` 默认会注册一个从 `IConfiguration` 加载的 `DataSourceProvider`；我们在它的 `ConfigureContainer` 之后注册自己的 `DataSourceProvider` 实例，同一服务类型后注册的生效，因此实际使用的是代码里创建的 SQLite 配置。

- **`ToolFilter` 与鉴权分别控制什么？**
  `ValidateApiKey` 控制“谁能访问 MCP 端点”，未通过直接返回 HTTP 401；`ToolFilter` 控制“通过鉴权后能调用哪些工具”，两者互不替代。
