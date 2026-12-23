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

builder.Host.RegisterLiteOrm();

// 配置 SQLite 数据源
var dataSourceProvider = new DataSourceProvider()
    .AddDataSource(new DataSourceConfig(typeof(SqliteConnection), "Data Source=LiteOrmMcpDemo.db")
    {
        Name = "SQLite",
        SyncTable = true
    })
    .SetDefaultDataSource("SQLite");

builder.Host.ConfigureContainer<ContainerBuilder>(container =>
{
    container.RegisterInstance(dataSourceProvider)
        .As<IDataSourceProvider>()
        .As<DataSourceProvider>();

    container.RegisterType<DataSeed>()
        .As<IHostedService>()
        .SingleInstance();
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
