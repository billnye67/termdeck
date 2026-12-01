using System.Diagnostics;
using System.Text;

namespace TermDeck.MacHost;

internal sealed class ProcessTerminalSession : IAsyncDisposable
{
    private readonly Process _process;
    private readonly Func<string, Task> _onOutput;
    private readonly CancellationTokenSource _cts = new();

    public string Id { get; }
    public bool Running => !_process.HasExited;

    public ProcessTerminalSession(string id, string? cwd, Func<string, Task> onOutput)
    {
        Id = id;
        _onOutput = onOutput;
        cwd = string.IsNullOrWhiteSpace(cwd) || !Directory.Exists(cwd)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : cwd;

        ProcessStartInfo start;
        if (OperatingSystem.IsMacOS() && File.Exists("/usr/bin/script"))
        {
            // script(1) allocates a real PTY, which makes Codex/Claude and terminal UIs behave like a terminal.
            start = new ProcessStartInfo("/usr/bin/script")
            {
                WorkingDirectory = cwd,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            start.ArgumentList.Add("-q");
            start.ArgumentList.Add("/dev/null");
            start.ArgumentList.Add("/bin/zsh");
            start.ArgumentList.Add("-il");
        }
        else
        {
            var shell = OperatingSystem.IsWindows() ? "powershell.exe" : (File.Exists("/bin/zsh") ? "/bin/zsh" : "/bin/bash");
            start = new ProcessStartInfo(shell)
            {
                WorkingDirectory = cwd,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            if (OperatingSystem.IsWindows()) { start.ArgumentList.Add("-NoLogo"); start.ArgumentList.Add("-NoProfile"); }
            else start.ArgumentList.Add("-il");
        }

        _process = new Process { StartInfo = start, EnableRaisingEvents = true };
    }

    public void Start(string? startupCommand)
    {
        _process.Start();
        _ = PumpAsync(_process.StandardOutput, _cts.Token);
        _ = PumpAsync(_process.StandardError, _cts.Token);
        if (!string.IsNullOrWhiteSpace(startupCommand))
        {
            _process.StandardInput.Write(startupCommand + "\r");
            _process.StandardInput.Flush();
        }
    }

    public async Task WriteAsync(string data)
    {
        if (_process.HasExited) return;
        await _process.StandardInput.WriteAsync(data);
        await _process.StandardInput.FlushAsync();
    }

    private async Task PumpAsync(StreamReader reader, CancellationToken ct)
    {
        var buffer = new char[4096];
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var read = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
                if (read <= 0) break;
                await _onOutput(new string(buffer, 0, read));
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await _onOutput($"\r\n[TermDeck stream error: {ex.Message}]\r\n"); }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try { if (!_process.HasExited) _process.Kill(entireProcessTree: true); } catch { }
        try { await _process.WaitForExitAsync(); } catch { }
        _process.Dispose();
        _cts.Dispose();
    }
}
