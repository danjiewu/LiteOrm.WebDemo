using Autofac;
using LiteOrm.Remote.Server;
using LiteOrm.DependencyInjection;
using LiteOrm.SqlToExpr;
using LiteOrm.WebDemo.Data;
using LiteOrm.WebDemo.Endpoints;
using LiteOrm.WebDemo.Services;
using System.Security.Claims;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// MCP 服务配置见 appsettings.json 的 Mcp 节点
var mcpSection = builder.Configuration.GetSection("Mcp");
var mcpEnabled = mcpSection.GetValue("Enabled", true);
var mcpPath = mcpSection.GetValue("Path", "/mcp") ?? "/mcp";
var mcpAuthSection = mcpSection.GetSection("Auth");
var mcpAuthEnabled = mcpAuthSection.GetValue("Enabled", false);
var mcpApiKey = mcpAuthSection.GetValue<string>("ApiKey");
var mcpApiKeyHeader = mcpAuthSection.GetValue("ApiKeyHeader", "X-Api-Key") ?? "X-Api-Key";
var mcpTicketLifetimeMinutes = mcpAuthSection.GetValue("TicketLifetimeMinutes", 120);

builder.Host.RegisterLiteOrm();
builder.Services.AddRemoteServer(options =>
{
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
        return ValueTask.FromResult(valid
            ? new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, "mcp-client"),
                new Claim(ClaimTypes.Role, "LiteOrmUser"),
            }, "LiteOrm"))
            : null);
    };
})
.AddMemoryCache()
.AddSingleton<SqlConversionService>()
.AddSingleton(_ =>
{
    var searchPaths = new[]
    {
        Path.Combine(AppContext.BaseDirectory, "DocsContent"),
        Path.Combine(Directory.GetCurrentDirectory(), "LiteOrm.WebDemo", "DocsContent"),
        Path.Combine(Directory.GetCurrentDirectory(), "DocsContent"),
    };
    var path = searchPaths.FirstOrDefault(Directory.Exists) ?? searchPaths[0];
    return new DocsService(path);
});

if (mcpEnabled)
{
    builder.Services.AddLiteOrmMcpGateway(options =>
    {
        options.ServerName = mcpSection.GetValue("ServerName", "liteorm-webdemo") ?? "liteorm-webdemo";
        if (mcpSection.GetValue("EnableWriteOperations", false))
            options.ToolFilter = _ => true;
        options.MaxRows = mcpSection.GetValue("MaxRows", 200);
        options.Assemblies = new[] { System.Reflection.Assembly.GetExecutingAssembly() };
    });
}

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// 表结构同步由 RegisterLiteOrm 注册到 Autofac 容器的 LiteOrmCoreInitializer 完成。
// seed 也放进同一个容器、且排在 RegisterLiteOrm 之后，保证建表先于种子数据写入。
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
    container.RegisterType<DbInitializer>()
        .As<IHostedService>()
        .SingleInstance());

var app = builder.Build();

// 文档链接以 .md 形式对外，实际交给 link.html 的文档区渲染，避免浏览器里直接看到裸 Markdown
app.Use(async (context, next) =>
{
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
    {
        await next();
        return;
    }

    var requestPath = context.Request.Path.Value;
    if (string.IsNullOrEmpty(requestPath))
    {
        await next();
        return;
    }

    // docs.html 已合并进 link.html，旧地址按文档深链重定向
    if (requestPath.Equals("/docs.html", StringComparison.OrdinalIgnoreCase))
    {
        var query = context.Request.Query;
        var legacyPath = query["path"].ToString();
        var legacyLang = string.Equals(query["lang"].ToString(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "zh";
        context.Response.Redirect(string.IsNullOrEmpty(legacyPath)
            ? "/link.html"
            : BuildDocsUrl(legacyPath, legacyLang));
        return;
    }

    if (!requestPath.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
    {
        await next();
        return;
    }

    var docPath = Uri.UnescapeDataString(requestPath).Replace('\\', '/').Trim('/');
    docPath = docPath[..^3];
    var lang = "zh";
    if (docPath.EndsWith(".en", StringComparison.OrdinalIgnoreCase))
    {
        docPath = docPath[..^3];
        lang = "en";
    }

    if (docPath.Length == 0)
    {
        await next();
        return;
    }

    context.Response.Redirect(BuildDocsUrl(docPath, lang));
});

static string BuildDocsUrl(string docPath, string lang)
    => $"/{(lang == "en" ? "link.en.html" : "link.html")}#/docs?path={Uri.EscapeDataString(docPath)}";

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapDemoEndpoints();
app.MapRemoteInvokeEndpoint();
if (mcpEnabled)
{
    if (mcpAuthEnabled)
    {
        // 仅对 MCP 端点启用鉴权，避免影响站点其他公开接口
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments(mcpPath),
            branch => branch.UseRemoteAuthentication());
    }
    app.MapLiteOrmMcp(mcpPath);
}
app.MapSqlToExprEndpoints();
app.MapExprQueryEndpoints();
app.MapDocsEndpoints();
app.MapControllers();

app.Run();
