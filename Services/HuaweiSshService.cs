using System.Text;
using HuaweiSwitchManager.Models;
using Renci.SshNet;

namespace HuaweiSwitchManager.Services;

public sealed class HuaweiSshService : IDisposable
{
    private SshClient? _client;
    private ShellStream? _shell;
    private string? _prompt;
    private string? _deviceName;
    private readonly SemaphoreSlim _commandLock = new(1, 1);

    public bool IsConnected => _client?.IsConnected == true && _shell != null;

    public Task<string> ConnectAsync(
        SwitchDevice device, SwitchCredentials credentials, Func<string, bool> confirmHostKey) =>
        RunLockedAsync(() =>
        {
            Disconnect();
            string? fingerprint = null;
            string? trustError = null;
            var expected = device.SshHostKeyFingerprint;
            var info = new PasswordConnectionInfo(
                device.Host, device.Port, credentials.Username, credentials.Password)
            {
                Timeout = TimeSpan.FromSeconds(10)
            };

            try
            {
                _client = new SshClient(info);
                _client.HostKeyReceived += (_, e) =>
                {
                    var presented = "SHA256:" + e.FingerPrintSHA256;
                    var pinned = fingerprint ?? expected;
                    e.CanTrust = string.IsNullOrEmpty(pinned)
                        ? confirmHostKey(presented)
                        : string.Equals(pinned, presented, StringComparison.Ordinal);
                    if (e.CanTrust)
                        fingerprint = presented;
                    else
                        trustError = LocalizationService.T(string.IsNullOrEmpty(pinned)
                            ? "HostKeyDeclined" : "HostKeyChanged");
                };
                _client.Connect();
                _shell = _client.CreateShellStream("HuaweiSwitchManager", 140, 45, 1400, 900, 8192);
                ReadResponse("", 10000);
                var paging = Send("screen-length 0 temporary", 7000);
                EnsureAccepted(paging);
                return fingerprint ?? throw new InvalidOperationException(LocalizationService.T("HostKeyDeclined"));
            }
            catch (Exception ex)
            {
                Disconnect();
                if (trustError != null) throw new InvalidOperationException(trustError, ex);
                throw;
            }
        });

    public Task<string> ExecuteAsync(string command, int timeoutMs = 7000) =>
        RunLockedAsync(() => Send(command, timeoutMs));

    public Task<string> ExecuteSequenceAsync(IEnumerable<string> commands, int timeoutMsPerCommand = 7000) =>
        RunLockedAsync(() =>
        {
            var output = new StringBuilder();
            try
            {
                foreach (var command in commands)
                {
                    var response = Send(command, timeoutMsPerCommand);
                    EnsureAccepted(response);
                    output.AppendLine($"> {command}");
                    output.AppendLine(response);
                }
                ReturnToUserView();
                return output.ToString().Trim();
            }
            catch
            {
                if (IsConnected)
                {
                    try { ReturnToUserView(); }
                    catch { Disconnect(); }
                }
                throw;
            }
        });

    public Task<string> SaveAsync() =>
        RunLockedAsync(() =>
        {
            var response = Send("save", 15000, allowConfirmation: true);
            EnsureAccepted(response);
            if (HuaweiCliResponse.NeedsConfirmation(response))
            {
                var result = Send("y", 30000);
                response = string.Join(Environment.NewLine, response, result);
            }
            EnsureAccepted(response);
            if (!HuaweiCliResponse.WasSaved(response))
                throw new InvalidOperationException(LocalizationService.T("SaveUnverified"));
            return response;
        });

    private async Task<T> RunLockedAsync<T>(Func<T> action)
    {
        await _commandLock.WaitAsync();
        try { return await Task.Run(action); }
        finally { _commandLock.Release(); }
    }

    private void ReturnToUserView()
    {
        if (_prompt?.StartsWith('[') != true) return;
        EnsureAccepted(Send("return", 7000));
        if (_prompt?.StartsWith('<') != true)
        {
            Disconnect();
            throw new InvalidOperationException(LocalizationService.T("CliPromptUnknown"));
        }
    }

    private string Send(string command, int timeoutMs, bool allowConfirmation = false)
    {
        if (!HuaweiCliResponse.IsSingleCommand(command))
            throw new ArgumentException(LocalizationService.T("SingleCliCommand"), nameof(command));
        if (!IsConnected)
            throw new InvalidOperationException(LocalizationService.T("NoConnection"));

        try
        {
            _shell!.WriteLine(command);
            _shell.Flush();
            return ReadResponse(command, timeoutMs, allowConfirmation);
        }
        catch
        {
            Disconnect();
            throw;
        }
    }

    private string ReadResponse(string command, int timeoutMs, bool allowConfirmation = false)
    {
        var output = new StringBuilder();
        var start = Environment.TickCount64;
        while (IsConnected && Environment.TickCount64 - start < timeoutMs)
        {
            if (!_shell!.DataAvailable)
            {
                Thread.Sleep(25);
                continue;
            }
            output.Append(_shell.Read());
            var text = output.ToString().Replace("\r", "");
            var confirmation = HuaweiCliResponse.NeedsConfirmation(text);
            if (confirmation && !allowConfirmation)
                throw new InvalidOperationException(LocalizationService.T("CliPromptUnknown"));

            var prompt = confirmation ? null : HuaweiCliResponse.GetPrompt(text, _deviceName);
            if (prompt?.StartsWith('<') == true)
                _deviceName ??= prompt[1..^1];
            if (prompt != null || confirmation)
            {
                var result = HuaweiCliResponse.Clean(text, command, _prompt, prompt);
                _prompt = prompt;
                return result;
            }
        }

        throw new TimeoutException(LocalizationService.T("CliPromptUnknown"));
    }

    private static void EnsureAccepted(string response)
    {
        if (HuaweiCliResponse.WasRejected(response))
            throw new InvalidOperationException($"{LocalizationService.T("CliRejected")}\n\n{response}");
    }

    public void Disconnect()
    {
        var shell = _shell;
        var client = _client;
        _shell = null;
        _client = null;
        _prompt = null;
        _deviceName = null;
        try { shell?.Dispose(); } catch { }
        try { client?.Dispose(); } catch { }
    }

    public void Dispose()
    {
        Disconnect();
        _commandLock.Dispose();
        GC.SuppressFinalize(this);
    }
}
