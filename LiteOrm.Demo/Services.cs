using LiteOrm.Common;
using LiteOrm.DependencyInjection;
using LiteOrm.Service;

namespace LiteOrm.Demo;

// 注册通用实体服务，供 LiteOrm MCP 网关按实体类型解析。
[AutoRegister(Lifetime = Lifetime.Scoped)]
public class DepartmentStore(IServiceProvider serviceProvider) : EntityService<Department, DepartmentView>(serviceProvider);

[AutoRegister(Lifetime = Lifetime.Scoped)]
public class UserStore(IServiceProvider serviceProvider) : EntityService<User, UserView>(serviceProvider);

[AutoRegister(Lifetime = Lifetime.Scoped)]
public class OrderStore(IServiceProvider serviceProvider) : EntityService<Order, OrderView>(serviceProvider);
