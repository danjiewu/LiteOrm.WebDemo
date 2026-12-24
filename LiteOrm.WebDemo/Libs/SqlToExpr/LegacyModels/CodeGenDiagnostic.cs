using System;
using System.ComponentModel;

namespace LiteOrm.SqlToExpr;

public enum CodeGenDiagnosticSeverity
{
    [Description("信息")]
    Info,
    [Description("警告")]
    Warning,
    [Description("错误")]
    Error
}

public sealed class CodeGenDiagnostic
{
    public CodeGenDiagnostic(CodeGenDiagnosticSeverity severity, string message, string? hint = null, string? sqlFragment = null)
    {
        Severity = severity;
        Message = message ?? throw new ArgumentNullException(nameof(message));
        Hint = hint;
        SqlFragment = sqlFragment;
    }

    public CodeGenDiagnosticSeverity Severity { get; }

    public string Message { get; }

    public string? Hint { get; }

    public string? SqlFragment { get; }
}