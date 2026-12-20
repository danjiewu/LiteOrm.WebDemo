namespace LiteOrm.Demo.Infrastructure;

public enum McpPolicyMode
{
    ReadOnly = 0,
    ReadWrite = 1,
    Full = 2
}

/// <summary>
/// 运行期 MCP 工具策略。LiteOrm 8.2.8 使用 ToolFilter 控制工具暴露与网关调用守卫，
/// 这里让 ToolFilter 读取本状态，从而在页面上实时切换只读 / 读写 / 全部策略。
/// </summary>
public sealed class McpPolicyState
{
    private static readonly HashSet<string> WriteTools = new(StringComparer.Ordinal)
    {
        "liteorm_insert",
        "liteorm_update",
        "liteorm_delete",
        "liteorm_update_where",
        "liteorm_service_invoke"
    };

    private int _mode;

    public McpPolicyState(IConfiguration configuration)
    {
        var configured = configuration["Mcp:Policy"];
        _mode = (int)(Enum.TryParse<McpPolicyMode>(configured, true, out var mode) ? mode : McpPolicyMode.Full);
    }

    public McpPolicyMode Mode => (McpPolicyMode)Volatile.Read(ref _mode);

    public void SetMode(McpPolicyMode mode) => Volatile.Write(ref _mode, (int)mode);

    public bool IsAllowed(string toolName) => Mode switch
    {
        McpPolicyMode.ReadOnly => !WriteTools.Contains(toolName),
        McpPolicyMode.ReadWrite => !string.Equals(toolName, "liteorm_service_invoke", StringComparison.Ordinal),
        _ => true
    };

    public object Describe() => new
    {
        mode = Mode.ToString(),
        value = (int)Mode,
        label = Label(Mode),
        description = Description(Mode),
        allowedGuardedTools = WriteTools.Where(IsAllowed).OrderBy(n => n).ToArray(),
        deniedGuardedTools = WriteTools.Where(n => !IsAllowed(n)).OrderBy(n => n).ToArray(),
        modes = Enum.GetValues<McpPolicyMode>().Select(m => new
        {
            mode = m.ToString(),
            value = (int)m,
            label = Label(m),
            description = Description(m)
        }).ToArray()
    };

    public static string Label(McpPolicyMode mode) => mode switch
    {
        McpPolicyMode.ReadOnly => "只读模式",
        McpPolicyMode.ReadWrite => "读写模式",
        _ => "全部能力"
    };

    public static string Description(McpPolicyMode mode) => mode switch
    {
        McpPolicyMode.ReadOnly => "仅放行元数据、Expr 校验、查询与自定义只读工具；写工具和 liteorm_service_invoke 不暴露且拒绝调用。",
        McpPolicyMode.ReadWrite => "放行 insert / update / delete / update_where；仍拒绝 liteorm_service_invoke。",
        _ => "放行全部内置工具（含 liteorm_service_invoke）与自定义工具，适合本地演示。"
    };
}
