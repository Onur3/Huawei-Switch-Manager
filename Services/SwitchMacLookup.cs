using HuaweiSwitchManager.Models;
using Renci.SshNet.Common;

namespace HuaweiSwitchManager.Services;

internal enum MacLookupState
{
    Queued,
    Found,
    NoMatch,
    CredentialsNeeded,
    HostKeyNeeded,
    AuthenticationFailed,
    Failed,
    Cancelled
}

internal sealed record MacLookupResult(
    SwitchDevice Device, MacLookupState State, IReadOnlyList<MacAddressInfo>? Matches = null, string? Detail = null);

internal sealed class SwitchMacLookup(WindowsCredentialVault vault)
{
    internal async Task<MacLookupResult> SearchAsync(SwitchDevice device, string address,
        CancellationToken cancellationToken, SwitchCredentials? credentials = null,
        Func<string, bool>? confirmHostKey = null)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (confirmHostKey == null && string.IsNullOrEmpty(device.SshHostKeyFingerprint))
                return new(device, MacLookupState.HostKeyNeeded);

            credentials ??= device.SaveCredentials ? vault.Read(device) : null;
            if (credentials == null) return new(device, MacLookupState.CredentialsNeeded);

            using var ssh = new HuaweiSshService();
            await ssh.ConnectAsync(device, credentials, confirmHostKey ?? (_ => false)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var output = await ssh.ExecuteAsync("display mac-address", 20000).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var matches = MacLookupResponse.FindMatches(output, address);
            if (matches == null)
                return new(device, MacLookupState.Failed, Detail: LocalizationService.T("MacTableUnreadable"));
            return new(device, matches.Count == 0 ? MacLookupState.NoMatch : MacLookupState.Found, matches);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(device, MacLookupState.Cancelled);
        }
        catch (SshAuthenticationException)
        {
            return new(device, MacLookupState.AuthenticationFailed);
        }
        catch (Exception ex)
        {
            return cancellationToken.IsCancellationRequested
                ? new(device, MacLookupState.Cancelled)
                : new(device, MacLookupState.Failed, Detail: ex.Message);
        }
    }
}
