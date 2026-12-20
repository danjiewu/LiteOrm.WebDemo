using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.Demo.Models;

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

[Description("部门视图：通过 ForeignColumn 自动关联上级部门与负责人名称。")]
public class DepartmentView : Department
{
    [Description("上级部门名称（自关联）。")]
    [ForeignColumn("Parent", Property = nameof(Name))]
    public string? ParentName { get; set; }

    [Description("部门负责人用户名。")]
    [ForeignColumn(typeof(User), Property = nameof(User.UserName))]
    public string? ManagerName { get; set; }
}
