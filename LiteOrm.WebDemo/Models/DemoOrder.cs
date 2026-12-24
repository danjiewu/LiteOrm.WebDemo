using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.WebDemo.Models;

[DisplayName("订单")]
[Description("订单表")]
[Table("DemoOrders")]
[TableJoin("Creator", typeof(DemoDepartment), nameof(DemoUser.DepartmentId), Alias = "CreatorDept", JoinType = TableJoinType.Left)]
public class DemoOrder : ObjectBase
{
    [DisplayName("编号")]
    [Description("订单编号")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [DisplayName("订单号")]
    [Description("订单号")]
    [Column("OrderNo")]
    public string OrderNo { get; set; } = string.Empty;

    [DisplayName("客户名称")]
    [Description("客户名称")]
    [Column("CustomerName")]
    public string CustomerName { get; set; } = string.Empty;

    [DisplayName("产品名称")]
    [Description("产品名称")]
    [Column("ProductName")]
    public string ProductName { get; set; } = string.Empty;

    [DisplayName("数量")]
    [Description("数量")]
    [Column("Quantity")]
    public int Quantity { get; set; }

    [DisplayName("单价")]
    [Description("单价")]
    [Column("UnitPrice")]
    public decimal UnitPrice { get; set; }

    [DisplayName("总金额")]
    [Description("总金额")]
    [Column("TotalAmount")]
    public decimal TotalAmount { get; set; }

    [DisplayName("状态")]
    [Description("订单状态")]
    [Column("Status")]
    public DemoOrderStatuses Status { get; set; } = DemoOrderStatuses.Pending;

    [DisplayName("备注")]
    [Description("备注")]
    [Column("Note")]
    public string? Note { get; set; }

    [DisplayName("创建时间")]
    [Description("创建时间")]
    [Column("CreatedTime")]
    public DateTime CreatedTime { get; set; }

    [DisplayName("更新时间")]
    [Description("更新时间")]
    [Column("UpdatedTime")]
    public DateTime UpdatedTime { get; set; }

    [DisplayName("创建人编号")]
    [Description("创建人用户编号")]
    [Column("CreatedByUserId")]
    [ForeignType(typeof(DemoUser), Alias = "Creator")]
    public int CreatedByUserId { get; set; }
}

[Description("订单视图")]
public class DemoOrderView : DemoOrder
{
    [DisplayName("创建人")]
    [Description("创建人显示名称")]
    [ForeignColumn("Creator", Property = nameof(DemoUser.DisplayName))]
    public string? CreatedByUserName { get; set; }

    [DisplayName("创建人登录名")]
    [Description("创建人登录名")]
    [ForeignColumn("Creator", Property = nameof(DemoUser.UserName))]
    public string? CreatedByLoginName { get; set; }

    [DisplayName("部门")]
    [Description("创建人所属部门名称")]
    [ForeignColumn("CreatorDept", Property = nameof(DemoDepartment.Name))]
    public string? DepartmentName { get; set; }
}

public enum DemoOrderStatuses
{
    [Description("待付款")]
    Pending,
    [Description("已付款")]
    Paid,
    [Description("已发货")]
    Shipped,
    [Description("已完成")]
    Completed,
    [Description("已取消")]
    Cancelled
}
