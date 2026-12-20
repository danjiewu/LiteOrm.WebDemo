using System.ComponentModel;
using System.Text.Json.Nodes;
using LiteOrm.Common;

namespace LiteOrm.Demo.Models;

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
    [PropertyOrder(After = nameof(DeptId))]
    public int Age { get; set; }

    [Description("创建时间。")]
    [Column("CreateTime")]
    public DateTime CreateTime { get; set; }

    [Description("所属部门编号。")]
    [Column("DeptId")]
    [ForeignType(typeof(Department), Alias = "Dept")]
    public int? DeptId { get; set; }

    [Description("扩展信息，以 JSON 文本存储并通过 JsonNodeConverter 读写。")]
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
