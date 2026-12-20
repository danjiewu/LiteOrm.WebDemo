using System.ComponentModel;
using LiteOrm.Common;
using LiteOrm.Demo.Models;
using LiteOrm.Service;

namespace LiteOrm.Demo.Services;

[Service]
[ServicePermission(true)]
[Description("用户业务服务：提供 User / UserView 的异步 CRUD 与按用户名查询，可通过 MCP 服务目录查看。")]
public interface IUserService :
    IEntityServiceAsync<User>,
    IEntityViewServiceAsync<UserView>
{
    [Description("按用户名查询用户视图（包含部门与上级部门名称）。")]
    Task<UserView?> GetByUserNameAsync([Description("用户名")] string userName, CancellationToken cancellationToken = default);
}

[AutoRegister(Lifetime = Lifetime.Scoped)]
public class UserService(IServiceProvider serviceProvider) : EntityService<User, UserView>(serviceProvider), IUserService
{
    public async Task<UserView?> GetByUserNameAsync(string userName, CancellationToken cancellationToken = default) =>
        await SearchOneAsync(Expr.Prop(nameof(User.UserName)) == userName, cancellationToken: cancellationToken);
}

[Service]
[ServicePermission(true)]
[Description("部门业务服务：提供 Department / DepartmentView 的异步 CRUD。")]
public interface IDepartmentService :
    IEntityServiceAsync<Department>,
    IEntityViewServiceAsync<DepartmentView>
{
}

[AutoRegister(Lifetime = Lifetime.Scoped)]
public class DepartmentService(IServiceProvider serviceProvider) : EntityService<Department, DepartmentView>(serviceProvider), IDepartmentService
{
}
