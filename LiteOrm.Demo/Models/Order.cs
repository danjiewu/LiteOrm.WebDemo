using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.Demo.Models;

[Description("订单主表：MCP 数据访问、动态投影、UpdateExpr 与事务演示的核心实体。")]
[Table("Orders")]
[TableIndex(nameof(Status), nameof(CreatedTime), Name = "IX_Orders_Status_Created")]
[TableIndex(nameof(OrderNo), IsUnique = true)]
[TableJoin("Creator", typeof(Department), nameof(User.DeptId), Alias = "CreatorDept", JoinType = TableJoinType.Left)]
public class Order : ObjectBase
{
    [Description("订单主键（自增）。")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    [Description("订单号，唯一索引。")]
    [Column("OrderNo")]
    public string OrderNo { get; set; } = string.Empty;

    [Description("客户名称。")]
    [Column("CustomerName")]
    public string CustomerName { get; set; } = string.Empty;

    [Description("产品名称。")]
    [Column("ProductName")]
    public string ProductName { get; set; } = string.Empty;

    [Description("购买数量。")]
    [Column("Quantity")]
    public int Quantity { get; set; }

    [Description("单价。")]
    [Column("UnitPrice")]
    public decimal UnitPrice { get; set; }

    [Description("订单总金额。")]
    [Column("TotalAmount")]
    public decimal TotalAmount { get; set; }

    [Description("订单状态：0=Pending, 1=Paid, 2=Shipped, 3=Completed, 4=Cancelled。")]
    [Column("Status")]
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    [Description("订单备注。")]
    [Column("Note")]
    public string? Note { get; set; }

    [Description("创建时间。")]
    [Column("CreatedTime")]
    public DateTime CreatedTime { get; set; }

    [Description("更新时间。")]
    [Column("UpdatedTime")]
    public DateTime UpdatedTime { get; set; }

    [Description("创建人编号，指向 Users.Id。")]
    [Column("CreatedByUserId")]
    [ForeignType(typeof(User), Alias = "Creator")]
    public int CreatedByUserId { get; set; }
}

[Description("订单视图：通过 ForeignColumn 自动带出创建人用户名与所属部门名称。")]
public class OrderView : Order
{
    [Description("创建人用户名。")]
    [ForeignColumn("Creator", Property = nameof(User.UserName))]
    public string? CreatedByUserName { get; set; }

    [Description("创建人所属部门名称。")]
    [ForeignColumn("CreatorDept", Property = nameof(Department.Name))]
    public string? DepartmentName { get; set; }
}

public enum OrderStatus
{
    Pending = 0,
    Paid = 1,
    Shipped = 2,
    Completed = 3,
    Cancelled = 4
}
