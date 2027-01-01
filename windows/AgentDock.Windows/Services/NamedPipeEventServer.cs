using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace AgentDock.Windows.Services;

public sealed class IncomingHookEvent
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("source")]
    public string? Source { get; set; }

    [JsonPropertyName("appBundleID")]
    public string? AppBundleId { get; set; }

    [JsonPropertyName("appId")]
    public string? AppId { get; set; }

    [JsonPropertyName("appName")]
    public string? AppName { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("subtitle")]
    public string? Subtitle { get; set; }

    [JsonPropertyName("environment")]
    public string? Environment { get; set; }

    [JsonPropertyName("event")]
    public string Event { get; set; } = string.Empty;

    [JsonPropertyName("routeURL")]
    public string? RouteUrl { get; set; }

    [JsonPropertyName("outputFilePath")]
    public string? OutputFilePath { get; set; }

    [JsonPropertyName("watched")]
    public bool? Watched { get; set; }
}

/// <summary>
/// Local Windows Named Pipe hook bus secured strictly to the current user's Windows SID.
/// Listens on \\.\pipe\AgentDockEvents with non-blocking bounded line reads (250ms deadline, 16 KB max).
/// </summary>
public sealed class NamedPipeEventServer : IDisposable
{
    private const int MaxPayloadBytes = 16_384;
    private const int ClientReadTimeoutMs = 250;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private CancellationTokenSource? _cts;
    private Task? _listenLoopTask;

    public string PipeName { get; }
    public string PipeFullPath => $@"\\.\pipe\{PipeName}";

    public event Action<IncomingHookEvent>? EventReceived;
    public event Action<bool>? ListenStateChanged;

    public NamedPipeEventServer()
    {
        string? envPipe = Environment.GetEnvironmentVariable("AGENTDOCK_PIPE_NAME");
        PipeName = string.IsNullOrWhiteSpace(envPipe) ? "AgentDockEvents" : envPipe.Trim();
    }

    public void Start()
    {
        Stop();
        var cts = new CancellationTokenSource();
        _cts = cts;
        _listenLoopTask = Task.Run(() => ListenLoopAsync(cts.Token), cts.Token);
    }

    public void Stop()
    {
        CancellationTokenSource? old = Interlocked.Exchange(ref _cts, null);
        if (old is not null)
        {
            try { old.Cancel(); } catch { }
            old.Dispose();
        }
        ListenStateChanged?.Invoke(false);
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        PipeSecurity security = BuildCurrentUserOnlyPipeSecurity();
        bool notifiedListening = false;

        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream? server = null;
            try
            {
                server = NamedPipeServerStreamAcl.Create(
                    PipeName,
                    PipeDirection.In,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    inBufferSize: MaxPayloadBytes,
                    outBufferSize: 0,
                    pipeSecurity: security);

                if (!notifiedListening)
                {
                    notifiedListening = true;
                    ListenStateChanged?.Invoke(true);
                }

                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);

                // Handle connected client concurrently so listener immediately accepts the next hook
                NamedPipeServerStream connected = server;
                server = null;
                _ = Task.Run(() => HandleClientAsync(connected, ct), CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                server?.Dispose();
                break;
            }
            catch
            {
                server?.Dispose();
                if (notifiedListening)
                {
                    notifiedListening = false;
                    ListenStateChanged?.Invoke(false);
                }
                try
                {
                    await Task.Delay(500, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        ListenStateChanged?.Invoke(false);
    }

    private async Task HandleClientAsync(NamedPipeServerStream pipe, CancellationToken serverCt)
    {
        await using (pipe)
        {
            using var readCts = CancellationTokenSource.CreateLinkedTokenSource(serverCt);
            readCts.CancelAfter(ClientReadTimeoutMs);

            var buffer = new byte[4096];
            using var ms = new MemoryStream();

            try
            {
                while (ms.Length < MaxPayloadBytes)
                {
                    int maxRead = (int)Math.Min(buffer.Length, MaxPayloadBytes - ms.Length);
                    int n = await pipe.ReadAsync(buffer.AsMemory(0, maxRead), readCts.Token).ConfigureAwait(false);
                    if (n <= 0) break;

                    ms.Write(buffer, 0, n);
                    if (Array.IndexOf(buffer, (byte)'\n', 0, n) >= 0)
                    {
                        break;
                    }
                }
            }
            catch
            {
                // Bounded timeout or disconnect - still parse any complete lines received
            }

            if (ms.Length == 0) return;

            string text = Encoding.UTF8.GetString(ms.ToArray());
            string[] lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (string line in lines)
            {
                try
                {
                    IncomingHookEvent? evt = JsonSerializer.Deserialize<IncomingHookEvent>(line, JsonOptions);
                    if (evt is not null && !string.IsNullOrWhiteSpace(evt.Event))
                    {
                        EventReceived?.Invoke(evt);
                    }
                }
                catch
                {
                    // Drop malformed JSON safely
                }
            }
        }
    }

    private static PipeSecurity BuildCurrentUserOnlyPipeSecurity()
    {
        var security = new PipeSecurity();
        SecurityIdentifier? currentSid = WindowsIdentity.GetCurrent().User;
        if (currentSid is not null)
        {
            security.AddAccessRule(new PipeAccessRule(
                currentSid,
                PipeAccessRights.FullControl,
                AccessControlType.Allow));
        }
        return security;
    }

    public void Dispose()
    {
        Stop();
    }
}
