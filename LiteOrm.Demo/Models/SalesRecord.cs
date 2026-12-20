using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.Demo.Models;

[Description("销售记录表：实现 IArged 按月分表（Sales_yyyyMM），演示分表路由与 AutoExpand 关联。")]
[Table("Sales_{0}")]
public class SalesRecord : ObjectBase, IArged
{
    [Description("销售记录主键（自增）。")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("产品编号。")]
    [Column("ProductId")]
    public int ProductId { get; set; }

    [Description("产品名称。")]
    [Column("ProductName")]
    public string ProductName { get; set; } = string.Empty;

    [Description("销售金额。")]
    [Column("Amount", AllowNull = false)]
    public int Amount { get; set; }

    [Description("销售时间，也是分表参数 yyyyMM 的来源。")]
    [Column("SaleTime", AllowNull = false)]
    public DateTime SaleTime { get; set; }

    [Description("发货时间。")]
    [Column("ShipTime")]
    public DateTime? ShipTime { get; set; }

    [Description("销售员编号，指向 Users.Id。")]
    [Column("SalesUserId")]
    [ForeignType(typeof(User), AutoExpand = true)]
    public long SalesUserId { get; set; }

    public string[] TableArgs => [SaleTime.ToString("yyyyMM")];
}

[Description("销售记录视图：自动展开 User → Department 关联，带出销售员与部门名称。")]
public class SalesRecordView : SalesRecord
{
    [Description("销售员用户名。")]
    [ForeignColumn(typeof(User))]
    public string? UserName { get; set; }

    [Description("销售员所属部门名称（通过 User 展开后的 Dept 关联读取）。")]
    [ForeignColumn("Dept", Property = nameof(Department.Name))]
    public string? DepartmentName { get; set; }
}

public class SalesWindowView
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Amount { get; set; }
    public DateTime SaleTime { get; set; }
    public int RunningTotal { get; set; }
    public int ProductTotal { get; set; }
}
