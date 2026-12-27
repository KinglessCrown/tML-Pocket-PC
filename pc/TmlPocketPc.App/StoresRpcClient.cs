using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace TmlPocketPc.App;

public sealed class StoresRpcClient : IAsyncDisposable
{
    private readonly string _daemonExe;
    private readonly string _rootDir;
    private readonly string _secret;
    private readonly string _socketPath;
    private System.Diagnostics.Process? _process;

    public StoresRpcClient(string daemonExe, string rootDir)
    {
        _daemonExe = daemonExe;
        _rootDir = Path.GetFullPath(rootDir);
        _secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var sockDir = Path.Combine(_rootDir, "run");
        Directory.CreateDirectory(sockDir);
        _socketPath = Path.Combine(sockDir, $"stores-{Environment.ProcessId}.sock");
    }

    public async Task EnsureStartedAsync(Action<string>? log = null, CancellationToken ct = default)
    {
        if (_process is { HasExited: false } && File.Exists(_socketPath + ".ready"))
            return;

        if (!File.Exists(_daemonExe))
            throw new FileNotFoundException("MobileLauncher.Stores daemon not found.", _daemonExe);

        try { if (File.Exists(_socketPath)) File.Delete(_socketPath); } catch { }
        try { if (File.Exists(_socketPath + ".ready")) File.Delete(_socketPath + ".ready"); } catch { }

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = _daemonExe,
            WorkingDirectory = Path.GetDirectoryName(_daemonExe)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add(_rootDir);
        psi.ArgumentList.Add(_secret);
        psi.ArgumentList.Add(_socketPath);

        _process = System.Diagnostics.Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start MobileLauncher.Stores.");
        _process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) log?.Invoke("[Stores ERR] " + e.Data); };
        _process.BeginErrorReadLine();

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!File.Exists(_socketPath + ".ready"))
        {
            ct.ThrowIfCancellationRequested();
            if (_process.HasExited)
                throw new InvalidOperationException($"MobileLauncher.Stores exited early (code {_process.ExitCode}).");
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Timed out waiting for MobileLauncher.Stores IPC socket.");
            await Task.Delay(100, ct);
        }
    }

    public Task<JsonObject> CallAsync(string method, JsonObject? parameters = null, CancellationToken ct = default) =>
        CallStreamingAsync(method, parameters, transferId: null, onProgress: null, ct);

    public async Task<JsonObject> CallStreamingAsync(
        string method,
        JsonObject? parameters,
        string? transferId,
        Action<string, int>? onProgress,
        CancellationToken ct = default)
    {
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(_socketPath), ct);

        await using var stream = new NetworkStream(socket, ownsSocket: true);
        using var reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

        var req = new JsonObject
        {
            ["secret"] = _secret,
            ["method"] = method,
            ["params"] = parameters?.DeepClone() ?? new JsonObject()
        };
        if (!string.IsNullOrWhiteSpace(transferId))
            req["transferId"] = transferId;

        await writer.WriteLineAsync(req.ToJsonString().AsMemory(), ct);

        while (true)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line == null)
                return new JsonObject { ["ok"] = false, ["error"] = "Stores daemon closed connection." };

            var obj = JsonNode.Parse(line)?.AsObject();
            if (obj == null) continue;

            if (obj["event"]?.GetValue<string>() == "progress")
            {
                var msg = obj["message"]?.GetValue<string>() ?? "";
                var pct = obj["progress"]?.GetValue<int>() ?? -1;
                onProgress?.Invoke(msg, pct);
                continue;
            }
            return obj;
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_process is { HasExited: false })
            {
                _process.Kill(entireProcessTree: true);
                await _process.WaitForExitAsync();
            }
        }
        catch { }
        finally
        {
            _process?.Dispose();
            try { if (File.Exists(_socketPath)) File.Delete(_socketPath); } catch { }
            try { if (File.Exists(_socketPath + ".ready")) File.Delete(_socketPath + ".ready"); } catch { }
        }
    }
}
