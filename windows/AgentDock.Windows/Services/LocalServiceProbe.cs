using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AgentDock.Windows.Models;

namespace AgentDock.Windows.Services;

/// <summary>
/// Strictly loopback-only, read-only health probe for local AI inference &amp; agent servers.
/// Never sends credentials, disables redirects, and uses a strict 1.4s timeout.
/// </summary>
public sealed class LocalServiceProbe : IDisposable
{
    public static readonly IReadOnlyList<LocalServiceEndpoint> DefaultEndpoints = new[]
    {
        new LocalServiceEndpoint { Id = "ollama", Name = "Ollama", Host = "127.0.0.1", Port = 11434, HealthPath = "/api/tags", IsOptional = true },
        new LocalServiceEndpoint { Id = "lmstudio", Name = "LM Studio", Host = "127.0.0.1", Port = 1234, HealthPath = "/v1/models", IsOptional = true },
        new LocalServiceEndpoint { Id = "omlx", Name = "oMLX / OpenAI Local", Host = "127.0.0.1", Port = 8000, HealthPath = "/health", IsOptional = true },
        new LocalServiceEndpoint { Id = "llama", Name = "llama.cpp Server", Host = "127.0.0.1", Port = 8004, HealthPath = "/health", IsOptional = true },
        new LocalServiceEndpoint { Id = "firecrawl", Name = "Firecrawl Local", Host = "127.0.0.1", Port = 3002, HealthPath = "/health", IsOptional = true },
        new LocalServiceEndpoint { Id = "hermes", Name = "Hermes Gateway", Host = "127.0.0.1", Port = 9120, HealthPath = "/api/health", IsOptional = true },
        new LocalServiceEndpoint { Id = "t3", Name = "T3 Service", Host = "127.0.0.1", Port = 3773, HealthPath = "/", IsOptional = true },
        new LocalServiceEndpoint { Id = "comfyui", Name = "ComfyUI", Host = "127.0.0.1", Port = 8188, HealthPath = "/system_stats", IsOptional = true }
    };

    private static readonly HashSet<string> AllowedLoopbackHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "127.0.0.1",
        "localhost",
        "::1"
    };

    private readonly HttpClient _httpClient;

    public LocalServiceProbe()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseDefaultCredentials = false
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromMilliseconds(1400)
        };
    }

    public async Task<List<LocalServiceStatus>> ProbeAllAsync(IEnumerable<LocalServiceEndpoint>? customEndpoints = null, CancellationToken ct = default)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var targets = new List<LocalServiceEndpoint>();

        foreach (LocalServiceEndpoint ep in DefaultEndpoints)
        {
            if (seen.Add(ep.Id)) targets.Add(ep);
        }

        if (customEndpoints is not null)
        {
            foreach (LocalServiceEndpoint ep in customEndpoints)
            {
                if (seen.Add(ep.Id)) targets.Add(ep);
            }
        }

        Task<LocalServiceStatus>[] tasks = targets.Select(ep => ProbeOneAsync(ep, ct)).ToArray();
        LocalServiceStatus[] results = await Task.WhenAll(tasks).ConfigureAwait(false);
        return results.ToList();
    }

    private async Task<LocalServiceStatus> ProbeOneAsync(LocalServiceEndpoint endpoint, CancellationToken ct)
    {
        string host = (endpoint.Host ?? string.Empty).Trim();
        string path = (endpoint.HealthPath ?? "/").Trim();

        if (!AllowedLoopbackHosts.Contains(host)
            || endpoint.Port is < 1 or > 65535
            || !path.StartsWith('/')
            || path.Contains('\r')
            || path.Contains('\n'))
        {
            return new LocalServiceStatus
            {
                Endpoint = endpoint,
                State = ServiceHealthState.Unreachable,
                Detail = "只允許本機端點",
                CheckedAt = DateTimeOffset.Now
            };
        }

        string formattedHost = host == "::1" ? "[::1]" : host;
        if (!Uri.TryCreate($"http://{formattedHost}:{endpoint.Port}{path}", UriKind.Absolute, out Uri? uri))
        {
            return new LocalServiceStatus
            {
                Endpoint = endpoint,
                State = ServiceHealthState.Stopped,
                Detail = "無效端點",
                CheckedAt = DateTimeOffset.Now
            };
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, uri);
            using HttpResponseMessage resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            int code = (int)resp.StatusCode;

            return code switch
            {
                >= 200 and <= 299 => new LocalServiceStatus
                {
                    Endpoint = endpoint,
                    State = ServiceHealthState.Healthy,
                    Detail = $":{endpoint.Port} · 正常",
                    CheckedAt = DateTimeOffset.Now
                },
                (int)HttpStatusCode.Unauthorized or (int)HttpStatusCode.Forbidden => new LocalServiceStatus
                {
                    Endpoint = endpoint,
                    State = ServiceHealthState.ReachableAuthRequired,
                    Detail = $":{endpoint.Port} · 可達（需驗證）",
                    CheckedAt = DateTimeOffset.Now
                },
                >= 300 and <= 399 => new LocalServiceStatus
                {
                    Endpoint = endpoint,
                    State = ServiceHealthState.Healthy,
                    Detail = $":{endpoint.Port} · 運行中",
                    CheckedAt = DateTimeOffset.Now
                },
                _ => new LocalServiceStatus
                {
                    Endpoint = endpoint,
                    State = ServiceHealthState.Unreachable,
                    Detail = $":{endpoint.Port} · HTTP {code}",
                    CheckedAt = DateTimeOffset.Now
                }
            };
        }
        catch
        {
            return new LocalServiceStatus
            {
                Endpoint = endpoint,
                State = ServiceHealthState.Stopped,
                Detail = $":{endpoint.Port} · 已停止",
                CheckedAt = DateTimeOffset.Now
            };
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
