using System.Security.Claims;
using System.Security.Principal;
using LiteOrm.Service;

namespace LiteOrm.Demo.Infrastructure;

/// <summary>
/// LiteOrm 8.2.8 的 [ServicePermission] 校验默认 fail-closed。
/// 演示站点中：携带有效 MCP API Key 的请求使用真实 HttpContext.User；
/// 公开的演示页面 API 与启动种子数据则使用内置演示主体，方便本地直接体验写入与事务。
/// </summary>
public sealed class DemoUserContext(IHttpContextAccessor accessor) : IUserContext
{
    private static readonly ClaimsPrincipal DemoPrincipal = new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.Name, "liteorm-demo"),
        new Claim(ClaimTypes.Role, "LiteOrmUser")
    ], "LiteOrm.Demo"));

    public IPrincipal? UserPrincipal
    {
        get
        {
            var user = accessor.HttpContext?.User;
            return user?.Identity?.IsAuthenticated == true ? user : DemoPrincipal;
        }
    }
}
