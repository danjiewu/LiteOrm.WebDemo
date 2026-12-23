# LiteOrm.Demo：最小可运行 MCP 服务

基于 `LiteOrm.Remote.Server` 的 MCP 服务示例。单个 ASP.NET Core 进程内完成 SQLite 建表、种子数据初始化、MCP 工具/资源暴露、API Key 鉴权与远程调用网关，不依赖前端、Node 或外部数据库。

## 功能

- **MCP Streamable HTTP**：固定端点 `/mcp`，由官方 Model Context Protocol SDK 实现，支持 `initialize`、`tools/list`、`tools/call`、`resources/list`、`resources/read`。
- **内置 LiteOrm 工具**（15 个）：实体与服务元数据发现、Expr 校验、查询/动态投影/计数/按主键读取、写入与服务调用。
- **内置资源**（6 个）：`liteorm://entities`、`liteorm://services`、`liteorm://expr-format`，以及 `liteorm://entities/{entity}`、`liteorm://relations/{entity}`、`liteorm://services/{service}` 模板。
- **演示实体**：`Department`、`User`、`Order`，包含视图、外键关联、JsonNode 列、索引等基本用法。
- **鉴权**：API Key 通过 `X-Api-Key` 请求头或登录票据传递，只保护 `/mcp` 与 `/api/remote/invoke`，`/health` 保持公开。
- **远程网关**：暴露 `/api/remote/invoke` 与 `/api/remote/signin`，供 `liteorm-cli mcp serve --remote ...` 以 stdio 方式接入。
- **自动初始化**：启动时同步表结构；库中无数据时写入种子数据。

## 目录结构

```text
LiteOrm.Demo/
├── Program.cs               # 初始化、鉴权、MCP/远程端点、启动流程
├── Entities.cs              # 实体与视图
├── Services.cs              # 通用实体服务注册
├── DataSeeder.cs            # 种子数据与 IHostedService
├── DemoUserContext.cs       # IUserContext 实现（API Key 身份 / 演示主体）
├── appsettings.json         # 仅 API Key 与 LiteOrm 数据源配置
├── Properties/
│   └── launchSettings.json  # 默认启动地址 http://localhost:5240
└── LiteOrm.Demo.csproj      # 目标框架与 NuGet 依赖
```

## 依赖

- .NET 11 SDK（`net11.0`）
- NuGet 包：
  - `LiteOrm.DependencyInjection` 8.2.8：Autofac 容器、`[AutoRegister]`、AOP、启动建表
  - `LiteOrm.Remote.Server` 8.2.8：MCP 宿主、Streamable HTTP、远程调用网关与鉴权（传递引入 `LiteOrm.Mcp`、`ModelContextProtocol.AspNetCore` 2.4.1）
  - `Microsoft.Data.Sqlite` 11.0.0：SQLite 驱动

## 配置方式

`appsettings.json` 只保留两项必要配置，可用环境变量覆盖（层级分隔符为 `__`，如 `Mcp__ApiKey=xxx`）。

| 配置项 | 当前值 | 说明 |
|-|-|-|
| `Mcp:ApiKey` | 见 `appsettings.json` | 访问 `/mcp` 与 `/api/remote/invoke` 的 API Key，必填；生产环境请通过环境变量覆盖 |
| `LiteOrm:Default` | `SQLite` | 默认数据源名称 |
| `LiteOrm:DataSources:0:ConnectionString` | `Data Source=LiteOrm.Demo.db` | SQLite 连接串，相对路径以内容根目录（`LiteOrm.Demo/`）为基准 |
| `LiteOrm:DataSources:0:Provider` | `Microsoft.Data.Sqlite.SqliteConnection, Microsoft.Data.Sqlite` | 连接类型与程序集 |
| `LiteOrm:DataSources:0:SyncTable` | `true` | 启动时自动同步表结构 |

其余参数使用默认值或固定在代码中：端点 `/mcp`、服务名 `liteorm-demo`、请求头 `X-Api-Key`、票据有效期 2 小时、`ToolFilter` 放行全部工具。

## 启动步骤

```bash
# 在仓库根目录执行
dotnet run --project LiteOrm.Demo
```

默认监听 `http://localhost:5240`（来自 `launchSettings.json`）。启动日志应依次出现建表同步、种子数据写入与监听地址：

```text
Database schema synchronization complete
Demo data seeded: 5 departments, 8 users, 12 orders.
Now listening on: http://localhost:5240
```

验证服务：

```bash
curl http://localhost:5240/health
# {"status":"ok","service":"LiteOrm.Demo"}
```

说明：

- 首次启动会在 `LiteOrm.Demo/` 下生成 `LiteOrm.Demo.db`；删除该文件后重启即可重新建表并写入种子数据。
- 已存在数据时种子初始化会跳过（仅当部门、用户、订单三张表都有数据时）。
- 自定义端口：`dotnet run --project LiteOrm.Demo --urls http://localhost:5300`。

## 调用示例

以下示例中的 API Key 以 `appsettings.json` 的 `Mcp:ApiKey` 为准。Streamable HTTP 响应可能是 `text/event-stream`，JSON-RPC 结果位于 `data:` 行中。

### 1. 初始化与列出工具

```bash
curl -s http://localhost:5240/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -H "X-Api-Key: <Mcp:ApiKey>" \
  -d '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"curl","version":"1.0"}}}'

curl -s http://localhost:5240/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -H "X-Api-Key: <Mcp:ApiKey>" \
  -d '{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{}}'
```

无状态模式下后续请求不要求 `Mcp-Session-Id`。未携带或携带错误 API Key 会返回 HTTP 401。

### 2. 查询订单

```bash
curl -s http://localhost:5240/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -H "X-Api-Key: <Mcp:ApiKey>" \
  -d '{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"liteorm_query","arguments":{"entity":"Order","orderBy":"TotalAmount:desc","take":2,"includeTotal":true}}}'
```

### 3. 新增订单

```bash
curl -s http://localhost:5240/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -H "X-Api-Key: <Mcp:ApiKey>" \
  -d '{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"liteorm_insert","arguments":{"entity":"Order","data":{"orderNo":"ORD-2026-101","customerName":"Contoso","productName":"Monitor","quantity":1,"unitPrice":1299,"totalAmount":1299,"status":0,"createdTime":"2026-12-22T20:00:00","updatedTime":"2026-12-22T20:00:00","createdByUserId":2}}}}'
```

### 4. 更新与删除

```bash
curl -s http://localhost:5240/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -H "X-Api-Key: <Mcp:ApiKey>" \
  -d '{"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"liteorm_update","arguments":{"entity":"Order","data":{"id":1,"note":"updated via MCP"}}}}'

curl -s http://localhost:5240/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -H "X-Api-Key: <Mcp:ApiKey>" \
  -d '{"jsonrpc":"2.0","id":6,"method":"tools/call","params":{"name":"liteorm_delete","arguments":{"entity":"Order","id":12}}}'
```

### 5. 读取资源

```bash
curl -s http://localhost:5240/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -H "X-Api-Key: <Mcp:ApiKey>" \
  -d '{"jsonrpc":"2.0","id":7,"method":"resources/read","params":{"uri":"liteorm://entities/Order"}}'
```

### 6. MCP 客户端配置（Streamable HTTP）

```json
{
  "mcpServers": {
    "liteorm-demo": {
      "type": "streamable-http",
      "url": "http://localhost:5240/mcp",
      "headers": { "X-Api-Key": "<Mcp:ApiKey>" }
    }
  }
}
```

不同客户端的传输类型字段名可能略有差异（如 `url` 或 `serverUrl`），按客户端要求调整。

### 7. liteorm-cli 以 stdio 接入远程网关

```bash
liteorm-cli mcp serve --remote http://localhost:5240 \
  --api-key <Mcp:ApiKey> --allow-write
```

`--api-key` 直接作为请求头发送；加 `--api-key-login` 则先调用 `/api/remote/signin` 换取 Bearer 票据。

### 8. 登录换取票据

```bash
curl -s http://localhost:5240/api/remote/signin \
  -H "Content-Type: application/json" \
  -d '{"grantType":1,"apiKey":"<Mcp:ApiKey>"}'
# {"Success":true,"Ticket":"..."}
```

后续请求使用 `Authorization: Bearer <Ticket>` 访问 `/mcp` 或 `/api/remote/invoke`。

## 扩展点

### 新增实体与数据服务

1. 在 `Entities.cs` 中添加带 `[Table]` / `[Column]` 的实体；如需自动关联列，定义同名 `XxxView` 并用 `[ForeignColumn]` 标注。
2. 在 `Services.cs` 中添加对应的 `[AutoRegister(Lifetime = Lifetime.Scoped)]` 服务类，继承 `EntityService<T>` 或 `EntityService<T, TView>`，即可自动注册 `IEntityServiceAsync<T>` / `IEntityViewServiceAsync<TView>`。
3. 重启后 `SyncTable: true` 会建表，MCP 网关按 `Assemblies` 扫描到新实体并自动暴露工具与元数据。

### 工具过滤与访问控制

- 修改 `Program.cs` 中的 `options.ToolFilter` 可按工具名放行或禁用工具，例如 `options.ToolFilter = name => name != "liteorm_delete";`。
- 需要用户名/密码登录时，在 `AddRemoteServer` 中额外配置 `options.Authentication.ValidateCredentials`。
- 需要更细粒度的授权时，可在服务接口或方法上使用 `[ServicePermission(AllowRoles = "...")]`，并结合 `DemoUserContext` 中的当前主体校验。

### 替换或包装 MCP 网关

`ILiteOrmMcpGateway` 注册为单例，可在 `AddLiteOrmMcpGateway` 之后替换为包装实现（例如记录调用耗时、追加审计或统一改写结果），再委托给 `LiteOrmMcpService`。远程调用还支持注册 `IRemoteInvocationInterceptor` 拦截 `/api/remote/invoke` 请求。

### 更换数据库

修改 `LiteOrm:DataSources:0` 的 `Provider` 与 `ConnectionString`，并引入对应 LiteOrm 数据库驱动包即可。实体、视图与 MCP 配置无需改动；`SyncTable` 保持 `true` 时会按新数据源同步表结构。

## 常见问题

| 现象 | 原因与处理 |
|-|-|
| 启动报缺少 `Mcp:ApiKey` | 在 `appsettings.json` 或环境变量 `Mcp__ApiKey` 中提供 API Key |
| HTTP 401 | 未携带 `X-Api-Key`、Key 不匹配，或票据过期 |
| 修改实体后表结构未更新 | 确认 `SyncTable` 为 `true`；结构不兼容时可删除 `LiteOrm.Demo.db` 重新建表 |
