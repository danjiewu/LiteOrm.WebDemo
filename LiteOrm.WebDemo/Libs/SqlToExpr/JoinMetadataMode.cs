using System.ComponentModel;

namespace LiteOrm.SqlToExpr;

public enum JoinMetadataMode
{
    [Description("按 ForeignType 特性推断连接关系")]
    ForeignType,
    [Description("按 TableJoin 特性推断连接关系")]
    TableJoin
}