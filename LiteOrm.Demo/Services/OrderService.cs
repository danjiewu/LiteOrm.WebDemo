using System.ComponentModel;
using LiteOrm.Common;
using LiteOrm.Demo.Models;
using LiteOrm.Service;

namespace LiteOrm.Demo.Services;

[Service]
[ServicePermission(true)]
[Description("订单业务服务：提供 Order 异步写入与 OrderView 关联视图查询，是 MCP 数据工具的主要演示实体。")]
public interface IDemoOrderService :
    IEntityServiceAsync<Order>,
    IEntityViewServiceAsync<OrderView>
{
}

[AutoRegister(Lifetime = Lifetime.Scoped)]
public class DemoOrderService(IServiceProvider serviceProvider) : EntityService<Order, OrderView>(serviceProvider), IDemoOrderService
{
}

[Service]
[ServicePermission(true)]
[Description("订单审计服务：记录订单创建与状态流转。")]
public interface IOrderAuditService :
    IEntityServiceAsync<OrderAudit>,
    IEntityViewServiceAsync<OrderAudit>
{
}

[AutoRegister(Lifetime = Lifetime.Scoped)]
public class OrderAuditService(IServiceProvider serviceProvider) : EntityService<OrderAudit>(serviceProvider), IOrderAuditService
{
}
