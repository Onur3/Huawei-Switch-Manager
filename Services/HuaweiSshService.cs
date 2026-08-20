using System.Text;
using HuaweiSwitchManager.Models;
using Renci.SshNet;

namespace HuaweiSwitchManager.Services;

public sealed class HuaweiSshService : IDisposable
{
    private SshClient? _client;
    private ShellStream? _shell;
    private readonly SemaphoreSlim _commandLock = new(1, 1);

    public bool IsConnected => _client?.IsConnected == true;

    public async Task ConnectAsync(SwitchDevice device, SwitchCredentials credentials)
    {
        await Task.Run(() =>
        {
            Disconnect();

            var info = new PasswordConnectionInfo(
                device.Host, device.Port, credentials.Username, credentials.Password)
            {
                Timeout = TimeSpan.FromSeconds(10)
            };

            _client = new SshClient(info);
            _client.Connect();

            _shell = _client.CreateShellStream(
                "HuaweiSwitchManager", 140, 45, 1400, 900, 8192);

            Thread.Sleep(250);
            DrainShell();

            WriteLine("screen-length 0 temporary");
            Thread.Sleep(200);
            DrainShell();
        });
    }

    public async Task<string> ExecuteAsync(string command, int timeoutMs = 7000)
    {
        await _commandLock.WaitAsync();
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                DrainShell();
                WriteLine(command);
                var output = ReadUntilQuiet(timeoutMs);
                return CleanOutput(output, command);
            });
        }
        finally
        {
            _commandLock.Release();
        }
    }

    public async Task<string> ExecuteSequenceAsync(IEnumerable<string> commands, int timeoutMsPerCommand = 7000)
    {
        await _commandLock.WaitAsync();
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                var sb = new StringBuilder();

                foreach (var command in commands)
                {
                    DrainShell();
                    WriteLine(command);
                    var output = ReadUntilQuiet(timeoutMsPerCommand);
                    sb.AppendLine($"> {command}");
                    sb.AppendLine(CleanOutput(output, command));
                }

                return sb.ToString().Trim();
            });
        }
        finally
        {
            _commandLock.Release();
        }
    }

    private void EnsureConnected()
    {
        if (_client?.IsConnected != true || _shell == null)
            throw new InvalidOperationException("SSH bağlantısı açık değil.");
    }

    private void WriteLine(string command)
    {
        _shell!.WriteLine(command);
        _shell.Flush();
    }

    private string ReadUntilQuiet(int timeoutMs)
    {
        var sb = new StringBuilder();
        var start = Environment.TickCount64;
        var lastData = Environment.TickCount64;

        while (Environment.TickCount64 - start < timeoutMs)
        {
            if (_shell!.DataAvailable)
            {
                var chunk = _shell.Read();
                if (!string.IsNullOrEmpty(chunk))
                {
                    sb.Append(chunk);
                    lastData = Environment.TickCount64;
                }
            }
            else
            {
                if (sb.Length > 0 && Environment.TickCount64 - lastData > 450)
                    break;
                Thread.Sleep(50);
            }
        }

        return sb.ToString();
    }

    private void DrainShell()
    {
        if (_shell == null) return;
        while (_shell.DataAvailable)
        {
            _ = _shell.Read();
            Thread.Sleep(15);
        }
    }

    private static string CleanOutput(string output, string command)
    {
        var lines = (output ?? "")
            .Replace("\r", "")
            .Split('\n')
            .Select(x => x.TrimEnd())
            .Where(x => !string.Equals(x.Trim(), command.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();

        while (lines.Count > 0)
        {
            var last = lines[^1].Trim();
            if ((last.StartsWith("<") && last.EndsWith(">")) ||
                (last.StartsWith("[") && last.EndsWith("]")))
            {
                lines.RemoveAt(lines.Count - 1);
                continue;
            }
            break;
        }

        return string.Join(Environment.NewLine, lines).Trim();
    }

    public void Disconnect()
    {
        try { _shell?.Dispose(); } catch { }
        try
        {
            if (_client?.IsConnected == true) _client.Disconnect();
            _client?.Dispose();
        }
        catch { }
        _shell = null;
        _client = null;
    }

    public void Dispose()
    {
        Disconnect();
        _commandLock.Dispose();
        GC.SuppressFinalize(this);
    }
}
