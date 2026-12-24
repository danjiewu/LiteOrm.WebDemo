using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.SqlToExpr;

public enum SqlDialect
{
    [Description("SQLite")]
    SQLite,
    [Description("SQL Server")]
    SqlServer,
    [Description("MySQL")]
    MySql,
    [Description("PostgreSQL")]
    PostgreSql,
    [Description("Oracle")]
    Oracle
}

internal static class SqlDialectExtensions
{
    public static ISqlBuilder GetSqlBuilder(this SqlDialect dialect)
    {
        return dialect switch
        {
            SqlDialect.SqlServer => SqlServerBuilder.Instance,
            SqlDialect.MySql => MySqlBuilder.Instance,
            SqlDialect.PostgreSql => PostgreSqlBuilder.Instance,
            SqlDialect.Oracle => OracleBuilder.Instance,
            _ => SQLiteBuilder.Instance
        };
    }
}