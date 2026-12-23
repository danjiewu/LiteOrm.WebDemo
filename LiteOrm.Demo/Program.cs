using System.Security.Claims;
using Autofac;
using LiteOrm.Demo;
using LiteOrm.DependencyInjection;
using LiteOrm.Remote.Server;
using LiteOrm.Service;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

var apiKey = builder.Configuration["Mcp:ApiKey"]
    ?? throw new InvalidOperationException("缺少配置 Mcp:ApiKey。");

// 1) LiteOrm：Autofac 容器、AOP 拦截、按 appsettings.json 同步 SQLite 表结构
builder.Host.RegisterLiteOrm(options => options.RegisterUserContext<DemoUserContext>());

// 2) 远程调用网关与 API Key 鉴权（同时保护 /mcp 与 /api/remote/invoke）
builder.Services.AddRemoteServer(options =>
{
    options.Assemblies = [typeof(Program).Assembly];
    options.Authentication.ValidateApiKey = (key, _) =>
    {
        var valid = string.Equals(key, apiKey, StringComparison.Ordinal);
        return ValueTask.FromResult<ClaimsPrincipal?>(valid
            ? new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, "liteorm-demo-client"),
                new Claim(ClaimTypes.Role, "LiteOrmUser")
            ], "LiteOrm.Demo"))
            : null);
    };
});

// 3) MCP 宿主：Streamable HTTP（/mcp）与远程网关共用同一套工具与资源
builder.Services.AddLiteOrmMcpGateway(options =>
{
    options.ServerName = "liteorm-demo";
    options.Assemblies = [typeof(Program).Assembly];
    options.ToolFilter = _ => true; // 需要收紧时在这里按工具名过滤
});

// 覆盖 AddRemoteServer 默认注册的 HttpUserContext
builder.Services.Replace(ServiceDescriptor.Scoped<IUserContext, DemoUserContext>());

// 4) 种子数据：在 RegisterLiteOrm 建表初始化之后执行
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
{
    container.RegisterType<DemoDataSeeder>().AsSelf().SingleInstance();
    container.Register(c => new DemoDataHostedService(c.Resolve<DemoDataSeeder>()))
        .As<IHostedService>()
        .SingleInstance();
});

var app = builder.Build();

app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/mcp")
        || context.Request.Path.StartsWithSegments("/api/remote/invoke"),
    branch => branch.UseRemoteAuthentication());

app.MapLiteOrmMcp("/mcp");
app.MapRemoteInvokeEndpoint();
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "LiteOrm.Demo" }));

app.Run();
