using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Views;

public partial class MacLookupWindow : Window
{
    private readonly IReadOnlyList<SwitchDevice> _devices;
    private readonly WindowsCredentialVault _vault;
    private readonly SwitchMacLookup _lookup;
    private readonly ObservableCollection<DeviceRow> _deviceRows = [];
    private readonly ObservableCollection<MatchRow> _matches = [];
    private CancellationTokenSource? _scan;
    private string? _address;

    public MacLookupWindow(IEnumerable<SwitchDevice> devices, WindowsCredentialVault vault)
    {
        _devices = devices.ToArray();
        _vault = vault;
        _lookup = new(vault);
        InitializeComponent();
        DevicesGrid.ItemsSource = _deviceRows;
        MatchesGrid.ItemsSource = _matches;
        SearchButton.IsEnabled = _devices.Count > 0;
        Loaded += (_, _) => AddressBox.Focus();
        Closing += (_, e) =>
        {
            if (_scan == null) return;
            e.Cancel = true;
            StopScan();
        };
        UpdateSummary();
    }

    private async void Search_Click(object sender, RoutedEventArgs e)
    {
        if (_scan != null || _devices.Count == 0) return;
        var address = MacLookupResponse.NormalizeInput(AddressBox.Text);
        if (address == null)
        {
            ErrorText.Text = LocalizationService.T("MacInvalid");
            AddressBox.Focus();
            return;
        }

        _address = address;
        AddressBox.Text = address;
        _matches.Clear();
        _deviceRows.Clear();
        foreach (var device in _devices)
            _deviceRows.Add(new(new(device, MacLookupState.Queued)));

        ResultTabs.SelectedItem = MatchesTab;
        using var scan = BeginScan();
        try
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = scan.Token };
            await Parallel.ForEachAsync(Enumerable.Range(0, _devices.Count), options, async (index, token) =>
            {
                var result = await _lookup.SearchAsync(_devices[index], address, token);
                await Dispatcher.InvokeAsync(() => ApplyResult(index, result));
            });
        }
        catch (OperationCanceledException) when (scan.IsCancellationRequested)
        {
            for (var i = 0; i < _deviceRows.Count; i++)
                if (_deviceRows[i].Result.State == MacLookupState.Queued)
                    _deviceRows[i] = new(new(_devices[i], MacLookupState.Cancelled));
        }
        finally { EndScan(); }
    }

    private async void Retry_Click(object sender, RoutedEventArgs e)
    {
        if (_scan != null || _address == null || DevicesGrid.SelectedItem is not DeviceRow row) return;
        var device = row.Device;
        var index = _deviceRows.IndexOf(row);
        SwitchCredentials? credentials = null;
        if (row.Result.State is MacLookupState.CredentialsNeeded or MacLookupState.AuthenticationFailed
            || !device.SaveCredentials || _vault.Read(device) is not { } saved)
        {
            var login = new CredentialsWindow(device, allowRemember: false) { Owner = this };
            if (login.ShowDialog() != true || login.Credentials == null) return;
            credentials = login.Credentials;
        }
        else credentials = saved;

        using var scan = BeginScan();
        try
        {
            var result = await _lookup.SearchAsync(device, _address, scan.Token, credentials, presented =>
                Dispatcher.Invoke(() => new DecisionWindow(
                    LocalizationService.T("VerifyHostKeyTitle"),
                    string.Format(LocalizationService.T("MacSearchTrustHelp"), device.Host, device.Port),
                    LocalizationService.T("MacTrustOnce"), presented) { Owner = this }.ShowDialog() == true));
            ApplyResult(index, result);
            DevicesGrid.SelectedItem = _deviceRows[index];
        }
        finally { EndScan(); }
    }

    private CancellationTokenSource BeginScan()
    {
        _scan = new();
        AddressBox.IsEnabled = SearchButton.IsEnabled = RetryButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        StopButton.Visibility = Visibility.Visible;
        UpdateSummary();
        return _scan;
    }

    private void EndScan()
    {
        _scan = null;
        AddressBox.IsEnabled = SearchButton.IsEnabled = true;
        StopButton.Visibility = Visibility.Collapsed;
        UpdateSummary();
        UpdateRetryButton();
    }

    private void ApplyResult(int index, MacLookupResult result)
    {
        for (var i = _matches.Count - 1; i >= 0; i--)
            if (_matches[i].DeviceIndex == index) _matches.RemoveAt(i);

        foreach (var match in result.Matches ?? [])
            _matches.Add(new(index, result.Device.Name, $"{result.Device.Host}:{result.Device.Port}",
                match.MacAddress, match.Vlan, match.Port, match.Type));

        _deviceRows[index] = new(result);
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var processed = _deviceRows.Count(row => row.Result.State != MacLookupState.Queued);
        var incomplete = _deviceRows.Count(row => row.Result.State is not
            (MacLookupState.Queued or MacLookupState.Found or MacLookupState.NoMatch));
        var key = _scan?.IsCancellationRequested == true ? "MacStopping"
            : _scan != null ? "MacScanning"
            : _address == null ? "MacScope" : "MacSummary";
        SummaryText.Text = _address == null
            ? string.Format(LocalizationService.T(key), _devices.Count)
            : string.Format(LocalizationService.T(key), _address, processed, _devices.Count, _matches.Count, incomplete);
        EmptyText.Visibility = _matches.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = LocalizationService.T(_scan != null ? "MacWaiting"
            : _address == null ? "MacStart"
            : incomplete == _devices.Count ? "MacNoVerifiedResults"
            : incomplete > 0 ? "MacNoMatchPartial" : "MacNoMatches");
    }

    private void StopScan()
    {
        _scan?.Cancel();
        StopButton.IsEnabled = false;
        UpdateSummary();
    }

    private void AddressBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (ErrorText != null) ErrorText.Text = "";
        UpdateRetryButton();
    }

    private void Selection_Changed(object sender, SelectionChangedEventArgs e) => UpdateRetryButton();

    private void UpdateRetryButton()
    {
        if (RetryButton == null || DevicesGrid == null) return;
        RetryButton.IsEnabled = _scan == null && _address != null
            && _address == MacLookupResponse.NormalizeInput(AddressBox.Text)
            && ResultTabs.SelectedItem == DevicesTab && DevicesGrid.SelectedItem is DeviceRow;
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => StopScan();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private sealed record MatchRow(int DeviceIndex, string Device, string Host, string Address, string Vlan, string Port, string Type);

    private sealed record DeviceRow(MacLookupResult Result)
    {
        public SwitchDevice Device => Result.Device;
        public string Status => LocalizationService.T($"MacStatus{Result.State}");
        public string Detail => Result.Detail
            ?? (Result.State is MacLookupState.CredentialsNeeded or MacLookupState.HostKeyNeeded or MacLookupState.AuthenticationFailed
                ? LocalizationService.T("MacRetryHelp") : "");
    }
}
