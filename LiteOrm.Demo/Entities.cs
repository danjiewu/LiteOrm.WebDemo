using System.ComponentModel;
using System.Text.Json.Nodes;
using LiteOrm.Common;

namespace LiteOrm.Demo;

[Description("部门表：演示自关联（上级部门）与负责人关联。")]
[Table("Departments")]
public class Department : ObjectBase
{
    [Description("部门主键（自增）。")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    [Description("部门名称。")]
    [Column("Name")]
    public string Name { get; set; } = string.Empty;

    [Description("上级部门编号，指向 Departments.Id。")]
    [Column("ParentId")]
    [ForeignType(typeof(Department), Alias = "Parent")]
    public long? ParentId { get; set; }

    [Description("部门负责人编号，指向 Users.Id。")]
    [Column("ManagerId")]
    [ForeignType(typeof(User))]
    public long? ManagerId { get; set; }
}

[Description("部门视图：自动带出上级部门与负责人名称。")]
public class DepartmentView : Department
{
    [Description("上级部门名称（自关联）。")]
    [ForeignColumn("Parent", Property = nameof(Name))]
    public string? ParentName { get; set; }

    [Description("部门负责人用户名。")]
    [ForeignColumn(typeof(User), Property = nameof(User.UserName))]
    public string? ManagerName { get; set; }
}

[Description("用户表：演示外键关联、复合索引与 JsonNode 列读写。")]
[Table("Users")]
[TableIndex(nameof(DeptId), nameof(Age), Name = "IX_Users_Dept_Age")]
[TableJoin("Dept", typeof(Department), nameof(Department.ParentId), Alias = "Parent")]
public class User : ObjectBase
{
    [Description("用户主键（自增）。")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("用户名。")]
    [Column("UserName")]
    public string? UserName { get; set; }

    [Description("年龄。")]
    [Column("Age")]
    public int Age { get; set; }

    [Description("创建时间。")]
    [Column("CreateTime")]
    public DateTime CreateTime { get; set; }

    [Description("所属部门编号。")]
    [Column("DeptId")]
    [ForeignType(typeof(Department), Alias = "Dept")]
    public int? DeptId { get; set; }

    [Description("扩展信息，以 JSON 文本存储。")]
    [Column("Info")]
    public JsonNode? Info { get; set; }
}

[Description("用户视图：自动带出所属部门与上级部门名称。")]
public class UserView : User
{
    [Description("所属部门名称。")]
    [ForeignColumn("Dept", Property = nameof(Department.Name))]
    public string? DeptName { get; set; }

    [Description("上级部门名称。")]
    [ForeignColumn("Parent", Property = nameof(Department.Name))]
    public string? ParentDeptName { get; set; }
}

[Description("订单表：MCP 数据访问的核心实体。")]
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
