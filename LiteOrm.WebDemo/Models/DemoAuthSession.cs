using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.WebDemo.Models;

[Description("登录会话表")]
[Table("DemoAuthSessions")]
public class DemoAuthSession : ObjectBase
{
    [Description("会话编号")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [Description("访问令牌")]
    [Column("Token")]
    public string Token { get; set; } = string.Empty;

    [Description("用户编号")]
    [Column("UserId")]
    [ForeignType(typeof(DemoUser), Alias = "User")]
    public int UserId { get; set; }

    [Description("创建时间")]
    [Column("CreatedTime")]
    public DateTime CreatedTime { get; set; }

    [Description("过期时间")]
    [Column("ExpiresAt")]
    public DateTime ExpiresAt { get; set; }

    [Description("撤销时间")]
    [Column("RevokedTime")]
    public DateTime? RevokedTime { get; set; }
}
