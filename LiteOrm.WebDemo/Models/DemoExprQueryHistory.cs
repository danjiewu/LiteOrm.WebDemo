using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.WebDemo.Models;

[Description("表达式查询历史表")]
[Table("DemoExprQueryHistories")]
public class DemoExprQueryHistory : ObjectBase
{
    [Description("记录编号")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("用户编号")]
    [Column("UserId")]
    [ForeignType(typeof(DemoUser), Alias = "User")]
    public int UserId { get; set; }

    [Description("查询表达式 JSON")]
    [Column("ExprJson")]
    public string ExprJson { get; set; } = string.Empty;

    [Description("创建时间")]
    [Column("CreatedTime")]
    public DateTime CreatedTime { get; set; }
}
