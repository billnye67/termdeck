using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Photino.NET;
using TermDeck.MacHost;

internal static class Program
{
    private static readonly ConcurrentDictionary<string, ProcessTerminalSession> Sessions = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static PhotinoWindow? Window;
    private static string StatePath => Environment.GetEnvironmentVariable("TERMDECK_STATE_PATH")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TermDeck", "state.json");

    [STAThread]
    public static void Main(string[] args)
    {
        Environment.SetEnvironmentVariable("TERMDECK_MEMORY", "1", EnvironmentVariableTarget.Process);

        var port = FindFreePort();
        var url = $"http://127.0.0.1:{port}";
        using var appCts = new CancellationTokenSource();
        var server = StartServerAsync(port, appCts.Token).GetAwaiter().GetResult();

        Window = new PhotinoWindow()
            .SetTitle("TermDeck")
            .SetUseOsDefaultSize(false)
            .SetSize(new System.Drawing.Size(1480, 900))
            .SetResizable(true)
            .SetContextMenuEnabled(false)
            .SetDevToolsEnabled(false)
            .Center()
            .Load(url + "/index.html");

        Window.WaitForClose();
        appCts.Cancel();
        foreach (var pair in Sessions.ToArray())
            if (Sessions.TryRemove(pair.Key, out var session)) session.DisposeAsync().AsTask().GetAwaiter().GetResult();
        try { server.StopAsync().GetAwaiter().GetResult(); } catch { }
        try { server.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { }
    }

    private static async Task<WebApplication> StartServerAsync(int port, CancellationToken ct)
    {
        var baseDir = AppContext.BaseDirectory;
        var webRoot = Path.Combine(baseDir, "wwwroot");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = baseDir,
            WebRootPath = webRoot
        });
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        var app = builder.Build();
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
        app.MapGet("/health", () => Results.Json(new { ok = true, product = "TermDeck", machine = Environment.MachineName }));

        app.Map("/bridge", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var sendLock = new SemaphoreSlim(1, 1);

            async Task SendAsync(object value)
            {
                if (socket.State != WebSocketState.Open) return;
                var bytes = JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);
                await sendLock.WaitAsync(context.RequestAborted);
                try { await socket.SendAsync(bytes, WebSocketMessageType.Text, true, context.RequestAborted); }
                finally { sendLock.Release(); }
            }

            var receive = new byte[64 * 1024];
            while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(receive, context.RequestAborted);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    ms.Write(receive, 0, result.Count);
                } while (!result.EndOfMessage);
                if (result.MessageType == WebSocketMessageType.Close) break;

                try
                {
                    using var doc = JsonDocument.Parse(ms.ToArray());
                    await HandleMessageAsync(doc.RootElement, SendAsync);
                }
                catch (Exception ex)
                {
                    await SendAsync(new { type = "error", message = ex.Message });
                }
            }
        });

        await app.StartAsync(ct);
        return app;
    }

    private static async Task HandleMessageAsync(JsonElement root, Func<object, Task> send)
    {
        var type = root.TryGetProperty("type", out var typeEl) ? typeEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(type)) return;

        switch (type)
        {
            case "ready":
                await send(new { type = "state", state = LoadState() });
                break;

            case "save":
                if (root.TryGetProperty("state", out var state)) SaveState(state.GetRawText());
                break;

            case "create":
            {
                var id = RequiredString(root, "id");
                if (Sessions.TryRemove(id, out var old)) await old.DisposeAsync();
                var cwd = OptionalString(root, "cwd");
                var command = OptionalString(root, "command");
                var session = new ProcessTerminalSession(id, cwd, data => send(new { type = "output", id, data }));
                Sessions[id] = session;
                session.Start(command);
                await send(new { type = "sessionStatus", id, generation = 1, running = true });
                break;
            }

            case "input":
            {
                var id = RequiredString(root, "id");
                if (Sessions.TryGetValue(id, out var inputSession))
                    await inputSession.WriteAsync(OptionalString(root, "data") ?? "");
                break;
            }

            case "resize":
                // Native PTY resize comes next. xterm still resizes visually now.
                break;

            case "close":
            {
                var id = RequiredString(root, "id");
                if (Sessions.TryRemove(id, out var closed)) await closed.DisposeAsync();
                await send(new { type = "sessionStatus", id, generation = 1, running = false });
                break;
            }

            case "chooseProject":
            {
                var targetId = OptionalString(root, "targetId");
                var path = ChooseFolderMac();
                if (!string.IsNullOrWhiteSpace(path))
                    await send(new { type = "projectChosen", targetId, path, name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar)) });
                break;
            }

            case "minimize":
                Window?.SetMinimized(true);
                break;
            case "maximize":
                if (Window is not null) Window.SetMaximized(!Window.Maximized);
                break;
            case "closeWindow":
                Window?.Close();
                break;
            case "dragWindow":
                // macOS uses the native title bar in this first port, so dragging is handled by the OS.
                break;
            case "toggleBrowser":
                await send(new { type = "error", message = "The embedded Browser panel is the next Mac host piece; terminals/projects/memory are live first." });
                break;
            case "bindAgent":
                // The UI's fallback activity/memory logic still works. Native session telemetry is ported next.
                break;
        }
    }

    private static JsonElement LoadState()
    {
        try { return JsonDocument.Parse(File.ReadAllText(StatePath)).RootElement.Clone(); }
        catch
        {
            return JsonDocument.Parse("{\"projects\":[],\"panes\":[],\"theme\":{\"accent\":\"#8b5cf6\",\"background\":\"#090b10\",\"fontSize\":14}}").RootElement.Clone();
        }
    }

    private static void SaveState(string json)
    {
        var dir = Path.GetDirectoryName(StatePath);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(StatePath, json);
    }

    private static string? ChooseFolderMac()
    {
        if (!OperatingSystem.IsMacOS()) return null;
        try
        {
            using var p = Process.Start(new ProcessStartInfo("/usr/bin/osascript")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList = { "-e", "POSIX path of (choose folder with prompt \"Choose a project or repository\")" }
            });
            if (p is null) return null;
            var result = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            return p.ExitCode == 0 && Directory.Exists(result) ? result.TrimEnd('/') : null;
        }
        catch { return null; }
    }

    private static string RequiredString(JsonElement root, string name)
    {
        var value = OptionalString(root, name);
        return string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"Missing {name}.") : value;
    }

    private static string? OptionalString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

    private static int FindFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
