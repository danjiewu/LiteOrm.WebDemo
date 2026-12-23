using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrmMcpDemo;

// 第 1 步：定义实体。MCP 会自动扫描本程序集中的实体。

[Description("部门表")]
[Table("Departments")]
public class Department
{
    [Description("部门主键")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("部门名称")]
    [Column("Name")]
    public string Name { get; set; } = string.Empty;

    [Description("上级部门编号")]
    [Column("ParentId")]
    [ForeignType(typeof(Department), Alias = "Parent")]
    public int? ParentId { get; set; }
}

[Description("销售人员表")]
[Table("Salespersons")]
public class Salesperson
{
    [Description("销售人员主键")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("销售人员姓名")]
    [Column("Name")]
    public string Name { get; set; } = string.Empty;

    [Description("年龄")]
    [Column("Age")]
    public int Age { get; set; }

    [Description("创建时间")]
    [Column("CreateTime")]
    public DateTime CreateTime { get; set; }

    [Description("所属部门编号")]
    [Column("DeptId")]
    [ForeignType(typeof(Department), Alias = "Dept")]
    public int DeptId { get; set; }
}

[Description("订单表")]
[Table("Orders")]
public class Order
{
    [Description("订单主键")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("订单号")]
    [Column("OrderNo")]
    public string OrderNo { get; set; } = string.Empty;

    [Description("销售员编号")]
    [Column("SalespersonId")]
    [ForeignType(typeof(Salesperson), Alias = "Salesperson", AutoExpand = true)]
    public int SalespersonId { get; set; }

    [Description("订单金额")]
    [Column("Amount")]
    public decimal Amount { get; set; }

    [Description("创建时间")]
    [Column("CreateTime")]
    public DateTime CreateTime { get; set; }
}

[Description("订单视图")]
public class OrderView : Order
{
    [Description("销售人员姓名")]
    [ForeignColumn(typeof(Salesperson), Property = nameof(Salesperson.Name))]
    public string? SalespersonName { get; set; }

    [Description("销售人员所属部门名称")]
    [ForeignColumn(typeof(Department), Property = nameof(Department.Name))]
    public string? DepartmentName { get; set; }
}
