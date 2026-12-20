using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace LiteOrm.Demo.Infrastructure;

public sealed class McpProxyResponse
{
    public int StatusCode { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public double ElapsedMs { get; set; }
    public string RawBody { get; set; } = string.Empty;
    public JsonElement? Json { get; set; }
    public bool AuthSent { get; set; }
    public string? SessionId { get; set; }
    public bool IsSse { get; set; }
}

public sealed class McpSession
{
    public string ProtocolVersion { get; set; } = "2025-06-18";
    public string? SessionId { get; set; }
}

/// <summary>
/// 通过本机回环地址真实调用 /mcp（Streamable HTTP）端点，
/// 让前端看到的是完整 MCP JSON-RPC 协议往返，而不是绕过协议直接调用服务。
/// </summary>
public sealed class McpProxy(HttpClient httpClient, IConfiguration configuration)
{
    public async Task<McpProxyResponse> SendRawAsync(
        HttpContext context,
        JsonElement payload,
        bool includeAuth,
        McpSession? session,
        CancellationToken cancellationToken)
    {
        var endpoint = ResolveEndpoint(context);
        var method = payload.TryGetProperty("method", out var methodElement) && methodElement.ValueKind == JsonValueKind.String
            ? methodElement.GetString()
            : null;
        var authEnabled = configuration.GetSection("Mcp:Auth").GetValue("Enabled", true);
        var apiKeyHeader = configuration["Mcp:Auth:ApiKeyHeader"] ?? "X-Api-Key";
        var apiKey = configuration["Mcp:Auth:ApiKey"];

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(payload.GetRawText(), Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");

        var authSent = includeAuth && authEnabled && !string.IsNullOrWhiteSpace(apiKey);
        if (authSent)
        {
            request.Headers.TryAddWithoutValidation(apiKeyHeader, apiKey);
        }

        if (session is not null && !string.Equals(method, "initialize", StringComparison.Ordinal))
        {
            request.Headers.TryAddWithoutValidation("MCP-Protocol-Version", session.ProtocolVersion);
            if (!string.IsNullOrEmpty(session.SessionId))
            {
                request.Headers.TryAddWithoutValidation("Mcp-Session-Id", session.SessionId);
            }
        }

        var sw = Stopwatch.StartNew();
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        sw.Stop();

        var mediaType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
        var sessionId = response.Headers.TryGetValues("Mcp-Session-Id", out var values)
            ? values.FirstOrDefault()
            : null;

        return new McpProxyResponse
        {
            StatusCode = (int)response.StatusCode,
            ContentType = mediaType,
            ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2),
            RawBody = raw,
            Json = ParseBody(raw, mediaType),
            AuthSent = authSent,
            SessionId = sessionId,
            IsSse = mediaType.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase)
        };
    }

    /// <summary>
    /// 完成 initialize + notifications/initialized 握手，返回协议版本与会话信息。
    /// </summary>
    public async Task<(McpSession? Session, McpProxyResponse? Error, JsonElement? InitializeResult)> InitializeAsync(
        HttpContext context,
        bool includeAuth,
        CancellationToken cancellationToken)
    {
        var initPayload = JsonSerializer.SerializeToElement(new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { },
                clientInfo = new { name = "liteorm-demo-ui", version = "1.0.0" }
            }
        });

        var init = await SendRawAsync(context, initPayload, includeAuth, null, cancellationToken);
        if (init.StatusCode != 200 || init.Json is null)
        {
            return (null, init, null);
        }

        JsonElement? initializeResult = null;
        var protocolVersion = "2025-06-18";
        if (init.Json.Value.TryGetProperty("result", out var result))
        {
            initializeResult = result.Clone();
            if (result.TryGetProperty("protocolVersion", out var pv) && pv.ValueKind == JsonValueKind.String)
            {
                protocolVersion = pv.GetString() ?? protocolVersion;
            }
        }

        var session = new McpSession { ProtocolVersion = protocolVersion, SessionId = init.SessionId };

        // 标准 MCP 握手通知；无状态服务端可能返回 202/空响应，失败不影响后续工具调用
        var initializedPayload = JsonSerializer.SerializeToElement(new
        {
            jsonrpc = "2.0",
            method = "notifications/initialized"
        });
        try
        {
            await SendRawAsync(context, initializedPayload, includeAuth, session, cancellationToken);
        }
        catch
        {
            // ignore notification failure
        }

        return (session, null, initializeResult);
    }

    public async Task<JsonElement> CallRpcAsync(
        HttpContext context,
        string method,
        object? parameters,
        int id,
        McpSession? session,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToElement(new
        {
            jsonrpc = "2.0",
            id,
            method,
            @params = parameters ?? new { }
        });
        var response = await SendRawAsync(context, payload, true, session, cancellationToken);
        if (response.Json is null)
        {
            throw new InvalidOperationException($"MCP endpoint returned HTTP {response.StatusCode}: {Truncate(response.RawBody, 300)}");
        }

        var root = response.Json.Value;
        if (root.TryGetProperty("error", out var error))
        {
            throw new InvalidOperationException(error.GetRawText());
        }

        return root.TryGetProperty("result", out var result) ? result.Clone() : default;
    }

    public string ResolveEndpoint(HttpContext context)
    {
        var configured = configuration["Mcp:SelfBaseUrl"];
        var baseUrl = string.IsNullOrWhiteSpace(configured)
            ? $"{context.Request.Scheme}://{context.Request.Host}"
            : configured.TrimEnd('/');
        var path = configuration["Mcp:Path"] ?? "/mcp";
        return baseUrl + "/" + path.TrimStart('/');
    }

    private static JsonElement? ParseBody(string raw, string mediaType)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        if (mediaType.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase))
        {
            var events = new List<string>();
            var dataLines = new List<string>();
            foreach (var line in raw.Replace("\r\n", "\n").Split('\n'))
            {
                if (line.StartsWith("data:", StringComparison.Ordinal))
                {
                    dataLines.Add(line[5..].TrimStart());
                }
                else if (line.Length == 0 && dataLines.Count > 0)
                {
                    events.Add(string.Join("\n", dataLines));
                    dataLines.Clear();
                }
            }
            if (dataLines.Count > 0) events.Add(string.Join("\n", dataLines));

            foreach (var item in events)
            {
                try
                {
                    using var doc = JsonDocument.Parse(item);
                    return doc.RootElement.Clone();
                }
                catch (JsonException)
                {
                    // 继续尝试下一个事件
                }
            }
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max] + "…";
}
