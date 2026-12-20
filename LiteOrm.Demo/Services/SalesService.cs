using System.ComponentModel;
using LiteOrm.Common;
using LiteOrm.Demo.Models;
using LiteOrm.Service;

namespace LiteOrm.Demo.Services;

[Service]
[ServicePermission(true)]
[Description("销售业务服务：支持 SalesRecord 按月分表写入与 SalesRecordView 关联视图查询。")]
public interface ISalesService :
    IEntityServiceAsync<SalesRecord>,
    IEntityViewServiceAsync<SalesRecordView>
{
}

[AutoRegister(Lifetime = Lifetime.Scoped)]
public class SalesService(IServiceProvider serviceProvider) : EntityService<SalesRecord, SalesRecordView>(serviceProvider), ISalesService
{
}
