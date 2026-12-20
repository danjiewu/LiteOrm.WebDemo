using System.Security.Claims;
using System.Text.Json.Serialization;
using Autofac;
using LiteOrm.Demo.Data;
using LiteOrm.Demo.Endpoints;
using LiteOrm.Demo.Infrastructure;
using LiteOrm.Demo.Models;
using LiteOrm.Demo.Services;
using LiteOrm.DependencyInjection;
using LiteOrm.Mcp;
using LiteOrm.Remote.Server;
using LiteOrm.Service;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

var mcpSection = builder.Configuration.GetSection("Mcp");
var mcpEnabled = mcpSection.GetValue("Enabled", true);
var mcpPath = "/" + (mcpSection["Path"] ?? "/mcp").TrimStart('/');
var mcpAuthSection = mcpSection.GetSection("Auth");
var mcpAuthEnabled = mcpAuthSection.GetValue("Enabled", true);
var mcpApiKey = mcpAuthSection["ApiKey"];
var mcpApiKeyHeader = mcpAuthSection["ApiKeyHeader"] ?? "X-Api-Key";
var mcpTicketLifetimeMinutes = mcpAuthSection.GetValue("TicketLifetimeMinutes", 120);

// 1) LiteOrm 核心注册：Autofac + Castle 拦截器 + 按 appsettings.json 同步表结构
//    演示站点注册 DemoUserContext，以兼容 8.2.8 默认 fail-closed 的 [ServicePermission] 校验
builder.Host.RegisterLiteOrm(options => options.RegisterUserContext<DemoUserContext>());

// 2) 运行期 MCP 策略（8.2.8 ToolFilter）：页面可切换只读 / 读写 / 全部
var toolPolicy = new McpPolicyState(builder.Configuration);
builder.Services.AddSingleton(toolPolicy);

// 3) 远程调用服务端（为 liteorm-cli mcp serve 提供 api/remote/invoke 与登录端点）
builder.Services.AddRemoteServer(options =>
{
    options.Assemblies = [typeof(Program).Assembly];
    if (!mcpAuthEnabled)
    {
        return;
    }

    options.Authentication.ApiKeyHeader = mcpApiKeyHeader;
    options.Authentication.TicketLifetime = TimeSpan.FromMinutes(mcpTicketLifetimeMinutes);
    options.Authentication.ValidateApiKey = (apiKey, _) =>
    {
        var valid = !string.IsNullOrWhiteSpace(mcpApiKey)
            && string.Equals(apiKey, mcpApiKey, StringComparison.Ordinal);
        return ValueTask.FromResult<ClaimsPrincipal?>(valid
            ? new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, "liteorm-demo-client"),
                new Claim(ClaimTypes.Role, "LiteOrmUser")
            ], "LiteOrm.Demo"))
            : null);
    };
});

// 4) MCP 宿主：同一进程内同时提供 Streamable HTTP（/mcp）与远程网关
if (mcpEnabled)
{
    builder.Services.AddLiteOrmMcpGateway(options =>
    {
        options.ServerName = mcpSection["ServerName"] ?? "liteorm-demo";
        options.Assemblies = [typeof(Program).Assembly];
        options.MaxRows = mcpSection.GetValue("MaxRows", 200);
        options.MaxSelectItems = mcpSection.GetValue("MaxSelectItems", 64);
        options.MaxOutputCharacters = mcpSection.GetValue("MaxOutputCharacters", 500_000);
        options.ToolFilter = name => toolPolicy.IsAllowed(name);
        options.AddDemoCustomizations();
    });
}

// 覆盖 AddRemoteServer 默认注册的 HttpUserContext，供 MCP liteorm_service_invoke 在同一 DI 作用域解析
builder.Services.Replace(ServiceDescriptor.Scoped<IUserContext, DemoUserContext>());

builder.Services.AddHttpClient<McpProxy>();
builder.Services.AddScoped<DemoLabService>();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// 5) 种子数据：与 RegisterLiteOrm 的建表初始化共用 Autofac 容器并排在其后
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
{
    container.RegisterType<DemoDataSeeder>().AsSelf().SingleInstance();
    container.Register(c => new DemoDataHostedService(c.Resolve<DemoDataSeeder>()))
        .As<IHostedService>()
        .SingleInstance();
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

if (mcpEnabled)
{
    if (mcpAuthEnabled)
    {
        // 仅保护 MCP 与远程调用端点，演示页面和 /api/demo/* 保持公开
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments(mcpPath)
                || context.Request.Path.StartsWithSegments("/api/remote/invoke"),
            branch => branch.UseRemoteAuthentication());
    }

    app.MapLiteOrmMcp(mcpPath);
}

app.MapRemoteInvokeEndpoint();
app.MapDemoEndpoints();
app.MapMcpEndpoints();

app.Run();
