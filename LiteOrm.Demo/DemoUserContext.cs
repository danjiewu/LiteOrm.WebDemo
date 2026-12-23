using System.Security.Claims;
using System.Security.Principal;
using LiteOrm.Service;

namespace LiteOrm.Demo;

/// <summary>
/// 当前用户上下文：携带有效 API Key 的请求使用真实身份，其余（如种子数据初始化）使用内置演示主体。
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
