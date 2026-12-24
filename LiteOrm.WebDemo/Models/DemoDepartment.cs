using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.WebDemo.Models;

[DisplayName("部门")]
[Description("部门表")]
[Table("DemoDepartments")]
public class DemoDepartment : ObjectBase
{
    [DisplayName("编号")]
    [Description("部门编号")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [DisplayName("名称")]
    [Description("部门名称")]
    [Column("Name")]
    public string Name { get; set; } = string.Empty;

    [DisplayName("编码")]
    [Description("部门编码")]
    [Column("Code")]
    public string Code { get; set; } = string.Empty;
}
