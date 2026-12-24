using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.WebDemo.Models;

[Description("用户表")]
[Table("DemoUsers")]
public class DemoUser : ObjectBase
{
    [Description("用户编号")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("登录名")]
    [Column("UserName")]
    public string UserName { get; set; } = string.Empty;

    [Description("显示名称")]
    [Column("DisplayName")]
    public string DisplayName { get; set; } = string.Empty;

    [Description("密码哈希")]
    [Column("PasswordHash")]
    public string PasswordHash { get; set; } = string.Empty;

    [Description("密码盐值")]
    [Column("PasswordSalt")]
    public string PasswordSalt { get; set; } = string.Empty;

    [Description("角色")]
    [Column("Role")]
    public string Role { get; set; } = string.Empty;

    [Description("所属部门编号")]
    [Column("DepartmentId")]
    [ForeignType(typeof(DemoDepartment), Alias = "Dept")]
    public int DepartmentId { get; set; }

    [Description("创建时间")]
    [Column("CreatedTime")]
    public DateTime CreatedTime { get; set; }
}

[Description("用户视图")]
public class DemoUserView : DemoUser
{
    [Description("所属部门名称")]
    [ForeignColumn("Dept", Property = nameof(DemoDepartment.Name))]
    public string? DepartmentName { get; set; }
}
