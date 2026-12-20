using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.Demo.Models;

[Description("订单审计表：与订单写入处于同一事务，用于演示声明式事务提交与回滚。")]
[Table("OrderAudits")]
public class OrderAudit : ObjectBase
{
    [Description("审计记录主键（自增）。")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    [Description("关联订单编号。")]
    [Column("OrderId")]
    public long OrderId { get; set; }

    [Description("关联订单号。")]
    [Column("OrderNo")]
    public string OrderNo { get; set; } = string.Empty;

    [Description("动作：Created / StatusChanged。")]
    [Column("Action")]
    public string Action { get; set; } = string.Empty;

    [Description("审计明细。")]
    [Column("Detail")]
    public string? Detail { get; set; }

    [Description("记录时间。")]
    [Column("CreatedTime")]
    public DateTime CreatedTime { get; set; }
}
