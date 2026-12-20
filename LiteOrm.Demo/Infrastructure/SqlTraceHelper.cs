using LiteOrm;

namespace LiteOrm.Demo.Infrastructure;

public static class SqlTraceHelper
{
    public static void Reset() => SessionManager.Current?.Reset();

    public static List<string> GetLatestSql(int maxCount = 8)
    {
        var sql = SessionManager.Current?.SqlStack ?? Array.Empty<string>();
        return sql.Reverse().Take(maxCount).ToList();
    }
}
